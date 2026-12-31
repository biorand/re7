using System.Collections.Immutable;
using BioRand.RE7.Models;

namespace BioRand.RE7.Metadata;

internal static class DlcBaselineAssets {
    internal const string SetupRequirement = "a baseline built by setup from an installation that has Not a Hero and End of Zoe";

    public static ImmutableArray<string> SetupPaths
        => Of(DlcCampaignWeapons.BaselineAssetPaths.Concat(DlcEnemies.BaselineAssetPaths));

    internal static ImmutableHashSet<string> GeneratorReadFileTypes { get; } = ImmutableHashSet.Create(
        StringComparer.OrdinalIgnoreCase, "gui", "motbank", "motfsm2", "msg", "pfb", "rcol", "scn", "user", "uvar");

    public static ImmutableArray<string> Of(IEnumerable<string> paths) => [.. paths
        .Where(IsReadByGenerator)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Order(StringComparer.Ordinal)];

    public static bool IsReadByGenerator(string path) {
        var parts = path[(path.LastIndexOf('/') + 1)..].Split('.');
        return parts.Length > 2 && GeneratorReadFileTypes.Contains(parts[1]);
    }
}
