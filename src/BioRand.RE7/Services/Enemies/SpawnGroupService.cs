using BioRand.RE7.Modifiers;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal sealed class SpawnGroupService {
    public Dictionary<string, SpawnGroupDefinition> Definitions { get; }
    public Dictionary<Guid, (string Scene, string Group, bool Aggro)> Membership { get; } = [];
    public HashSet<Guid> Suppressed { get; } = [];
    public HashSet<Guid> RetiredSpawnInfos { get; } = [];
    public SpawnGroupManifest Manifest { get; private set; }

    public SpawnGroupService(IReeRandomizerContext context) {
        Definitions = SpawnGroupTable.Parse(context.GetService<DynamicData>().GetData(DynamicDataName.SpawnGroups)!);
        Manifest = new(2, context.Seed, []);
        foreach (var row in Csv.Deserialize<PlacementRow>(context.GetService<DynamicData>().GetData(DynamicDataName.Enemies)!)) {
            if (string.IsNullOrWhiteSpace(row.SpawnGroup)) continue;
            if (!DlcContent.IsAllowed(context) && (!string.IsNullOrWhiteSpace(row.Dlc) ||
                DlcTypeExtensions.FromPakFileName(row.SceneFile) != null))
                continue;
            var rule = context.GetService<EnemyPlacementService>().GetRule(row.SceneFile, row.Guid);
            if (rule.Preserve || rule.Cull) continue;
            if (!string.IsNullOrWhiteSpace(row.Dlc))
                throw new InvalidDataException($"SpawnGroup '{row.SpawnGroup}' does not support DLC encounters.");
            if (!row.IsSpawnInfo || row.Guid == Guid.Empty)
                throw new InvalidDataException($"SpawnGroup '{row.SpawnGroup}' requires a valid EnemySpawnInfo: {row.Guid}.");
            Register(row.SceneFile, row.Guid, row.SpawnGroup, rule.Aggro);
        }
    }

    public void Register(string scene, Guid guid, string name, bool aggro = false) {
        name = name.Trim();
        if (name.Length == 0) return;
        if (!Definitions.TryGetValue(name, out var definition))
            throw new InvalidDataException($"Unknown SpawnGroup '{name}' for {guid} in {scene}.");
        if (string.IsNullOrWhiteSpace(scene) || !ScriptedSceneSafety.AllowsEnemyMutation(scene))
            throw new InvalidDataException($"SpawnGroup '{name}' cannot control scripted flashback placements.");
        var membership = (scene.Replace('\\', '/').ToLowerInvariant(), definition.Name, aggro);
        if (Membership.TryGetValue(guid, out var existing) && existing != membership)
            throw new InvalidDataException($"Conflicting SpawnGroups for enemy {guid}.");
        Membership[guid] = membership;
    }

    public void ReplaceWithStatic(Guid source, Guid actor) {
        RetiredSpawnInfos.Add(source);
        if (!Membership.Remove(source, out var member)) return;
        Register(member.Scene, actor, member.Group, member.Aggro);
    }

    public void RetireSpawnInfo(Guid guid) {
        RetiredSpawnInfos.Add(guid);
        Suppress(guid);
    }

    public void RegisterDuplicate(Guid source, Guid clone) {
        if (Membership.TryGetValue(source, out var member)) {
            Register(member.Scene, clone, member.Group, member.Aggro);
            if (Suppressed.Contains(source)) Suppressed.Add(clone);
        }
    }

    public void Suppress(Guid guid) {
        if (Membership.ContainsKey(guid)) Suppressed.Add(guid);
    }

    public void SetManifest(List<SpawnGroupManifestEntry> groups) => Manifest = Manifest with { Groups = groups };

    private sealed class PlacementRow {
        public Guid Guid { get; set; }
        public string SceneFile { get; set; } = "";
        public bool IsSpawnInfo { get; set; }
        public string SpawnGroup { get; set; } = "";
        public string Dlc { get; set; } = "";
    }
}
