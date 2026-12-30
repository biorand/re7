using System.Collections.Immutable;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal sealed class EnemySceneLimitService(IReeRandomizerContext context) {
    private readonly Lazy<LimitMaps> _limitMaps = new(() => LoadLimitMaps(context));

    private readonly Lazy<ImmutableDictionary<Guid, VanillaSpawnInfo>> _spawnInfos =
        new(() => LoadSpawnInfos(context));

    public bool HasSceneLimits => _limitMaps.Value.DirectSceneLimits.Count != 0;

    public int? GetMaxEnemiesForExtraScene(string sceneFile) {
        var maps = _limitMaps.Value;
        if (maps.DirectSceneLimits.TryGetValue(sceneFile, out var directLimit)) {
            return directLimit;
        }

        return null;
    }

    public int? GetMaxEnemiesForScene(string sceneFile)
        => GetMaxEnemiesForExtraScene(sceneFile);

    public bool TryGetVanillaSpawnInfo(Guid guid, out VanillaSpawnInfo spawnInfo)
        => _spawnInfos.Value.TryGetValue(guid, out spawnInfo!);

    private static LimitMaps LoadLimitMaps(IReeRandomizerContext context) {
        var rows = Csv.Deserialize<EnemySceneLimit>(context.GetService<DynamicData>().GetData(DynamicDataName.EnemyLimits)!)
            .Where(limit => !string.IsNullOrWhiteSpace(limit.SceneFile))
            .ToArray();

        var directLimits = rows
            .GroupBy(limit => limit.SceneFile, StringComparer.OrdinalIgnoreCase)
            .ToImmutableDictionary(
                group => group.Key,
                group => ClampLimit(group.Last().MaxEnemies),
                StringComparer.OrdinalIgnoreCase);

        return new LimitMaps(directLimits);
    }

    private static ImmutableDictionary<Guid, VanillaSpawnInfo> LoadSpawnInfos(IReeRandomizerContext context) {
        return Csv.Deserialize<EnemyPlacementRow>(context.GetService<DynamicData>().GetData(DynamicDataName.Enemies)!)
            .Where(row =>
                row.Enabled &&
                row.IsSpawnInfo &&
                row.Dlc == null &&
                row.Guid != Guid.Empty)
            .GroupBy(row => row.Guid)
            .ToImmutableDictionary(
                group => group.Key,
                group => {
                    var row = group.First();
                    return new VanillaSpawnInfo(row.Guid, row.EnemyID, row.SceneFile);
                });
    }

    private static int ClampLimit(int maxEnemies)
        => Math.Max(0, maxEnemies);

    internal sealed record VanillaSpawnInfo(Guid Guid, string UnitAlias, string SceneFile);

    private sealed record LimitMaps(ImmutableDictionary<string, int> DirectSceneLimits);

    private sealed class EnemyPlacementRow {
        public string EnemyID { get; set; } = "";
        public bool Enabled { get; set; }
        public DlcType? Dlc { get; set; }
        public bool IsSpawnInfo { get; set; }
        public Guid Guid { get; set; }
        public string SceneFile { get; set; } = "";
    }
}