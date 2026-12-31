using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Package;
using Spectre.Console;
using Spectre.Console.Cli;
using System.Text.RegularExpressions;

namespace BioRand.RE7.Commands;

internal sealed class SetupCommand : Command<SetupCommand.Settings> {
    internal const string Name = "setup";

    public sealed class Settings : CommandSettings {
        [CommandOption("-i|--input")]
        public string? InputPath { get; init; }

        [CommandOption("-o|--output")]
        public string? OutputPath { get; init; }
    }

    internal static int Run(string[] args, IReeRandomizer randomizer) {
        var app = new CommandApp();
        app.Configure(config => {
            config.PropagateExceptions();
            config.AddCommand<SetupCommand>(Name).WithData(randomizer);
        });
        return app.Run(args);
    }

    public override ValidationResult Validate(CommandContext context, Settings settings) {
        if (settings.InputPath == null)
            return ValidationResult.Error("Input path not specified");
        if (settings.OutputPath == null)
            return ValidationResult.Error("Output path not specified");
        return base.Validate(context, settings);
    }

    public override int Execute(CommandContext context, Settings settings) {
        Extract((IReeRandomizer)context.Data!, settings.InputPath!, settings.OutputPath!, Console.Out);
        return 0;
    }

    internal static void Extract(IReeRandomizer randomizer, string gamePath, string outputPath, TextWriter log) {
        using var gamePaks = new RePakCollection(gamePath);
        if (outputPath.EndsWith(".pak", StringComparison.OrdinalIgnoreCase)) {
            var baseline = new PakFileBuilder();
            foreach (var (path, data) in ReadBaselineFiles(randomizer, gamePaks, log)) {
                baseline.AddEntry(path, data);
            }

            baseline.Save(outputPath, CompressionKind.Zstd);
            return;
        }

        foreach (var (path, data) in ReadBaselineFiles(randomizer, gamePaks, log)) {
            var filePath = Path.Combine(outputPath, path);
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            File.WriteAllBytes(filePath, data);
        }
    }

    private static IEnumerable<(string Path, byte[] Data)> ReadBaselineFiles(
        IReeRandomizer randomizer, IPakFile gamePaks, TextWriter log) {
        var patterns = randomizer.PakExtractFileNamePatterns
            .Select(pattern => new Regex(pattern, RegexOptions.IgnoreCase))
            .ToArray();
        foreach (var path in randomizer.PakList.Entries) {
            if (!patterns.Any(pattern => pattern.IsMatch(path)))
                continue;

            var data = gamePaks.GetEntryData(path);
            if (data == null) {
                log.WriteLine($"X {path}");
                continue;
            }

            yield return (path, data);
            log.WriteLine($"* {path}");
        }
    }
}
