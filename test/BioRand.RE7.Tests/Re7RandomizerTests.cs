using BioRand.RE7.Services;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Package;
using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using static BioRand.RE7.Re7RandomizerApp;

namespace BioRand.RE7.Tests;

public class Re7RandomizerTests {
    private static readonly Assembly Library = typeof(Re7Randomizer).Assembly;

    private static IEnumerable<Type> ModifierTypes
        => Library.GetTypes().Where(type => !type.IsAbstract && typeof(Modifier).IsAssignableFrom(type));

    [Fact]
    public void ModifiersPatchesAndServices_AreConstructedFromTheContext() {
        foreach (var type in ModifierTypes) {
            Assert.NotNull(type.GetConstructor([typeof(IReeRandomizerContext)]));
        }

        var patches = Library.GetTypes().Where(type => !type.IsAbstract && typeof(IPatch).IsAssignableFrom(type)).ToArray();
        Assert.NotEmpty(patches);
        foreach (var type in patches) {
            var parameter = Assert.Single(Assert.Single(type.GetConstructors()).GetParameters());
            Assert.Equal(typeof(IReeRandomizerContext), parameter.ParameterType);
        }

        var services = Library.GetTypes().Where(type =>
            type.Namespace == "BioRand.RE7.Services" && type.Name.EndsWith("Service", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(services);
        foreach (var type in services) {
            Assert.NotNull(type.GetConstructor([typeof(IReeRandomizerContext)]));
        }
    }

    [Fact]
    public void Rng_IsTheLibraryStreamKeyedBySeedAndKey() {
        using var generator = TestGenerator.CreateWithoutGame(RandomizerTest.CreateFeatureTestConfiguration(), 123);
        using var other = TestGenerator.CreateWithoutGame(RandomizerTest.CreateFeatureTestConfiguration(), 124);

        Assert.Equal(generator.GetRng("a", 1).Next(0, int.MaxValue), generator.GetRng("a", 1).Next(0, int.MaxValue));
        Assert.NotEqual(generator.GetRng("a", 1).Next(0, int.MaxValue), generator.GetRng("a", 2).Next(0, int.MaxValue));
        Assert.NotEqual(generator.GetRng("a", 1).Next(0, int.MaxValue), other.GetRng("a", 1).Next(0, int.MaxValue));
    }

    [Fact]
    public void Generator_ReadsSeedFilesBeforeSharedAssetsBeforeInput() {
        var root = Directory.CreateTempSubdirectory("biorand-re7-input-").FullName;
        try {
            const string path = "natives/stm/test.bin";
            Directory.CreateDirectory(Path.Combine(root, "natives/stm"));
            File.WriteAllBytes(Path.Combine(root, path), [1]);
            var input = new RandomizerInput { Configuration = RandomizerTest.CreateFeatureTestConfiguration() };
            using var generator = TestGenerator.Create(input, root);
            IReeRandomizerContext context = generator;

            Assert.Equal([1], context.TryGetFile(path));
            Assert.Null(context.TryGetFile("natives/stm/missing.bin"));
            generator.SetAdditionalOutputAssetFile(path, [2]);
            Assert.Equal([2], context.TryGetFile(path));
            context.SetFile(path, [3]);
            Assert.Equal([3], context.TryGetFile(path));
            Assert.Equal([path], generator.GetOutputFilesSnapshot().Keys);
        } finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData(false, "", false, false)]
    [InlineData(true, "", true, true)]
    [InlineData(false, "re7:debugger", true, false)]
    public void SheetSource_IsFixedWhenTheGeneratorIsCreated(
        bool download, string tags, bool downloadEnabled, bool downloadsItemPlacements) {
        var configuration = new RandomizerConfiguration();
        configuration["debug-download-data"] = download;
        configuration["tags"] = tags;
        using var generator = TestGenerator.CreateWithoutGame(configuration);

        configuration["debug-download-data"] = !download;
        configuration["tags"] = "";
        var dynamicData = generator.GetService<DynamicData>();

        Assert.Equal(downloadEnabled, dynamicData.DownloadEnabled);
        Assert.Equal(downloadsItemPlacements, dynamicData.ShouldDownload(DynamicDataName.ItemPlacements));
        Assert.Equal(downloadEnabled, dynamicData.ShouldDownload(DynamicDataName.DebugRecipes));
    }

    [Fact]
    public void UserConfiguration_ComesFromTheRequestNotTheProfile() {
        var input = new RandomizerInput { UserName = "BawkBaSoup", Configuration = new RandomizerConfiguration() };
        input.Configuration["tags"] = "re7:debugger";
        input.Configuration["username"] = "someone-else";
        var options = new RandomizerOptions { GameInputPath = "", UserTags = ["re7:tester", "patron"] };

        Re7Randomizer.SetUserConfiguration(input, options);

        Assert.Equal("BawkBaSoup", input.Configuration.GetValueOrDefault<string>("username"));
        Assert.Equal("re7:tester,patron", input.Configuration.GetValueOrDefault<string>("tags"));
        Assert.Equal("bawk", input.Configuration.GetValueOrDefault<string>("special"));
    }

    [Theory]
    [InlineData(false, "")]
    [InlineData(true, "re7:tester")]
    public void BetaSeeds_RequireTheTesterTag(bool beta, string expected) {
        var input = new RandomizerInput { Configuration = TestArchives.Configuration(withRuntime: false) };
        var options = new RandomizerOptions { GameInputPath = "", Beta = beta };
        using var generator = new Re7RandomizerGenerator(new Re7Randomizer(), input, options, new DummyRandomizerProgress());

        Assert.Equal(expected, generator.BuildOutput().RequiredUserTags);
    }

    [Theory]
    [InlineData("-o", "out/seed.pak", "out/seed.pak", "out/seed.pak", "out", "Pak")]
    [InlineData("--output", "out/seed.PAK", "out/seed.PAK", "out/seed.PAK.pak", "out", "Pak")]
    [InlineData("--output=out/seed.pak", null, "out/seed.pak", "out/seed.pak", "out", "Pak")]
    [InlineData("-o", "seed.pak", "seed.pak", "seed.pak", ".", "Pak")]
    [InlineData("-o", "out/loose", "out/loose", "out/loose", "out/loose", "Directory")]
    [InlineData("-o", "out/seed.zip", "out/seed.zip", "out/seed.zip", "out", "Zip")]
    [InlineData("-o", "out/seed.Zip", "out/seed.Zip", "out/seed.Zip.zip", "out", "Zip")]
    public void GenerateOutput_NamesOneInstallFolderWhateverTheExtensionCase(
        string option, string? value, string path, string libraryPath, string directory, string kindName) {
        var kind = Enum.Parse<OutputKind>(kindName);
        var input = Directory.CreateTempSubdirectory("biorand-re7-input-").FullName;
        try {
            string[] args = value == null
                ? ["generate", "-s", "1", "-i", input, option]
                : ["generate", "-s", "1", "-i", input, option, value];

            Assert.Null(Re7RandomizerApp.Prepare(ref args, out var output));

            Assert.NotNull(output);
            Assert.Equal(Path.GetFullPath(path), output.Path);
            Assert.Equal(kind, output.Kind);
            Assert.Equal(Path.GetFullPath(directory), output.Directory);
            Assert.Equal(Path.GetFullPath(libraryPath), output.LibraryPath);
            Assert.EndsWith(output.LibraryPath, args[^1], StringComparison.Ordinal);
            if (kind != OutputKind.Directory) {
                Assert.EndsWith(kind == OutputKind.Pak ? ".pak" : ".zip", args[^1], StringComparison.Ordinal);
                Assert.Equal(output.Directory, Path.GetDirectoryName(output.LibraryPath));
            }
        } finally { Directory.Delete(input, true); }
    }

    [Fact]
    public void GenerateOutput_RenamesTheLibraryFileToTheRequestedName() {
        var root = Directory.CreateTempSubdirectory("biorand-re7-output-").FullName;
        try {
            var output = GenerateOutput.FromPath(Path.Combine(root, "seed.PAK"));
            File.WriteAllBytes(output.Path, [1]);
            File.WriteAllBytes(output.LibraryPath, [2]);

            output.Complete();

            Assert.Equal(["seed.PAK"], Directory.GetFiles(root).Select(Path.GetFileName));
            Assert.Equal([2], File.ReadAllBytes(output.Path));

            File.WriteAllBytes(output.LibraryPath, [3]);
            output.Discard();
            Assert.Equal([2], File.ReadAllBytes(output.Path));
            Assert.False(File.Exists(output.LibraryPath));
        } finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData("-s", "random", 2)]
    [InlineData("--seed", "random", 2)]
    [InlineData("--seed=random", null, 1)]
    [InlineData("-s:random", null, 1)]
    public void Generate_RandomSeedIsPickedByTheHostAndLogged(string option, string? value, int seedIndex) {
        var input = Directory.CreateTempSubdirectory("biorand-re7-input-").FullName;
        try {
            string[] seed = value == null ? [option] : [option, value];
            string[] args = ["generate", .. seed, "-i", input, "-o", Path.Combine(input, "out")];
            using var log = new StringWriter();

            Assert.Null(Re7RandomizerApp.Prepare(ref args, out _, () => 357436, log));

            Assert.Equal(value == null ? option.Replace("random", "357436") : "357436", args[seedIndex]);
            Assert.DoesNotContain(args, arg => arg.Contains("random", StringComparison.Ordinal));
            Assert.Equal("Random seed: 357436" + Environment.NewLine, log.ToString());
        } finally { Directory.Delete(input, true); }
    }

    [Fact]
    public void Host_PicksTheSeedForGenerateRandom() {
        var input = Directory.CreateTempSubdirectory("biorand-re7-input-").FullName;
        try {
            var app = Program.CreateApp();
            string[] args = ["generate", "-s", "random", "-i", input, "-o", Path.Combine(input, "out")];
            using var log = new StringWriter();

            Assert.NotNull(app.RandomSeedSource);
            Assert.Null(Re7RandomizerApp.Prepare(ref args, out _, app.RandomSeedSource, log));

            var seed = int.Parse(args[2], CultureInfo.InvariantCulture);
            Assert.InRange(seed, 0, int.MaxValue);
            Assert.Equal($"Random seed: {seed}" + Environment.NewLine, log.ToString());
            Assert.NotEqual(1, Enumerable.Range(0, 20).Select(_ => app.RandomSeedSource()).Distinct().Count());
        } finally { Directory.Delete(input, true); }
    }

    [Fact]
    public void Generate_NumericSeedIsLeftAloneAndAsksForNoRandomSeed() {
        var input = Directory.CreateTempSubdirectory("biorand-re7-input-").FullName;
        try {
            string[] args = ["generate", "-s", "42", "-i", input, "-o", Path.Combine(input, "out")];
            using var log = new StringWriter();

            Assert.Null(Re7RandomizerApp.Prepare(
                ref args, out _, () => throw new InvalidOperationException("No seed was asked for."), log));

            Assert.Equal("42", args[2]);
            Assert.Empty(log.ToString());
        } finally { Directory.Delete(input, true); }
    }

    [Fact]
    public void Generate_RandomSeedWithoutASourceIsAnErrorNotACrash() {
        var input = Directory.CreateTempSubdirectory("biorand-re7-input-").FullName;
        try {
            using var error = new StringWriter();
            using var log = new StringWriter();

            var exitCode = new Re7RandomizerApp().Run(
                ["generate", "-s", "random", "-i", input, "-o", Path.Combine(input, "out")], error, log);

            Assert.Equal(1, exitCode);
            Assert.Contains("--seed random", error.ToString());
            Assert.Empty(log.ToString());
            Assert.Empty(Directory.GetFileSystemEntries(input));
        } finally { Directory.Delete(input, true); }
    }

    [Theory]
    [InlineData("setup")]
    [InlineData("agent")]
    [InlineData("update")]
    public void OtherCommands_HaveNoGenerateOutput(string command) {
        string[] args = [command, "-o", "out/loose"];

        Assert.Null(Re7RandomizerApp.Prepare(ref args, out var output));

        Assert.Null(output);
        Assert.Equal([command, "-o", "out/loose"], args);
    }

    [Theory]
    [InlineData("re_chunk_000.pak.patch_002.pak")]
    [InlineData("re_chunk_000.pak.patch_002.PAK")]
    public void GenerateOutput_RejectsPakNameThatWouldBeOverwrittenBySharedAssets(string name) {
        var root = Directory.CreateTempSubdirectory("biorand-re7-output-").FullName;
        try {
            var target = Path.Combine(root, name);
            File.WriteAllText(target, "previous install");
            using var error = new StringWriter();

            var exitCode = new Re7RandomizerApp().Run(["generate", "-s", "1", "-i", root, "-o", target], error);

            Assert.NotEqual(0, exitCode);
            Assert.Contains("Output filename conflicts with bundled asset PAK", error.ToString());
            Assert.Equal("previous install", File.ReadAllText(target));
            Assert.Equal([name], Directory.GetFileSystemEntries(root).Select(Path.GetFileName));
        } finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData("missing.pak")]
    [InlineData("missing-directory")]
    public void MissingInput_ReportsActionableErrorBeforeGeneration(string name) {
        var root = Directory.CreateTempSubdirectory("biorand-re7-output-").FullName;
        try {
            using var error = new StringWriter();
            var outputPath = Path.Combine(root, "output.pak");

            var exitCode = new Re7RandomizerApp().Run(
                ["generate", "--seed", "357436", "--input", Path.Combine(root, name), "--output", outputPath], error);

            Assert.NotEqual(0, exitCode);
            Assert.Contains("Input not found:", error.ToString());
            Assert.Contains("--input", error.ToString());
            Assert.Empty(Directory.GetFileSystemEntries(root));
        } finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task Generate_WithoutAProfileUsesTheDefaultProfile() {
        var expected = Re7RandomizerConfigurationDefinition.Create().GetDefault();
        var input = new RandomizerInput { Seed = 1 };
        var options = new RandomizerOptions { GameInputPath = "" };

        using var generator = (Re7RandomizerGenerator)await new Re7Randomizer()
            .CreateGeneratorAsync(input, options, new DummyRandomizerProgress());

        using var profile = JsonDocument.Parse(EmbeddedData.GetFile("default-profile.json"));
        Assert.NotEmpty(profile.RootElement.EnumerateObject());
        foreach (var option in profile.RootElement.EnumerateObject()) {
            Assert.True(input.Configuration.TryGetValue(option.Name, out var actual), option.Name);
            Assert.True(expected.TryGetValue(option.Name, out var value), option.Name);
            Assert.Equal(value, actual);
        }

        Assert.True(generator.GetConfigOption<bool>("disable-mia-opening-damage"));
        Assert.Equal("12", generator.GetConfigOption<string>("random-starting-inventory-size-ethan"));
    }

    [Fact]
    public async Task Generate_KeepsAGivenProfile() {
        var input = new RandomizerInput { Configuration = TestArchives.Configuration(withRuntime: false) };
        var given = input.Configuration.ToJson(indented: false);
        var options = new RandomizerOptions { GameInputPath = "", UserTags = [] };

        await new Re7Randomizer().CreateGeneratorAsync(input, options, new DummyRandomizerProgress());

        Assert.Equal(
            TestArchives.Configuration(withRuntime: false).GetValueOrDefault<bool>("disable-mia-opening-damage"),
            input.Configuration.GetValueOrDefault<bool>("disable-mia-opening-damage"));
        Assert.StartsWith(given.TrimEnd('}'), input.Configuration.ToJson(indented: false));
    }

    [Fact]
    public void Randomizer_KeepsNoGenerator() {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var kept = typeof(Re7Randomizer).GetFields(flags)
            .Where(field => typeof(IReeRandomizerGenerator).IsAssignableFrom(field.FieldType))
            .Select(field => field.Name);

        Assert.Empty(kept);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Generator_ClosesItsInputPakWhenTheSeedIsBuiltOrFails(bool fails) {
        var root = Directory.CreateTempSubdirectory("biorand-re7-input-").FullName;
        try {
            const string path = "natives/stm/test.bin";
            var builder = new PakFileBuilder();
            builder.AddEntry(path, [1, 2, 3]);
            var pakPath = Path.Combine(root, "input.pak");
            builder.Save(pakPath, CompressionKind.Zstd);
            var input = new RandomizerInput { Configuration = TestArchives.Configuration(withRuntime: false) };
            var generator = TestGenerator.Create(input, pakPath);
            IReeRandomizerContext context = generator;
            Assert.Equal([1, 2, 3], context.TryGetFile(path));
            Assert.True(generator.IsInputPakOpen);

            if (fails) {
                Assert.ThrowsAny<Exception>(generator.GenerateCampaigns);
            } else {
                generator.BuildOutput();
            }

            Assert.False(generator.IsInputPakOpen);
        } finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("tr-TR")]
    public void GenerateCampaigns_RunsUnderTheInvariantCulture(string cultureName) {
        static int Roll(Re7RandomizerGenerator generator) => generator.GetRng("culture", 1.5, 1234567.25).Next(0, int.MaxValue);

        var previous = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        var input = new RandomizerInput { Seed = 123, Configuration = RandomizerTest.CreateFeatureTestConfiguration() };
        var options = new RandomizerOptions { GameInputPath = "" };
        var progress = new CultureProbe();
        using var generator = new Re7RandomizerGenerator(new Re7Randomizer(), input, options, progress);
        progress.Sample = () => (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture, Roll(generator));
        try {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var expected = Roll(generator);
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            Assert.NotEqual(expected, Roll(generator));

            Assert.ThrowsAny<Exception>(generator.GenerateCampaigns);

            Assert.NotEmpty(progress.Samples);
            Assert.All(progress.Samples, sample => {
                Assert.Equal(CultureInfo.InvariantCulture, sample.Culture);
                Assert.Equal(CultureInfo.InvariantCulture, sample.UICulture);
                Assert.Equal(expected, sample.Roll);
            });
            Assert.Equal(cultureName, CultureInfo.CurrentCulture.Name);
            Assert.Equal(cultureName, CultureInfo.CurrentUICulture.Name);
        } finally { (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = previous; }
    }

    private sealed class CultureProbe : IRandomizerProgress {
        public Func<(CultureInfo Culture, CultureInfo UICulture, int Roll)>? Sample { get; set; }
        public List<(CultureInfo Culture, CultureInfo UICulture, int Roll)> Samples { get; } = [];

        public void RunTask(string text, Action cb) {
            Samples.Add(Sample!());
            cb();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GenerateOutput_GetsRuntimeAndForAPakTheSharedAssetPak(bool pak) {
        var root = Directory.CreateTempSubdirectory("biorand-re7-output-").FullName;
        try {
            using var generator = TestGenerator.CreateWithoutGame(TestArchives.Configuration(withRuntime: true));
            generator.SetFile("natives/stm/seed.scn.20", [1]);
            generator.SetAdditionalOutputAssetFile("natives/stm/props/shared.mesh.220128762", [2]);
            generator.BuildOutput();

            Re7RandomizerApp.WriteCompanionFiles(generator.CompanionFiles, root, pak);

            Assert.Equal(pak, File.Exists(Path.Combine(root, "re_chunk_000.pak.patch_002.pak")));
            Assert.False(File.Exists(Path.Combine(root, "re_chunk_000.pak.patch_001.pak")));
            Assert.True(File.Exists(Path.Combine(root, "reframework/autorun/BioRand7.lua")));
            Assert.True(File.Exists(Path.Combine(root, "reframework/data/BioRand7/config.json")));
            Assert.True(File.Exists(Path.Combine(root, "config.json")));
        } finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GenerateOutput_RemovesThePreviousSeedsRuntimeItDoesNotShip(bool withRuntime) {
        const string module = "reframework/autorun/BioRand7/rng.lua";
        string[] runtime = [
            "reframework/autorun/BioRand7.lua", module,
            "reframework/data/BioRand7/config.json", "reframework/data/BioRand7/spawn_groups.json",
        ];
        string[] foreign = ["reframework/autorun/other_mod.lua", "reframework/data/other_mod/config.json", "dinput8.dll"];
        var root = Directory.CreateTempSubdirectory("biorand-re7-output-").FullName;
        try {
            foreach (var path in (string[])[.. runtime, .. foreign]) {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(root, path))!);
                File.WriteAllText(Path.Combine(root, path), "previous seed");
            }

            using var generator = TestGenerator.CreateWithoutGame(TestArchives.Configuration(withRuntime));
            generator.SetFile("natives/stm/seed.scn.20", [1]);
            generator.BuildOutput();
            Re7RandomizerApp.WriteCompanionFiles(generator.CompanionFiles, root, pak: true);

            Assert.All(runtime, path => Assert.Equal(withRuntime, File.Exists(Path.Combine(root, path))));
            Assert.Equal(withRuntime, Directory.Exists(Path.Combine(root, "reframework/autorun/BioRand7")));
            Assert.Equal(withRuntime, Directory.Exists(Path.Combine(root, "reframework/data/BioRand7")));
            Assert.All(foreign, path => Assert.Equal("previous seed", File.ReadAllText(Path.Combine(root, path))));
            if (withRuntime) {
                Assert.Equal(EmbeddedData.GetFile(module), File.ReadAllBytes(Path.Combine(root, module)));
                Assert.NotEqual("previous seed", File.ReadAllText(Path.Combine(root, "reframework/data/BioRand7/config.json")));
            }
        } finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GenerateOutput_WritesIntoAnEmptyGameFolderWhenTheSeedShipsNoRuntime(bool pak) {
        var root = Directory.CreateTempSubdirectory("biorand-re7-output-").FullName;
        try {
            using var generator = TestGenerator.CreateWithoutGame(TestArchives.Configuration(withRuntime: false));
            generator.SetFile("natives/stm/seed.scn.20", [1]);
            generator.SetAdditionalOutputAssetFile("natives/stm/props/shared.mesh.220128762", [2]);
            generator.BuildOutput();

            Assert.Empty(Re7RandomizerApp.FindRetiredRuntimeFiles(generator.CompanionFiles, root));
            Re7RandomizerApp.WriteCompanionFiles(generator.CompanionFiles, root, pak);

            Assert.Equal(pak, File.Exists(Path.Combine(root, "re_chunk_000.pak.patch_002.pak")));
            Assert.True(File.Exists(Path.Combine(root, "config.json")));
            Assert.False(Directory.Exists(Path.Combine(root, "reframework")));
        } finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GenerateOutput_KeepsScriptsItDoesNotShipBesideItsModules(bool withRuntime) {
        string[] kept = [
            "reframework/autorun/BioRand7/dlc_weapon_lab.lua",
            "reframework/autorun/BioRand7/retired_module.lua",
            "reframework/autorun/BioRand7/research/probe.lua",
            "reframework/data/BioRand7/dlc_weapon_lab.json",
        ];
        const string shipped = "reframework/autorun/BioRand7/rng.lua";
        var root = Directory.CreateTempSubdirectory("biorand-re7-output-").FullName;
        try {
            foreach (var path in (string[])[.. kept, shipped]) {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(root, path))!);
                File.WriteAllText(Path.Combine(root, path), "mine");
            }

            using var generator = TestGenerator.CreateWithoutGame(TestArchives.Configuration(withRuntime));
            generator.BuildOutput();
            Re7RandomizerApp.WriteCompanionFiles(generator.CompanionFiles, root, pak: true);

            Assert.All(kept, path => Assert.Equal("mine", File.ReadAllText(Path.Combine(root, path))));
            Assert.Equal(withRuntime, File.Exists(Path.Combine(root, shipped)));
        } finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void RuntimeFiles_ListEveryFileASeedInstallsForREFramework() {
        using var generator = TestGenerator.CreateWithoutGame(TestArchives.Configuration(withRuntime: true));
        generator.BuildOutput();

        var installed = generator.CompanionFiles.Keys
            .Where(path => path.StartsWith("reframework/", StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal);

        var expected = generator.DebugArtifacts
            ? Re7RandomizerGenerator.RuntimeFiles
            : Re7RandomizerGenerator.RuntimeFiles.RemoveRange(Re7RandomizerGenerator.DebugArtifactFiles);
        Assert.Equal(expected.Order(StringComparer.Ordinal), installed);
    }

    [Fact]
    public void GenerateOutput_KeepsFilesItNeverInstalledInTheRuntimeFolders() {
        string[] kept = ["reframework/data/BioRand7/notes.txt", "reframework/autorun/BioRand7/readme.txt"];
        var root = Directory.CreateTempSubdirectory("biorand-re7-output-").FullName;
        try {
            foreach (var path in kept) {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(root, path))!);
                File.WriteAllText(Path.Combine(root, path), "mine");
            }

            using var generator = TestGenerator.CreateWithoutGame(TestArchives.Configuration(withRuntime: false));
            generator.BuildOutput();
            Re7RandomizerApp.WriteCompanionFiles(generator.CompanionFiles, root, pak: false);

            Assert.All(kept, path => Assert.Equal("mine", File.ReadAllText(Path.Combine(root, path))));
        } finally { Directory.Delete(root, true); }
    }
}
