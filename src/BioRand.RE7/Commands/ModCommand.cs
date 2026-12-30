using Spectre.Console.Cli;
using System.Threading.Tasks;

namespace BioRand.RE7.Commands;

internal sealed class ModCommand : AsyncCommand<ModCommand.Settings> {
    public sealed class Settings : CommandSettings {
        [CommandOption("-m|--mod")] public string[] Mods { get; init; } = [];

        [CommandOption("-i|--input")] public string? InputPath { get; init; }

        [CommandOption("-o|--output")] public string? OutputPath { get; init; }
    }

    public override Task<int> ExecuteAsync(CommandContext context, Settings settings) {
        var mods = Re7Randomizer.ExportedMods;
        if (settings.Mods == null || settings.Mods.Length == 0) {
            Console.WriteLine("Available mods:");
            foreach (var mod in mods) {
                Console.WriteLine($"  {mod.Name} {mod.Version} by {mod.Author}");
            }

            return Task.FromResult(2);
        }

        foreach (var mod in settings.Mods) {
            if (!mods.Any(x => x.Name.Equals(mod, StringComparison.OrdinalIgnoreCase))) {
                Console.Error.WriteLine($"{mod} not found");
                return Task.FromResult(1);
            }
        }

        if (string.IsNullOrEmpty(settings.InputPath)) {
            Console.Error.WriteLine("Input not specified");
            return Task.FromResult(1);
        }

        if (string.IsNullOrEmpty(settings.OutputPath)) {
            Console.Error.WriteLine("Output location not specified");
            return Task.FromResult(1);
        }

        Directory.CreateDirectory(settings.OutputPath);
        foreach (var mod in settings.Mods) {
            var modAttribute = mods.First(x => x.Name.Equals(mod, StringComparison.OrdinalIgnoreCase));
            var modBuilder = Re7Randomizer.ExportMod(settings.InputPath, modAttribute.Name);
            modBuilder.SavePakFile(Path.Combine(settings.OutputPath, modAttribute.FileName + ".pak"));
            modBuilder.SaveFluffyZipFile(Path.Combine(settings.OutputPath, modAttribute.FileName + ".zip"));
        }

        return Task.FromResult(0);
    }
}
