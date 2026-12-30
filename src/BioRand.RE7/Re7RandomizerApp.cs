using BioRand.RE7.Commands;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Package;
using Spectre.Console.Cli;
using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using BioRand.RE7.Services;

namespace BioRand.RE7;

public class Re7RandomizerApp {
    public Func<int>? RandomSeedSource { get; init; }

    public int Run(string[] args) => Run(args, Console.Error);

    internal int Run(string[] args, TextWriter error) => Run(args, error, Console.Out);

    internal int Run(string[] args, TextWriter error, TextWriter log) {
        if (args is ["mod", .. var modArgs]) {
            return new CommandApp<ModCommand>().Run(modArgs);
        }

        var fastTest = TakeFastTest(ref args);
        var setupAssets = TakeSetupAssets(ref args);
        if (FindMissingSetupAsset(args, setupAssets) is { } missing) {
            error.WriteLine($"Error: {missing}");
            return 1;
        }

        if (Prepare(ref args, out var output, RandomSeedSource, log) is { } message) {
            error.WriteLine($"Error: {message}");
            return 1;
        }

        ImmutableDictionary<string, byte[]>? companionFiles = null;
        var randomizer = output is { Kind: not OutputKind.Zip }
            ? new Re7Randomizer { CompanionFilesBuilt = files => companionFiles = files, FastTest = fastTest }
            : new Re7Randomizer { SetupAssetPaths = setupAssets, FastTest = fastTest };
        if (args is [SetupCommand.Name, ..] && !IsHelp(args)) {
            return SetupCommand.Run(args, randomizer);
        }

        var randomizerApp = new ReeRandomizerApp {
            ApplicationName = "biorand-re7",
            ApplicationVersion = VersionHelper.GetGitHash(Assembly.GetExecutingAssembly()),
            ExamplePakFilename = "re_chunk_000.pak.patch_001.pak",
            ExampleInstallPath = @"C:\Program Files (x86)\Steam\steamapps\common\RESIDENT EVIL 7 biohazard",
            Randomizer = randomizer,
        };
        var completed = false;
        try {
            var result = randomizerApp
                .Configure(config => {
                    config
                        .AddCommand<UpdateCommand>("update")
                        .WithDescription("Updates csv file(s).")
                        .WithExample("update");
                    config
                        .AddCommand<UpdateProfileCommand>("update-profile")
                        .WithDescription("Rewrites data/default-profile.json from the declared options.")
                        .WithExample("update-profile");
                    config
                        .AddCommand<UpdateDlcWeaponManifestsCommand>(UpdateDlcWeaponManifestsCommand.Name)
                        .WithDescription("Rewrites data/dlc_*_assets.txt from DLC weapon dependencies.")
                        .WithExample(UpdateDlcWeaponManifestsCommand.Name, "-i", @"C:\Program Files (x86)\Steam\steamapps\common\RESIDENT EVIL 7 biohazard");
                    config
                        .AddCommand<UpdateDataCommand>(UpdateDataCommand.Name)
                        .WithDescription("Regenerates template.scn.20, item/weapon definitions, and GeneratedTypes.cs.")
                        .WithExample(UpdateDataCommand.Name, "-i", @"C:\path\to\biorand-re7.pak");
                    config
                        .AddCommand<RszToCsCommand>(RszToCsCommand.Name)
                        .WithDescription("Generates C# RSZ mirror classes from rszre7rt.json.gz.")
                        .WithExample(RszToCsCommand.Name, "app.ItemSettings");
                })
                .Run(args);

            if (result == 0 && output != null) {
                output.Complete();
                completed = true;
                if (companionFiles != null) {
                    WriteCompanionFiles(companionFiles, output.Directory, output.Kind == OutputKind.Pak);
                }
            }

            return result;
        }
        finally {
            if (!completed) {
                output?.Discard();
            }
        }
    }

