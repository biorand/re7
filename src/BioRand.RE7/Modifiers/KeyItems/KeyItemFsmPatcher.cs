using BioRand.RE7.Scenes;
using BioRand.RE7.Services;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Rsz;
using System.Collections.Immutable;
using System.Numerics;
using BioRand.RE7.Graph;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Modifiers;

internal sealed class KeyItemFsmPatcher {
    internal const string OldHouseLevelFsmScenePath =
        "natives/stm/leveldesign/fsm/chapter3/chapter3_3/levelfsm_c03_3.scn.20";

    internal const string OldHouseShadowPuzzleProgressionTriggerName =
        "150_Main_EnterMiaCapturedRoom_ShadowPuzzleFallback";

    private const string OldHouseShadowPuzzleTriggerRngKey =
        "modifier/key-item-locations/old-house-shadow-puzzle-progress-trigger";

    private static readonly Guid _oldHouseEnterMiaCapturedRoomTriggerGuid =
        new("83eb1968-eba3-4925-8e1e-ddac00495a92");

    private static readonly Guid _oldHousePassThroughFireplaceFlagGuid =
        new("779d13a7-5296-4a4a-bf04-c92e8930cc90");

    private static readonly Vector3 _oldHouseShadowPuzzleProgressionTriggerPosition =
        new(-19.85224f, -2.963f, 92.8632f);

    private static readonly Vector3 _oldHouseShadowPuzzleProgressionTriggerScale =
        new(5f, 2.5f, 6f);

    private const uint OldHouseShadowPuzzleProgressionPassThroughFireplaceActionUid = 0xB107A200;

    private static readonly ItemDefinitionRepository _itemDefinitions = ItemDefinitionRepository.Default;
    private static readonly AreaDefinitionRepository _areaDefinitions = AreaDefinitionRepository.Default;

    private readonly KeyItemRouteData _data;

    public KeyItemFsmPatcher(KeyItemRouteData? data = null) {
        _data = data ?? KeyItemRouteData.Default;
    }

    public void AddOldHouseShadowPuzzleProgressionTrigger(IReeRandomizerContext context, RandomizerLogger logger) {
        var added = false;
        var sourceMissing = false;
        context.EditScene(OldHouseLevelFsmScenePath, scene => {
            if (scene.FindGameObject(OldHouseShadowPuzzleProgressionTriggerName) != null)
                return scene;

            var sourceTrigger = scene.FindGameObject(_oldHouseEnterMiaCapturedRoomTriggerGuid);
            if (sourceTrigger == null) {
                sourceMissing = true;
                return scene;
            }

            var trigger = sourceTrigger
                .CloneWithNewGuids(context.GetRng(OldHouseShadowPuzzleTriggerRngKey))
                .WithName(OldHouseShadowPuzzleProgressionTriggerName);
            trigger = MoveOldHouseShadowPuzzleProgressionTrigger(trigger);
            trigger = AddSetBoolAction(
                trigger,
                "c03_3_Main_PassThroughFirePlaceAgain",
                _oldHousePassThroughFireplaceFlagGuid,
                true,
                OldHouseShadowPuzzleProgressionPassThroughFireplaceActionUid);

            added = true;
            return scene.Add(context.TypeRepository,
                "MainFlow_Advanced_gimmick/c03_3_Main_150/" + OldHouseShadowPuzzleProgressionTriggerName,
                trigger);
        });

        if (added) {
            logger.LogLine(
                $"Old House shadow puzzle progression fallback added near the puzzle path in {_areaDefinitions.FormatScenePath(OldHouseLevelFsmScenePath)}.");
        } else if (sourceMissing) {
            logger.LogLine(
                $"Old House shadow puzzle progression fallback skipped: source trigger {_oldHouseEnterMiaCapturedRoomTriggerGuid} was not found.");
        }
    }

