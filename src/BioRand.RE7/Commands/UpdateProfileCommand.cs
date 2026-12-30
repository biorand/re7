using Spectre.Console;
using Spectre.Console.Cli;

namespace BioRand.RE7.Commands;

internal sealed class UpdateProfileCommand : Command<UpdateProfileCommand.Settings> {
    public sealed class Settings : CommandSettings {
    }

    public override int Execute(CommandContext context, Settings settings) {
        var sourceDir = UpdateCommand.FindSourceDirectory();
        if (sourceDir == null) {
            AnsiConsole.MarkupLine("[red]Project source directory not found.[/]");
            return 1;
        }

        var path = Path.Combine(sourceDir, "BioRand.RE7", EmbeddedData.DataDirectoryName, DefaultProfile.FileName);
        var changes = Rewrite(path);
        foreach (var change in changes) {
            AnsiConsole.MarkupLineInterpolated($"[yellow]{change}[/]");
        }

        AnsiConsole.MarkupLineInterpolated($"[green]{path}: {changes.Count} option(s) changed.[/]");
        return 0;
    }

    internal static List<string> Rewrite(string path) {
        var current = File.Exists(path) ? File.ReadAllText(path) : "{}";
        var updated = DefaultProfile.Build(Re7RandomizerConfigurationDefinition.CreateDeclared(), current, out var changes);
        if (updated != current) {
            File.WriteAllText(path, updated);
        }

        return changes;
    }
}