    internal static bool TakeFastTest(ref string[] args) {
        if (args.Length == 0 || args[0] != "generate" || !args.Contains(FastTestPreset.Flag))
            return false;

        args = [.. args.Where(arg => arg != FastTestPreset.Flag)];
        return true;
    }

    private static readonly (string Option, string Content, Func<ImmutableArray<string>> Paths)[] SetupAssetOptions = [
        ("--dlc-weapons", "DLC weapon", () => DlcCampaignWeapons.BaselineAssetPaths),
        ("--dlc-enemies", "DLC enemy", () => DlcEnemies.RequiredAssetPaths),
    ];

    private static ImmutableArray<string> TakeSetupAssets(ref string[] args) {
        if (args.Length == 0 || args[0] != "setup")
            return [];

        var given = args;
        var chosen = SetupAssetOptions.Where(option => given.Contains(option.Option)).ToArray();
        args = [.. args.Where(arg => chosen.All(option => option.Option != arg))];
        return [.. chosen.SelectMany(option => option.Paths()).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    private static string? FindMissingSetupAsset(string[] args, ImmutableArray<string> assets) {
        var inputPath = FindOption(args, "-i", "--input")?.Value;
        if (assets.IsEmpty || inputPath == null || !Directory.Exists(inputPath))
            return null;

        using var pak = new RePakCollection(inputPath);
        var missing = assets.FirstOrDefault(path => pak.GetEntryData(path) == null);
        if (missing == null)
            return null;

        var content = SetupAssetOptions.First(option => option.Paths().Contains(missing, StringComparer.OrdinalIgnoreCase)).Content;
        return $"{content} setup requires installed Not a Hero and End of Zoe resources. Missing: {missing}";
    }

    internal static string? Prepare(
        ref string[] args, out GenerateOutput? output, Func<int>? randomSeedSource = null, TextWriter? log = null) {
        output = null;
        if (args.Length == 0 || IsHelp(args))
            return null;

        if (args[0] == SetupCommand.Name) {
            args = WithoutFullFlag(args);
        }

        var outputOption = FindOption(args, "-o", "--output");
        if (args[0] == SetupCommand.Name) {
            if (outputOption is var (index, prefix, value) && HasExtension(value, ".pak")) {
                var path = Path.GetFullPath(value);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                args = WithValue(args, index, prefix, path);
            }

            return null;
        }

        if (args[0] != "generate")
            return null;

        var inputPath = FindOption(args, "-i", "--input")?.Value ?? Re7Randomizer.DefaultInputPath;
        if (!File.Exists(inputPath) && !Directory.Exists(inputPath)) {
            return $"Input not found: {inputPath}. Use --input to specify a baseline PAK or extracted game directory.";
        }

        if (outputOption is var (outputIndex, outputPrefix, outputValue)) {
            output = GenerateOutput.FromPath(outputValue);
            if (output.Kind == OutputKind.Pak && string.Equals(
                Path.GetFileName(output.Path), Re7RandomizerGenerator.SharedAssetPakName, StringComparison.OrdinalIgnoreCase)) {
                var name = Re7RandomizerGenerator.SharedAssetPakName;
                output = null;
                return $"Output filename conflicts with bundled asset PAK '{name}'. Choose another filename.";
            }

            args = WithValue(args, outputIndex, outputPrefix, output.LibraryPath);
        }

        if (FindOption(args, "-s", "--seed") is var (seedIndex, seedPrefix, seedValue) && seedValue == RandomSeed) {
            if (randomSeedSource == null) {
                output = null;
                return $"This host cannot pick a seed for `--seed {RandomSeed}`. Give a number.";
            }

            var seed = randomSeedSource();
            args = WithValue(args, seedIndex, seedPrefix, seed.ToString(CultureInfo.InvariantCulture));
            log?.WriteLine($"Random seed: {seed}");
        }

        return null;
    }

    internal const string RandomSeed = "random";

    private static bool IsHelp(string[] args) => args.Any(arg => arg is "-h" or "--help");

    private static (int Index, string Prefix, string Value)? FindOption(string[] args, string shortName, string longName) {
        for (var i = 1; i < args.Length; i++) {
            var arg = args[i];
            if (arg == shortName || arg == longName) {
                if (i + 1 < args.Length)
                    return (i + 1, "", args[i + 1]);
                continue;
            }

            foreach (var name in new[] { shortName, longName }) {
                if (arg.Length > name.Length + 1 && arg.StartsWith(name, StringComparison.Ordinal) && arg[name.Length] is '=' or ':')
                    return (i, arg[..(name.Length + 1)], arg[(name.Length + 1)..]);
            }
        }

        return null;
    }

    private static string[] WithoutFullFlag(string[] args) {
        var result = new List<string> { args[0] };
        for (var i = 1; i < args.Length; i++) {
            var arg = args[i];
            if (arg is "-i" or "--input" or "-o" or "--output" && i + 1 < args.Length) {
                result.Add(arg);
                result.Add(args[++i]);
            } else if (arg != FullFlag && !arg.StartsWith(FullFlag + "=", StringComparison.Ordinal) &&
                       !arg.StartsWith(FullFlag + ":", StringComparison.Ordinal)) {
                result.Add(arg);
            }
        }

        return result.Count == args.Length ? args : [.. result];
    }

    private const string FullFlag = "--full";

    private static string[] WithValue(string[] args, int index, string prefix, string value) {
        var result = args.ToArray();
        result[index] = prefix + value;
        return result;
    }

    private static bool HasExtension(string path, string extension)
        => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase);

    internal enum OutputKind { Pak, Zip, Directory }

    internal sealed record GenerateOutput(string Path, OutputKind Kind) {
        public static GenerateOutput FromPath(string value) => new(
            System.IO.Path.GetFullPath(value),
            HasExtension(value, ".pak") ? OutputKind.Pak : HasExtension(value, ".zip") ? OutputKind.Zip : OutputKind.Directory);

        private string Extension => Kind == OutputKind.Pak ? ".pak" : ".zip";

        public string LibraryPath
            => Kind == OutputKind.Directory || Path.EndsWith(Extension, StringComparison.Ordinal) ? Path : Path + Extension;

        public string Directory => Kind == OutputKind.Directory ? Path : System.IO.Path.GetDirectoryName(Path)!;

        public void Complete() {
            if (LibraryPath != Path) {
                File.Move(LibraryPath, Path, overwrite: true);
            }
        }

        public void Discard() {
            if (LibraryPath != Path) {
                File.Delete(LibraryPath);
            }
        }
    }

    internal static void WriteCompanionFiles(ImmutableDictionary<string, byte[]> files, string directory, bool pak) {
        RemoveRetiredRuntimeFiles(files, directory);
        foreach (var (path, data) in files) {
            if (!pak && path.EndsWith(".pak", StringComparison.OrdinalIgnoreCase))
                continue;

            var fullPath = Path.Combine(directory, path);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllBytes(fullPath, data);
        }
    }

    internal static void RemoveRetiredRuntimeFiles(ImmutableDictionary<string, byte[]> files, string directory) {
        foreach (var path in FindRetiredRuntimeFiles(files, directory)) {
            File.Delete(path);
        }

        foreach (var folder in RuntimeFolders(directory)) {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) {
                Directory.Delete(folder);
            }
        }
    }

    private static string[] RuntimeFolders(string directory) => [
        Path.Combine(directory, Re7RandomizerGenerator.RuntimeModuleDirectory),
        Path.Combine(directory, Re7RandomizerGenerator.RuntimeDataDirectory),
    ];

    internal static string[] FindRetiredRuntimeFiles(ImmutableDictionary<string, byte[]> files, string directory) {
        var shipped = files.Keys.Select(path => Path.GetFullPath(Path.Combine(directory, path)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. Re7RandomizerGenerator.RuntimeFiles
            .Select(path => Path.GetFullPath(Path.Combine(directory, path)))
            .Where(path => !shipped.Contains(path))
            .Where(File.Exists)];
    }
}
