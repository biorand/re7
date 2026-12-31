using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;

namespace BioRand.RE7.Commands;

internal sealed class RszToCsCommand : Command<RszToCsCommand.Settings> {
    internal const string Name = "rsz-to-cs";

    public sealed class Settings : CommandSettings {
        [CommandArgument(0, "<typeName>")]
        [Description("Full RSZ type name, e.g. app.ItemSettings.")]
        public string TypeName { get; init; } = "";

        [CommandOption("--with-enums")]
        [Description("Emit enum declarations alongside generated classes.")]
        public bool WithEnums { get; init; }

        [CommandOption("-o|--output")]
        [Description("Optional output .cs file path (writes to stdout when omitted).")]
        public string? OutputPath { get; init; }
    }

    public override ValidationResult Validate(CommandContext context, Settings settings) {
        if (string.IsNullOrWhiteSpace(settings.TypeName)) {
            return ValidationResult.Error("RSZ type name not specified.");
        }

        return base.Validate(context, settings);
    }

    public override int Execute(CommandContext context, Settings settings) {
        try {
            var code = RszCodeGenerator.Generate(settings.TypeName, settings.WithEnums);
            if (!string.IsNullOrWhiteSpace(settings.OutputPath)) {
                var fullPath = Path.GetFullPath(settings.OutputPath);
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
                File.WriteAllText(fullPath, code);
                AnsiConsole.MarkupLineInterpolated($"[green]Generated {fullPath}.[/]");
            } else {
                Console.Write(code);
            }

            return 0;
        }
        catch (ArgumentException ex) {
            AnsiConsole.MarkupLineInterpolated($"[red]{ex.Message}[/]");
            return 1;
        }
    }
}
