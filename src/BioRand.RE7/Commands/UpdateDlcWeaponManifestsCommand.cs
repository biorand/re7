using IntelOrca.Biohazard.REE.Package;
using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;
using BioRand.RE7.Metadata;
using BioRand.RE7.Services;

namespace BioRand.RE7.Commands;

internal sealed class UpdateDlcWeaponManifestsCommand : Command<UpdateDlcWeaponManifestsCommand.Settings> {
    internal const string Name = "update-dlc-weapon-manifests";

    public sealed class Settings : CommandSettings {
        [CommandOption("-i|--input")]
        [Description("Path to an RE7 install directory (with DLCs) or a baseline PAK file.")]
        public string? InputPath { get; init; }

        [CommandOption("-o|--output")]
        [Description("Optional output directory for manifests (defaults to src/BioRand.RE7/data).")]
        public string? OutputDirectory { get; init; }

        [CommandOption("--allow-partial")]
        [Description("Allow writing manifests when some resolved dependencies are not readable in the input PAK.")]
        public bool AllowPartial { get; init; }
    }

    public override ValidationResult Validate(CommandContext context, Settings settings) {
        if (string.IsNullOrWhiteSpace(settings.InputPath)) {
            return ValidationResult.Error("Input path (-i|--input) not specified.");
        }
        if (!File.Exists(settings.InputPath) && !Directory.Exists(settings.InputPath)) {
            return ValidationResult.Error($"Input path not found: {settings.InputPath}");
        }
        return base.Validate(context, settings);
    }

    public override int Execute(CommandContext context, Settings settings) {
        var dataDir = settings.OutputDirectory;
        if (string.IsNullOrWhiteSpace(dataDir)) {
            var sourceDir = UpdateCommand.FindSourceDirectory();
            if (sourceDir == null) {
                AnsiConsole.MarkupLine("[red]Project source directory not found. Specify --output.[/]");
                return 1;
            }
            dataDir = Path.Combine(sourceDir, "BioRand.RE7", EmbeddedData.DataDirectoryName);
        }

        DlcWeaponManifestResult result;
        if (Directory.Exists(settings.InputPath)) {
            using var pak = new RePakCollection(settings.InputPath);
            result = DlcWeaponManifestGenerator.Collect(pak);
        } else {
            using var pak = new PakFile(settings.InputPath!);
            result = DlcWeaponManifestGenerator.Collect(pak);
        }

        if (result.UnresolvedReferences.Length > 0) {
            AnsiConsole.MarkupLineInterpolated($"[red]Found {result.UnresolvedReferences.Length} unresolved reference(s):[/]");
            foreach (var item in result.UnresolvedReferences) {
                AnsiConsole.MarkupLineInterpolated($"  [red]{item}[/]");
            }
            return 1;
        }

        if (!settings.AllowPartial && result.UnreadableAssets.Length > 0) {
            AnsiConsole.MarkupLineInterpolated($"[red]Found {result.UnreadableAssets.Length} unreadable DLC asset(s) (pass a full DLC install or --allow-partial):[/]");
            foreach (var item in result.UnreadableAssets) {
                AnsiConsole.MarkupLineInterpolated($"  [yellow]{item}[/]");
            }
            return 1;
        }

        Directory.CreateDirectory(dataDir);
        var written = DlcWeaponManifestGenerator.RewriteManifests(dataDir, result);
        foreach (var (name, count) in written) {
            AnsiConsole.MarkupLineInterpolated($"[green]{Path.Combine(dataDir, name)}: {count} asset(s).[/]");
        }
        AnsiConsole.MarkupLineInterpolated($"[green]Total unique DLC weapon assets: {result.AllAssets.Length}.[/]");
        return 0;
    }
}
