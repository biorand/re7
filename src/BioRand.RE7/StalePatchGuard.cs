using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Package;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
using BioRand.RE7.Services;

namespace BioRand.RE7;

internal static class StalePatchGuard {
    internal const string SeedMarkerPath = "natives/stm/biorand/re7seed.txt";
    internal static readonly ImmutableArray<byte> SeedMarkerData = [.. "BioRand RE7 seed"u8];

    internal static readonly ImmutableArray<string> LegacyMarkerPaths = [
        .. Enumerable.Range(1, 23).Select(number => BirthdaySkillInventoryImport.GetItemResourceScenePath($"skl{number:000}")),
    ];

    internal static readonly ImmutableArray<string> MarkerPaths = [SeedMarkerPath, .. LegacyMarkerPaths];

    public static void ThrowIfInputLayersBiorandPatch(string inputPath) {
        var stale = FindBiorandPatch(inputPath);
        if (stale == null)
            return;

        throw new RandomizerUserException(
            $"'{Path.GetFileName(stale)}' next to the input pak is a BioRand patch from an earlier seed. " +
            "Every patch_NNN.pak beside the input is read as part of the game, so that seed's changes " +
            $"would be randomized again. Move it out of '{Path.GetDirectoryName(stale)}' and generate again.");
    }

    internal static string? FindBiorandPatch(string inputPath) {
        if (!inputPath.EndsWith(".pak", StringComparison.OrdinalIgnoreCase) || !File.Exists(inputPath))
            return null;

        var fileName = Path.GetFileName(inputPath);
        var directory = Path.GetDirectoryName(Path.GetFullPath(inputPath))!;
        return Directory.GetFiles(directory)
            .Where(x => IsPatchOf(Path.GetFileName(x), fileName))
            .Order(StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(IsBiorandPak);
    }

    private static bool IsPatchOf(string candidate, string baseFileName) {
        var match = Regex.Match(candidate, @"^(.*)\.patch_([0-9]{3})\.pak$", RegexOptions.IgnoreCase);
        return match.Success && string.Equals(match.Groups[1].Value, baseFileName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsBiorandPak(string path) {
        using var pak = new PakFile(path);
        return MarkerPaths.Any(x => pak.GetEntryData(x) != null);
    }
}