    public IReadOnlyDictionary<string, ImmutableArray<KeyItemAcquisitionFlag>> GetAcquisitionFlagsByItemId(
        IReeRandomizerContext context,
        ItemPlacementService itemPlacementService,
        IEnumerable<KeyItemRule> activeRules,
        RandomizerLogger logger) {
        var supportedIds = activeRules
            .Select(rule => rule.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<string, ImmutableArray<KeyItemAcquisitionFlag>>(StringComparer.OrdinalIgnoreCase);

        foreach (var placementGroup in itemPlacementService.MainGamePlacements
                     .Where(placement =>
                         supportedIds.Contains(placement.Id) &&
                         placement.Enabled &&
                         !placement.IsExtra &&
                         placement.Dlc == null &&
                         !ScriptedSceneSafety.IsFlashbackPath(placement.SceneFile))
                     .GroupBy(placement => placement.Id, StringComparer.OrdinalIgnoreCase)) {
            var flags = placementGroup
                .SelectMany(placement => GetPickupAcquisitionFlags(context, placement))
                .Concat(GetLevelFsmAcquisitionFlags(placementGroup.Key))
                .Distinct()
                .ToImmutableArray();
            if (flags.Length == 0)
                continue;

            var triggerOnlyFlags = flags
                .Where(flag => flag.Source == KeyItemAcquisitionFlagSource.NativeTriggerOnly)
                .ToImmutableArray();
            if (!triggerOnlyFlags.IsDefaultOrEmpty) {
                logger.LogLine(
                    $"Skipped pickup side effects for {_itemDefinitions.GetName(placementGroup.Key)}: " +
                    $"{string.Join(", ", triggerOnlyFlags.Select(flag => flag.Name))} is driven by a native trigger and must not be faked on relocated pickups.");
                flags = flags
                    .Where(flag => flag.Source != KeyItemAcquisitionFlagSource.NativeTriggerOnly)
                    .ToImmutableArray();
                if (flags.Length == 0)
                    continue;
            }

            if (HasUnsafeRelocatedPickupSideEffect(placementGroup.Key, flags)) {
                logger.LogLine(
                    $"Skipped pickup side effects for {_itemDefinitions.GetName(placementGroup.Key)}: the vanilla workshop tray flag is tied to the morgue FSM and is unsafe when relocated.");
                continue;
            }

            if (flags.Length > 1) {
                logger.LogLine(
                    $"Skipped pickup side effects for {_itemDefinitions.GetName(placementGroup.Key)}: multiple distinct vanilla pickup flags were found.");
                continue;
            }

            result[placementGroup.Key] = flags;
        }

        return result;
    }

    public static ImmutableArray<KeyItemAcquisitionFlag> GetAcquisitionFlags(
        IReadOnlyDictionary<string, ImmutableArray<KeyItemAcquisitionFlag>> acquisitionFlagsByItemId,
        string itemId)
        => acquisitionFlagsByItemId.TryGetValue(itemId, out var flags)
            ? flags
            : [];

    public static RszGameObject ApplyAcquisitionFlags(
        RszGameObject gameObject,
        ImmutableArray<KeyItemAcquisitionFlag> flags) {
        if (flags.IsDefaultOrEmpty)
            return gameObject;

        var flag = flags[0];
        return gameObject.VisitGameObjects(child => {
            var components = child.Components.ToBuilder();
            var changed = false;

            for (var i = 0; i < components.Count; i++) {
                var component = components[i];
                if (!IsPickupInteraction(component))
                    continue;

                var updated = SetFieldIfPresent(component, "SetFsmBoolFlag", flag.Name);
                updated = SetFieldIfPresent(updated, "SetFsmBoolFlagId", flag.Guid);
                updated = SetFieldIfPresent(updated, "SetFsmBoolFlagValue", flag.Value);

                if (!ReferenceEquals(updated, component)) {
                    components[i] = updated;
                    changed = true;
                }
            }

            return changed
                ? child.WithComponents(components.ToImmutable())
                : child;
        });
    }

    public static bool IsPickupInteraction(RszObjectNode component)
        => component.Type.Name.Contains("InteractDetailSearch", StringComparison.Ordinal) &&
           component.Type.FindFieldIndex("SetFsmBoolFlag") != -1;

    public static bool HasPickupInteraction(RszGameObject gameObject) {
        var result = false;
        gameObject.VisitGameObjects(child => { result |= child.Components.Any(IsPickupInteraction); });
        return result;
    }

    public static void LogAcquisitionFlags(
        RandomizerLogger logger,
        IReadOnlyDictionary<string, ImmutableArray<KeyItemAcquisitionFlag>> acquisitionFlagsByItemId,
        string itemId) {
        foreach (var flag in GetAcquisitionFlags(acquisitionFlagsByItemId, itemId)) {
            logger.LogLine($"Pickup side effect: sets {flag.Name}={flag.Value} ({flag.Guid}).");
        }
    }

    private IEnumerable<KeyItemAcquisitionFlag> GetLevelFsmAcquisitionFlags(string itemId)
        => _data.LevelFsmAcquisitionFlagsByItemId.TryGetValue(itemId, out var flags)
            ? flags
            : [];

    private bool HasUnsafeRelocatedPickupSideEffect(
        string itemId,
        ImmutableArray<KeyItemAcquisitionFlag> flags)
        => _data.UnsafeRelocatedFlagsByItemId.TryGetValue(itemId, out var unsafeFlag) &&
           flags.Any(flag =>
               flag.Name.Equals(unsafeFlag.Name, StringComparison.OrdinalIgnoreCase)
               || flag.Guid == unsafeFlag.Guid);

    private static IEnumerable<KeyItemAcquisitionFlag> GetPickupAcquisitionFlags(
        IReeRandomizerContext context,
        ItemPlacement placement) {
        var scene = context.Scenes().Read(placement.SceneFile).Scene;
        var gameObject = scene.FindGameObject(placement.Guid);
        if (gameObject == null)
            yield break;

        foreach (var component in GetPickupInteractionComponents(gameObject)) {
            if (TryGetAcquisitionFlag(component) is { } flag) {
                yield return flag;
            }
        }
    }

    private static IEnumerable<RszObjectNode> GetPickupInteractionComponents(RszGameObject gameObject) {
        var result = new List<RszObjectNode>();
        gameObject.VisitGameObjects(child => { result.AddRange(child.Components.Where(IsPickupInteraction)); });
        return result;
    }

    private static KeyItemAcquisitionFlag? TryGetAcquisitionFlag(RszObjectNode component) {
        if (component.Type.FindFieldIndex("SetFsmBoolFlag") == -1 ||
            component.Type.FindFieldIndex("SetFsmBoolFlagId") == -1 ||
            component.Type.FindFieldIndex("SetFsmBoolFlagValue") == -1) {
            return null;
        }

        var flagName = component.Get<string>("SetFsmBoolFlag");
        if (string.IsNullOrWhiteSpace(flagName) ||
            flagName.Equals("none", StringComparison.OrdinalIgnoreCase)) {
            return null;
        }

        return new(
            flagName,
            component.Get<Guid>("SetFsmBoolFlagId"),
            component.Get<bool>("SetFsmBoolFlagValue"));
    }

    private static RszGameObject MoveOldHouseShadowPuzzleProgressionTrigger(RszGameObject trigger) {
        var transform = trigger.FindComponent<GeneratedViaTransform>()
                        ?? throw new Exception($"{OldHouseShadowPuzzleProgressionTriggerName} has no transform.");
        transform.Position = _oldHouseShadowPuzzleProgressionTriggerPosition;
        transform.Rotation = Quaternion.Identity;
        transform.Scale = _oldHouseShadowPuzzleProgressionTriggerScale;
        return trigger.AddOrUpdateComponent(transform);
    }

    private static RszGameObject AddSetBoolAction(
        RszGameObject gameObject,
        string flagName,
        Guid flagGuid,
        bool value,
        uint uid) {
        var added = false;
        return gameObject.Visit(node => {
            if (added ||
                node is not RszObjectNode objectNode ||
                objectNode.Type.Name != "via.fsm.SceneFsmData" ||
                objectNode["v1_Actions"] is not RszArrayNode actions) {
                return node;
            }

            if (actions.Children
                .OfType<RszObjectNode>()
                .Any(action =>
                    action.Type.Name == "via.fsm.action.SetBool" &&
                    action.Get<Guid>("v5_Guid") == flagGuid)) {
                added = true;
                return node;
            }

            var sourceAction = actions.Children
                .OfType<RszObjectNode>()
                .FirstOrDefault(action => action.Type.Name == "via.fsm.action.SetBool");
            if (sourceAction == null)
                return node;

            var extraAction = sourceAction
                .SetField("v2_UID", uid)
                .SetField("v4_Variable", flagName)
                .SetField("v5_Guid", flagGuid)
                .SetField("v6_Status", value ? 1 : 0)
                .SetField("v7_ActionEnd", false);
            added = true;
            return objectNode.SetField("v1_Actions", actions.Add(extraAction));
        });
    }

    private static RszObjectNode SetFieldIfPresent(RszObjectNode component, string fieldName, object value)
        => component.Type.FindFieldIndex(fieldName) == -1
            ? component
            : component.SetField(fieldName, value);
}
