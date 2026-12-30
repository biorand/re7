using BioRand.RE7.Services;
using BioRand.RE7.Scenes;
using IntelOrca.Biohazard.REE.Rsz;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.SpawnGroup)]
internal sealed class SpawnGroupModifier(IReeRandomizerContext context) : Modifier {
    public override void Apply(RandomizerLogger logger) {
        var service = context.GetService<SpawnGroupService>();
        if (service.Membership.Count == 0 && service.RetiredSpawnInfos.Count == 0) return;
        var members = new Dictionary<string, List<SpawnGroupMember>>(StringComparer.OrdinalIgnoreCase);
        var controlled = new HashSet<Guid>(service.RetiredSpawnInfos);
        var runtimeGuids = new HashSet<Guid>();
        foreach (var sceneGroup in service.Membership.OrderBy(x => x.Key).GroupBy(x => x.Value.Scene)) {
            context.EditScene(sceneGroup.Key, scene => {
                foreach (var (guid, member) in sceneGroup) {
                    var gameObject = scene.FindGameObject(guid);
                    if (gameObject == null) {
                        if (service.Suppressed.Contains(guid)) {
                            controlled.Add(guid);
                            continue;
                        }
                        throw new InvalidDataException($"SpawnGroup '{member.Group}' cannot find enemy {guid} in {member.Scene}.");
                    }
                    var spawn = gameObject.FindComponent<app.EnemySpawnInfo>();
                    if (spawn == null) {
                        var (actor, saveGuid) = PrepareStaticActor(gameObject, context);
                        if (saveGuid == Guid.Empty || !runtimeGuids.Add(saveGuid))
                            throw new InvalidDataException($"SpawnGroup member {guid} has an empty or duplicate runtime save GUID.");
                        scene = scene.UpdateGameObject(actor);
                        if (!service.Suppressed.Contains(guid)) {
                            if (!members.TryGetValue(member.Group, out var actors)) members[member.Group] = actors = [];
                            actors.Add(new(member.Scene, guid, saveGuid, member.Aggro, "static"));
                        }
                        continue;
                    }
                    if (!SupportsGeneratorAlias(spawn.UnitAlias))
                        throw new InvalidDataException($"SpawnGroup '{member.Group}' has an unsupported enemy spawn slot: {guid}.");
                    if (!EnemySpawnInfoRules.IsExtraEnemySpawnInfo(gameObject) &&
                        !EnemySpawnInfoRules.ShouldReplaceSpawnInfo(gameObject))
                        throw new InvalidDataException($"SpawnGroup '{member.Group}' targets a protected native encounter: {guid}.");
                    if (spawn.MyGUID == Guid.Empty || !runtimeGuids.Add(spawn.MyGUID))
                        throw new InvalidDataException($"SpawnGroup member {guid} has an empty or duplicate runtime save GUID.");
                    spawn.autoSpawnParameter.IsAutoSpawnedAtLoad = false;
                    spawn.autoSpawnParameter.AutoSpawnedXZRange = 0;
                    spawn.autoSpawnParameter.AutoSpawnedYRange = 0;
                    foreach (var condition in spawn.RespawnConditions)
                        condition.respawnCondition.IsUse = false;
                    spawn.suspendParameter.IsOnTheSpot = true;
                    spawn.suspendParameter.IsForgetBackup = false;
                    spawn.suspendParameter.isUseSelfSuspend = false;
                    spawn.suspendParameter.inCameraCondition.IsUseCheck = false;
                    spawn.resumeParameter.inCameraCondition.IsUseCheck = false;
                    scene = scene.UpdateGameObject(gameObject.AddOrUpdateComponent(spawn));
                    controlled.Add(guid);
                    if (service.Suppressed.Contains(guid)) continue;
                    if (!members.TryGetValue(member.Group, out var list)) members[member.Group] = list = [];
                    list.Add(new(member.Scene, guid, spawn.MyGUID, member.Aggro));
                }
                return scene;
            });
        }
        var paths = AreaDefinitionRepository.Default.All.Where(x => x.Dlc == null).Select(x => x.Path)
            .Concat(service.Membership.Values.Select(x => x.Scene))
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal);
        foreach (var path in paths) {
            var session = context.Scenes().Open(path);
            var changed = false;
            var updated = session.Scene.Visit(node => {
                if (node is RszObjectNode spawnUnit && spawnUnit.Type.Name == "app.CharacterExistZoneGroup.SpawnUnit" &&
                    service.RetiredSpawnInfos.Contains(spawnUnit.Get<Guid>("spawnInfo"))) {
                    changed = true;
                    return spawnUnit.SetField("isUse", false).SetField("spawnInfo", Guid.Empty);
                }
                if (node is RszObjectNode action && action.Type.Name == "app.fsm.EnemyGenerate" &&
                    controlled.Contains(action.Get<Guid>("SpawnInfo"))) {
                    changed = true;
                    return action.SetField("v0_Enabled", false).SetField("SpawnInfo", Guid.Empty);
                }
                return node;
            });
            if (!changed) continue;
            session.Edit(_ => updated);
        }
        service.SetManifest(members.OrderBy(x => x.Key, StringComparer.Ordinal).Select(pair =>
            new SpawnGroupManifestEntry(pair.Key, service.Definitions[pair.Key].Conditions, pair.Value)).ToList());
        logger.LogLine($"SpawnGroups: {members.Count} groups controlling {members.Values.Sum(x => x.Count)} enemy spawn slots.");
    }

    private static (RszGameObject Actor, Guid SaveGuid) PrepareStaticActor(RszGameObject actor, IReeRandomizerContext context) {
        var save = actor.FindComponent("app.Em3300.Em3300Save");
        if (save == null && actor.Name.StartsWith($"{ExtraEnemySceneBuilder.StaticPrefix}_Em2000_", StringComparison.Ordinal)) {
            save = context.TypeRepository.Create("app.OtherObjectSave")
                .SetField("Enabled", true)
                .SetField("SaveGUID", context.GetRng("spawn-groups/static-state", actor.Guid).NextGuid())
                .SetField("IsNotSaveBasicData", true);
            actor = actor.AddOrUpdateComponent(save);
        }
        if (save == null || (actor.Name != "Em3300_Static" &&
            !actor.Name.StartsWith(ExtraEnemySceneBuilder.StaticPrefix + "_", StringComparison.Ordinal)))
            throw new InvalidDataException($"SpawnGroups cannot control an unsupported or original scripted static actor: {actor.Guid}.");
        actor = actor.WithSettings(actor.Settings.SetField("Update", false).SetField("Draw", false));
        return (actor, save.Get<Guid>("SaveGUID"));
    }

    private bool SupportsGeneratorAlias(string alias) {
        if (alias is "Em5511" or "Em5512") alias = "Em5510";
        var definition = EnemyDefinitions.Instance.FromId(alias);
        return definition?.SpawnOptionType != null && definition.IsAllowed(context);
    }

}
