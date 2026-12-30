using System.Collections.Immutable;

namespace BioRand.RE7.Metadata;

internal static class DlcBaselineAssets {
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
