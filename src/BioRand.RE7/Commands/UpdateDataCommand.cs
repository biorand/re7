using IntelOrca.Biohazard.REE.Package;
using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;

namespace BioRand.RE7.Commands;

internal sealed class UpdateDataCommand : Command<UpdateDataCommand.Settings> {
    internal const string Name = "update-data";

    internal const string TargetTemplates = "templates";
    internal const string TargetItemDefinitions = "item-definitions";
    internal const string TargetWeaponDefinitions = "weapon-definitions";
    internal const string TargetGeneratedTypes = "generated-types";

    internal static readonly string[] AllTargets = [
        TargetTemplates,
        TargetItemDefinitions,
        TargetWeaponDefinitions,
        TargetGeneratedTypes,
    ];

    public sealed class Settings : CommandSettings {
        [CommandOption("-i|--input")]
        [Description("Path to an RE7 install directory or baseline PAK file.")]
        public string? InputPath { get; init; }

        [CommandOption("-t|--target")]
        [Description("Target(s) to regenerate: templates, item-definitions, weapon-definitions, generated-types (defaults to all).")]
        public string[]? Targets { get; init; }

        [CommandOption("-o|--output")]
        [Description("Optional output directory (defaults to src/BioRand.RE7/data and src/BioRand.RE7/REEngine).")]
        public string? OutputDirectory { get; init; }

        [CommandOption("--include-dlc")]
        [Description("Emit CH8/CH9 entries as non-selectable.")]
        public bool IncludeDlc { get; init; }

        [CommandOption("--fresh-template")]
        [Description("Rebuild template.scn.20 without preserving non-item folders from the existing template.")]
        public bool FreshTemplate { get; init; }
    }

    public override ValidationResult Validate(CommandContext context, Settings settings) {
        var targets = ResolveTargets(settings.Targets);
        foreach (var target in targets) {
            if (!AllTargets.Contains(target, StringComparer.OrdinalIgnoreCase)) {
                return ValidationResult.Error(
                    $"Unknown target '{target}'. Valid targets: {string.Join(", ", AllTargets)}.");
            }
        }

        var needsPak = targets.Any(t => !string.Equals(t, TargetGeneratedTypes, StringComparison.OrdinalIgnoreCase));
        if (needsPak) {
            if (string.IsNullOrWhiteSpace(settings.InputPath)) {
                return ValidationResult.Error("Input path (-i|--input) not specified.");
            }
            if (!File.Exists(settings.InputPath) && !Directory.Exists(settings.InputPath)) {
                return ValidationResult.Error($"Input path not found: {settings.InputPath}");
            }
        }

        return base.Validate(context, settings);
    }

    public override int Execute(CommandContext context, Settings settings) {
        var targets = ResolveTargets(settings.Targets);
        var sourceDir = UpdateCommand.FindSourceDirectory();
        var dataDir = settings.OutputDirectory;
        var reEngineDir = settings.OutputDirectory;

        if (string.IsNullOrWhiteSpace(dataDir)) {
            if (sourceDir == null) {
                AnsiConsole.MarkupLine("[red]Project source directory not found. Specify --output.[/]");
                return 1;
            }

            dataDir = Path.Combine(sourceDir, "BioRand.RE7", EmbeddedData.DataDirectoryName);
            reEngineDir = Path.Combine(sourceDir, "BioRand.RE7");
        }

        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(reEngineDir!);

        var needsPak = targets.Any(t => !string.Equals(t, TargetGeneratedTypes, StringComparison.OrdinalIgnoreCase));
        IPakFile? pak = null;
        try {
            if (needsPak) {
                pak = Directory.Exists(settings.InputPath)
                    ? new RePakCollection(settings.InputPath!)
                    : new PakFile(settings.InputPath!);
            }

            foreach (var target in targets) {
                if (string.Equals(target, TargetTemplates, StringComparison.OrdinalIgnoreCase)) {
                    var templatePath = Path.Combine(dataDir, TemplateSceneGenerator.FileName);
                    byte[]? existing = settings.FreshTemplate
                        ? null
                        : File.Exists(templatePath)
                            ? File.ReadAllBytes(templatePath)
                            : EmbeddedData.TryGetFile(TemplateSceneGenerator.FileName);
                    var bytes = TemplateSceneGenerator.Generate(pak!, settings.IncludeDlc, existing);
                    File.WriteAllBytes(templatePath, bytes);
                    AnsiConsole.MarkupLineInterpolated($"[green]{templatePath}: {bytes.Length} byte(s).[/]");
                } else if (string.Equals(target, TargetItemDefinitions, StringComparison.OrdinalIgnoreCase)) {
                    var itemPath = Path.Combine(dataDir, ItemDefinitionGenerator.FileName);
                    var existingDefinitions = ItemDefinitionGenerator.LoadExistingDefinitions(itemPath);
                    var json = ItemDefinitionGenerator.GenerateJson(pak!, settings.IncludeDlc, existingDefinitions);
                    File.WriteAllText(itemPath, json);
                    AnsiConsole.MarkupLineInterpolated($"[green]{itemPath}: {json.Length} char(s).[/]");
                } else if (string.Equals(target, TargetWeaponDefinitions, StringComparison.OrdinalIgnoreCase)) {
                    var weaponPath = Path.Combine(dataDir, WeaponDefinitionGenerator.FileName);
                    var json = WeaponDefinitionGenerator.GenerateJson(pak!, settings.IncludeDlc);
                    File.WriteAllText(weaponPath, json);
                    AnsiConsole.MarkupLineInterpolated($"[green]{weaponPath}: {json.Length} char(s).[/]");
                } else if (string.Equals(target, TargetGeneratedTypes, StringComparison.OrdinalIgnoreCase)) {
                    var sourceGeneratedTypesPath = sourceDir != null
                        ? Path.Combine(sourceDir, "BioRand.RE7", RszCodeGenerator.GeneratedTypesFileName)
                        : Path.Combine(reEngineDir!, RszCodeGenerator.GeneratedTypesFileName);
                    if (!File.Exists(sourceGeneratedTypesPath)) {
                        AnsiConsole.MarkupLineInterpolated($"[red]GeneratedTypes.cs not found at {sourceGeneratedTypesPath}.[/]");
                        return 1;
                    }

                    var outputPath = Path.Combine(reEngineDir!, RszCodeGenerator.GeneratedTypesFileName);
                    var existingSource = File.ReadAllText(sourceGeneratedTypesPath, Encoding.UTF8);
                    var regenerated = RszCodeGenerator.RegenerateGeneratedTypes(existingSource);
                    File.WriteAllText(outputPath, regenerated);
                    AnsiConsole.MarkupLineInterpolated($"[green]{outputPath}: {regenerated.Length} char(s).[/]");
                }
            }
        }
        finally {
            (pak as IDisposable)?.Dispose();
        }

        return 0;
    }

    private static string[] ResolveTargets(string[]? targets) {
        if (targets == null || targets.Length == 0)
            return AllTargets;

        return [.. targets
            .SelectMany(t => t.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }
}
