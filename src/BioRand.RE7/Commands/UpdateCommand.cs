using BioRand.RE7.Services;
using Spectre.Console;
using Spectre.Console.Cli;
using System.Threading.Tasks;

namespace BioRand.RE7.Commands;

internal sealed class UpdateCommand : AsyncCommand<UpdateCommand.Settings> {
    public sealed class Settings : CommandSettings {
    }

    public override async Task<int>
        ExecuteAsync(CommandContext context, Settings settings) {
        var sourceDir = FindSourceDirectory();
        if (sourceDir == null) {
            AnsiConsole.MarkupLine("[red]Project source directory not found.[/]");
            return 1;
        }

        var dataDir = Path.Combine(sourceDir, "BioRand.RE7", "data");

        var dynamicData = new DynamicData(download: true);
        var failed = false;
        foreach (var dataName in Enum.GetValues<DynamicDataName>()) {
            var filename = DynamicData.GetFileName(dataName)!;

            var destinationPath = Path.Combine(dataDir, filename);
            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
            try {
                var fileBytes = dynamicData.GetData(dataName)!;

                if (fileBytes.Length == 0) {
                    AnsiConsole.MarkupLineInterpolated($"[yellow]Skipped empty file {destinationPath} (0 bytes)[/]");
                    continue;
                }

                await File.WriteAllBytesAsync(destinationPath, fileBytes);
                AnsiConsole.MarkupLineInterpolated(
                    $"[green]Downloaded and overwrote: {destinationPath} ({fileBytes.Length} bytes)[/]");
            }
            catch (Exception ex) {
                failed = true;
                AnsiConsole.MarkupLineInterpolated($"[red]Failed to update {filename}: {ex.Message}[/]");
            }
        }

        return failed ? 1 : 0;
    }

    internal static string? FindSourceDirectory(string? startDirectory = null) {
        var directory = new DirectoryInfo(startDirectory ?? Directory.GetCurrentDirectory());
        while (directory != null) {
            if (IsSourceDirectory(directory.FullName)) {
                return directory.FullName;
            }

            var nestedSourceDirectory = Path.Combine(directory.FullName, "src");
            if (IsSourceDirectory(nestedSourceDirectory)) {
                return Path.GetFullPath(nestedSourceDirectory);
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static bool IsSourceDirectory(string path)
        => Directory.Exists(Path.Combine(path, "BioRand.RE7", "data"));
}
