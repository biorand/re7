using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using BioRand.RE7.Scenes;
using BioRand.RE7.Services;
using Enums.app.Item;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Rsz;
using System.Collections.Immutable;
using System.Numerics;
using BioRand.RE7.Graph;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.KeyItemLocation)]
internal class KeyItemLocationModifier : Modifier {
    internal const string ConfigKey = "random-key-item-locations";

    internal const string OldHouseLevelFsmScenePath = KeyItemFsmPatcher.OldHouseLevelFsmScenePath;
    internal const string OldHouseShadowPuzzleProgressionTriggerName =
        KeyItemFsmPatcher.OldHouseShadowPuzzleProgressionTriggerName;

    private const string RandomizerKey = "modifier/key-item-locations";
    private const string TemplateInstanceKey = $"{RandomizerKey}/template-instances";
    private const string ExtraKeyItemCarrierTemplateId = "HandgunBullet";

    private static readonly ItemDefinitionRepository _itemDefinitions = ItemDefinitionRepository.Default;
    private static readonly AreaDefinitionRepository _areaDefinitions = AreaDefinitionRepository.Default;
    private static readonly HashSet<Guid> _birdCageGuids = [.. BirdCageModifier.Guids];

    private readonly IReeRandomizerContext _context;
    private readonly KeyItemRouteData _routeData;
    private readonly KeyItemRoutePlanner _planner;
    private readonly KeyItemFsmPatcher _fsmPatcher;

    public KeyItemLocationModifier(IReeRandomizerContext context)
        : this(context, KeyItemRouteData.Default) {
    }

    internal KeyItemLocationModifier(IReeRandomizerContext context, KeyItemRouteData routeData) {
        _context = context;
        _routeData = routeData;
        _planner = new KeyItemRoutePlanner(routeData);
        _fsmPatcher = new KeyItemFsmPatcher(routeData);
    }

    public override void LogState(RandomizerLogger logger) {
        var context = _context;
        foreach (var rule in _routeData.KeyItems) {
            var item = _itemDefinitions.FromId(rule.Id)!;
            var placements = context.GetService<ItemPlacementService>().FromId(rule.Id);
            foreach (var placement in placements.Where(x => x.Enabled && !x.IsExtra && x.Dlc == null)) {
                logger.LogLine(
                    $"{item.Name} in {FormatScenePath(placement.SceneFile)}, X={placement.Position.X}, Y={placement.Position.Y}, Z={placement.Position.Z}");
                logger.LogLine($"GUID: {placement.Guid}");
            }
        }
    }

    public override void Apply(RandomizerLogger logger) {
        var context = _context;
        if (!context.GetConfigOption<bool>(ConfigKey))
            return;

        var rng = context.GetRng(RandomizerKey);
        var itemPlacementService = context.GetService<ItemPlacementService>();
        var itemRandomizer = context.GetService<ItemRandomizer>();
        var randomItemSettings = context.GetService<StaticItemRandomizationService>().RandomItemSettings;
        var preserveItemModels = context.GetConfigOption<bool>(ItemModifier.PreserveItemModelsConfigKey);
        _fsmPatcher.AddOldHouseShadowPuzzleProgressionTrigger(context, logger);
        var availableTargets = GetEligibleTargetPlacements(context, itemPlacementService, _routeData)
            .OrderBy(target => target.Placement.SceneFile, StringComparer.OrdinalIgnoreCase)
            .ThenBy(target => target.LocationKey.X)
            .ThenBy(target => target.LocationKey.Y)
            .ThenBy(target => target.LocationKey.Z)
            .ThenBy(target => target.TargetGuid.ToString("D"), StringComparer.OrdinalIgnoreCase)
            .DistinctBy(target => target.LocationKey)
            .ToList();
        var replacementPlanSet = _planner.CreateReplacementPlans(logger, rng, availableTargets);
        if (replacementPlanSet == null)
            return;
        KeyItemSupplyLocations.RemoveOverlappingSupplies(context,
            replacementPlanSet.Assignments.Select(assignment => assignment.Target.TargetGuid));
        AddKeyItemHintsOutput(context, replacementPlanSet);
        var replacementPlans = replacementPlanSet.Plans;
        var acquisitionFlagsByItemId = _fsmPatcher.GetAcquisitionFlagsByItemId(
            context,
            itemPlacementService,
            replacementPlanSet.ActiveRules,
            logger);

        foreach (var placement in GetOriginalSupportedKeyItemPlacements(itemPlacementService,
                     replacementPlanSet.ActiveRules)) {
            var key = new KeyItemReplacementKey(placement.SceneFile, placement.Guid);
            if (replacementPlans.ContainsKey(key))
                continue;

            replacementPlans[key] = KeyItemReplacementPlan.Filler(
                placement,
                placement.Guid,
                itemRandomizer.GetNextGeneralDrop(rng, randomItemSettings));
        }

        var walkthrough = context.GetService<WalkthroughService>();
        foreach (var plan in replacementPlans.Values) {
            var dropDef = _itemDefinitions.FromId(plan.Drop.Id);
            if (plan.Kind == KeyItemReplacementKind.Filler && dropDef?.IsWeapon == true) {
                var detail = plan.Placement.IsExtra && !string.IsNullOrWhiteSpace(plan.Placement.Comment)
                    ? plan.Placement.Comment
                    : plan.Placement.Id;
                walkthrough.RecordWeaponPlacement(
                    plan.Placement.SceneFile,
                    plan.TargetGuid,
                    plan.Placement.Chapter,
                    dropDef.Id,
                    dropDef.Name ?? dropDef.Id,
                    "Item replacement",
                    detail ?? "",
                    plan.Placement.PosX,
                    plan.Placement.PosY,
                    plan.Placement.PosZ);
            } else {
                walkthrough.RemoveWeaponPlacement(plan.Placement.SceneFile, plan.TargetGuid);
            }
        }

        foreach (var sceneGroup in replacementPlans.Values.GroupBy(plan => plan.Placement.SceneFile,
                     StringComparer.OrdinalIgnoreCase)) {
            logger.Push(FormatScenePath(sceneGroup.Key));
            context.EditScene(sceneGroup.Key, scene => {
                var plans = sceneGroup.ToList();
                var targetGuids = plans
                    .Select(plan => plan.TargetGuid)
                    .ToHashSet();
                var originalGameObjects = scene.FindGameObjectsByGuidWithFsmContext(targetGuids);
                var replacementGameObjects = new Dictionary<Guid, RszGameObject>();
                var extraParentGameObject = scene.FindGameObject(gameObject =>
                    gameObject.Name.EndsWith("_dynamic", StringComparison.Ordinal));
                var extraParentChanged = false;

                foreach (var plan in plans) {
                    if (!originalGameObjects.TryGetValue(plan.TargetGuid, out var originalMatch)) {
                        if (plan.Placement.IsExtra &&
                            ExtraPlacementModifier.IsPlainExtraItemPlacement(plan.Placement) &&
                            extraParentGameObject != null) {
                            var extraKeyItem = CreateExtraKeyItemGameObject(
                                context,
                                logger,
                                rng,
                                randomItemSettings,
                                plan,
                                acquisitionFlagsByItemId);
                            extraParentGameObject = extraParentGameObject.AddOrUpdateChild(extraKeyItem);
                            extraParentChanged = true;
                            continue;
                        }

                        if (plan.Kind == KeyItemReplacementKind.KeyItem) {
                            throw new InvalidOperationException(
                                $"Cannot place progression item {plan.Drop.Id}: pickup {plan.TargetGuid} " +
                                $"and its extra-item parent are missing from {plan.Placement.SceneFile}.");
                        }
                        logger.LogLine(
                            $"Skipped replacing {plan.Placement.Id} in {FormatScenePath(plan.Placement.SceneFile)}: GameObject {plan.TargetGuid} was not found.");
                        continue;
                    }

                    var replacement = CreateReplacementGameObject(
                        context,
                        logger,
                        rng,
                        randomItemSettings,
                        plan,
                        originalMatch.GameObject,
                        preserveItemModels,
                        GetPreserveObjectShapeReason(plan.Placement, originalMatch, _routeData),
                        acquisitionFlagsByItemId);

                    replacementGameObjects[plan.TargetGuid] = replacement;
                }

                if (extraParentChanged) {
                    scene = scene.UpdateGameObject(extraParentGameObject!);
                }

                return ReplaceGameObjects(scene, replacementGameObjects);
            });
            logger.Pop();
        }
    }

    internal static bool IsPlainRandomItemTarget(ItemDefinition definition)
        => definition.CategoryType is ItemCategoryType.Shell
            or ItemCategoryType.Drug
            or ItemCategoryType.Material
            or ItemCategoryType.OtherItem;

    internal static bool CanPlaceKeyItemInPlacementForTesting(ItemPlacement placement, string keyItemId) {
        var data = KeyItemRouteData.Default;
        if (data.PreservedVanillaKeyItemIds.Contains(keyItemId))
            return false;

        if (!placement.IsExtra
            && !string.IsNullOrWhiteSpace(placement.Id)
            && data.PreservedVanillaKeyItemIds.Contains(placement.Id)) {
            return false;
        }

        var rule = data.KeyItems.Single(supported =>
            supported.Id.Equals(keyItemId, StringComparison.OrdinalIgnoreCase));
        var definition = string.IsNullOrWhiteSpace(placement.Id)
            ? null
            : _itemDefinitions.FromId(placement.Id);
        var target = new ItemReplacementTarget(
            placement,
            definition,
            placement.IsExtra ? ExtraPlacementModifier.GetGeneratedItemGuid(placement) : placement.Guid,
            definition?.Name ?? placement.Id ?? "Extra item");
        var routeTarget = new KeyItemRouteGraph(data.KeyItems, data).GetRouteTarget(target);
        return routeTarget != null && (routeTarget.GroupMask & rule.RouteMask) == rule.RouteMask;
    }

    internal static ImmutableArray<(Guid TargetGuid, string Description)> GetRouteTargetsForTesting(
        IReeRandomizerContext context) {
        var data = KeyItemRouteData.Default;
        return GetEligibleTargetPlacements(context, context.GetService<ItemPlacementService>(), data)
            .Where(target => data.KeyItems.Any(rule =>
                CanPlaceKeyItemInPlacementForTesting(target.Placement, rule.Id)))
            .Select(target => (
                target.TargetGuid,
                $"{FormatScenePath(target.Placement.SceneFile)} / {target.Label} / {target.Placement.Position}"))
            .DistinctBy(target => target.TargetGuid)
            .OrderBy(target => target.TargetGuid)
            .ToImmutableArray();
    }

    internal static string GenerateRouteGraphMermaid(bool includeItems = false)
        => new KeyItemRouteGraph(KeyItemRouteData.Default.KeyItems).ToMermaid(includeItems);

    internal static KeyItemRouteGraphDiagram GenerateRouteGraphDiagram()
        => new KeyItemRouteGraph(KeyItemRouteData.Default.KeyItems).ToDiagram();

    private static IEnumerable<ItemReplacementTarget> GetEligibleTargetPlacements(
        IReeRandomizerContext context,
        ItemPlacementService itemPlacementService,
        KeyItemRouteData routeData) {
        var replaceMadhouseTapes = context.GetConfigOption<bool>(ItemModifier.ReplaceMadhouseTapesConfigKey)
                                   || MadhouseSaveModifier.IsEnabled(context);
        var eligibleScenePaths = AreaDefinitionRepository.Default.All
            .Where(area => area.Dlc == null)
            .Select(area => area.Path)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var supportedIds = routeData.KeyItems
            .Select(rule => rule.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var metadataEligibleTargets = new List<ItemReplacementTarget>();
        foreach (var placement in itemPlacementService.MainGamePlacements) {
            var isSupportedKeyPlacement = supportedIds.Contains(placement.Id);
            if (!eligibleScenePaths.Contains(placement.SceneFile)
                || !placement.Enabled
                || placement.Difficulty != null
                || placement.Tags.Contains(ItemPlacement.ExcludeTag)
                || _birdCageGuids.Contains(placement.Guid)
                || !KeyItemCarrierSafety.IsReviewed(placement)) {
                continue;
            }

            if (isSupportedKeyPlacement && routeData.PreservedVanillaKeyItemIds.Contains(placement.Id))
                continue;

            if (placement.IsExtra) {
                if (!ExtraPlacementModifier.IsPlainExtraItemPlacement(placement))
                    continue;

                var extraDefinition = string.IsNullOrWhiteSpace(placement.Id)
                    ? null
                    : _itemDefinitions.FromId(placement.Id);
                metadataEligibleTargets.Add(new ItemReplacementTarget(
                    placement,
                    extraDefinition,
                    ExtraPlacementModifier.GetGeneratedItemGuid(placement),
                    extraDefinition?.Name ?? "Extra item"));
                continue;
            }

            if (string.IsNullOrWhiteSpace(placement.Id))
                continue;

            var definition = _itemDefinitions.FromId(placement.Id);
            if (definition == null
                || (!isSupportedKeyPlacement && !context.GetService<ItemRandomizer>().IsItemAllowed(definition))) {
                continue;
            }

            if (!replaceMadhouseTapes && definition.Id == "SaveTape")
                continue;

            if (!isSupportedKeyPlacement && !IsPlainRandomItemTarget(definition))
                continue;

            metadataEligibleTargets.Add(new ItemReplacementTarget(placement, definition, placement.Guid,
                definition.Name ?? definition.Id));
        }

        foreach (var target in ExcludeDrawerKeyItemTargets(context, metadataEligibleTargets)) {
            yield return target;
        }
    }

    private static bool IsOriginalSupportedKeyItemPlacement(ItemPlacement placement, KeyItemRouteData routeData)
        => !placement.IsExtra
           && !string.IsNullOrWhiteSpace(placement.Id)
           && routeData.KeyItems.Any(rule => rule.Id.Equals(placement.Id, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<ItemReplacementTarget> ExcludeDrawerKeyItemTargets(
        IReeRandomizerContext context,
        IEnumerable<ItemReplacementTarget> targets) {
        foreach (var sceneGroup in targets.GroupBy(target => target.Placement.SceneFile,
                     StringComparer.OrdinalIgnoreCase)) {
            var sceneTargets = sceneGroup.ToList();
            var scene = context.Scenes().Read(sceneGroup.Key).Scene;
            var targetMatches = scene.FindGameObjectsByGuidWithFsmContext(
                sceneTargets.Select(target => target.TargetGuid).ToHashSet());
            var hasExtraParent = scene.FindGameObject(gameObject =>
                gameObject.Name.EndsWith("_dynamic", StringComparison.Ordinal)) != null;

            foreach (var target in sceneTargets) {
                if (!targetMatches.TryGetValue(target.TargetGuid, out var match)) {
                    if (hasExtraParent && target.Placement.IsExtra &&
                        ExtraPlacementModifier.IsPlainExtraItemPlacement(target.Placement)) {
                        yield return target;
                    }

                    continue;
                }

                if (match.HasDrawerContext || match.HasConditionalPickupContext)
                    continue;

                yield return target;
            }
        }
    }

    private static IEnumerable<ItemPlacement> GetOriginalSupportedKeyItemPlacements(
        ItemPlacementService itemPlacementService,
        IEnumerable<KeyItemRule> activeRules) {
        var supportedIds = activeRules
            .Select(rule => rule.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return itemPlacementService.MainGamePlacements
            .Where(placement =>
                supportedIds.Contains(placement.Id) &&
                placement.Enabled &&
                !placement.Tags.Contains(ItemPlacement.ExcludeTag) &&
                !placement.IsExtra &&
                !ScriptedSceneSafety.IsFlashbackPath(placement.SceneFile))
            .DistinctBy(placement => new KeyItemReplacementKey(placement.SceneFile, placement.Guid));
    }

    private static void AddKeyItemHintsOutput(IReeRandomizerContext context, KeyItemReplacementPlanSet replacementPlanSet) {
        if (replacementPlanSet.Assignments.IsDefaultOrEmpty)
            return;

        var hints = replacementPlanSet.Assignments.Select(assignment => {
            var placement = assignment.Target.Placement;
            var pickupName = placement.IsExtra && !string.IsNullOrWhiteSpace(placement.Comment)
                ? placement.Comment
                : assignment.Target.Label;
            return new KeyItemHint(
                assignment.RouteOrder,
                _itemDefinitions.GetName(assignment.Rule.Id),
                assignment.Rule.Id,
                assignment.Rule.Count,
                pickupName,
                assignment.RegionName,
                placement.SceneFile,
                assignment.Target.TargetGuid,
                placement.Position.X,
                placement.Position.Y,
                placement.Position.Z);
        });
        context.GetService<WalkthroughService>().RecordKeyItemHints(hints);
    }

    private static RszGameObject CreateReplacementGameObject(
        IReeRandomizerContext context,
        RandomizerLogger logger,
        Rng rng,
        RandomItemSettings randomItemSettings,
        KeyItemReplacementPlan plan,
        RszGameObject originalGameObject,
        bool preserveItemModels,
        string? preserveObjectShapeReason,
        IReadOnlyDictionary<string, ImmutableArray<KeyItemAcquisitionFlag>> acquisitionFlagsByItemId) {
        var originalItem = originalGameObject.FindComponent<app.Item>()
                           ?? throw new Exception(
                               $"Item placement {plan.TargetGuid} in {plan.Placement.SceneFile} does not have an app.Item component.");
        var originalTransform = originalGameObject.FindComponent<GeneratedViaTransform>();
        var drop = plan.Drop;
        var templateItemId = context.GetService<ItemRandomizer>().GetItemTemplateIdForDrop(drop.Id, rng, randomItemSettings);
        var template = TryGetItemTemplate(context, logger, templateItemId, originalGameObject);

        if (preserveObjectShapeReason != null) {
            logger.LogLine($"Preserving original pickup object shape because {preserveObjectShapeReason}.");
            LogReplacement(logger, plan, originalItem, drop);
            ApplyDropToItem(originalItem, rng, drop);
            var preservedGameObject = originalGameObject.AddOrUpdateComponent(originalItem);
            var preservedReplacement = preserveItemModels
                ? preservedGameObject
                : preservedGameObject.ApplyVisualResourcesFromTemplate(template);
            preservedReplacement = KeyItemFsmPatcher.ApplyAcquisitionFlags(preservedReplacement,
                KeyItemFsmPatcher.GetAcquisitionFlags(acquisitionFlagsByItemId, drop.Id));
            KeyItemFsmPatcher.LogAcquisitionFlags(logger, acquisitionFlagsByItemId, drop.Id);
            return preservedReplacement;
        }

        var carrierTemplate = template;
        var visualTemplate = template;
        if (!KeyItemFsmPatcher.HasPickupInteraction(template)) {
            logger.LogLine(
                $"Template {templateItemId} has no pickup interaction; using {ExtraKeyItemCarrierTemplateId} as the pickup carrier.");
            carrierTemplate = context.GetService<TemplateService>().GetItemTemplate(ExtraKeyItemCarrierTemplateId);
        }

        var replacement = carrierTemplate.CloneWithNewGuids(
            context.GetRng(TemplateInstanceKey, plan.Placement.SceneFile, plan.TargetGuid, templateItemId,
                carrierTemplate.Guid),
            originalGameObject.Guid);
        var item = replacement.FindComponent<app.Item>() ?? originalItem;

        ApplyDropToItem(item, rng, drop);
        item.Enabled = true;
        replacement = replacement.AddOrUpdateComponent(item);

        if (originalTransform != null) {
            replacement = replacement.AddOrUpdateComponent(originalTransform);
        }

        if (preserveItemModels) {
            var mesh = originalGameObject.FindComponent("via.render.Mesh");
            if (mesh != null) {
                replacement = replacement.AddOrUpdateComponent(mesh);
            }
        } else if (!ReferenceEquals(carrierTemplate, visualTemplate)) {
            replacement = replacement.ApplyVisualResourcesFromTemplate(visualTemplate);
        }

        replacement = KeyItemFsmPatcher.ApplyAcquisitionFlags(
            replacement
                .PreparePickupInteractionsForPlacement()
                .PrepareWeaponPickupInteractionGameObjects(),
            KeyItemFsmPatcher.GetAcquisitionFlags(acquisitionFlagsByItemId, drop.Id));

        replacement = replacement.WithSettings(
            replacement.Settings
                .Set("Update", originalGameObject.Settings.Get<bool>("Update"))
                .Set("Draw", originalGameObject.Settings.Get<bool>("Draw")));

        LogReplacement(logger, plan, originalItem, drop);
        KeyItemFsmPatcher.LogAcquisitionFlags(logger, acquisitionFlagsByItemId, drop.Id);
        return replacement.WithGuid(originalGameObject.Guid);
    }

    private static RszGameObject CreateExtraKeyItemGameObject(
        IReeRandomizerContext context,
        RandomizerLogger logger,
        Rng rng,
        RandomItemSettings randomItemSettings,
        KeyItemReplacementPlan plan,
        IReadOnlyDictionary<string, ImmutableArray<KeyItemAcquisitionFlag>> acquisitionFlagsByItemId) {
        var drop = plan.Drop;
        var templateItemId = context.GetService<ItemRandomizer>().GetItemTemplateIdForDrop(drop.Id, rng, randomItemSettings);
        var template = context.GetService<TemplateService>().GetItemTemplate(ExtraKeyItemCarrierTemplateId);
        var visualTemplate = context.GetService<TemplateService>().GetItemTemplate(templateItemId);
        var replacement = template.CloneWithNewGuids(
            context.GetRng(TemplateInstanceKey, plan.Placement.SceneFile, plan.TargetGuid,
                ExtraKeyItemCarrierTemplateId, templateItemId),
            plan.TargetGuid);
        var item = replacement.FindComponent<app.Item>()
                   ?? throw new Exception(
                       $"Item template {ExtraKeyItemCarrierTemplateId} does not have an app.Item component.");

        ApplyDropToItem(item, rng, drop);
        if (plan.Placement.SaveGuid != Guid.Empty) {
            item.SaveGUID = plan.Placement.SaveGuid;
        }

        item.RoomId = 0;
        replacement = replacement.AddOrUpdateComponent(item);

        if (replacement.FindComponent<GeneratedViaTransform>() is { } transform) {
            transform.Position = plan.Placement.Position;
            transform.Rotation = plan.Placement.Rotation;
            transform.Scale = Vector3.One;
            replacement = replacement.AddOrUpdateComponent(transform);
        }

        replacement = KeyItemFsmPatcher.ApplyAcquisitionFlags(
            replacement
                .ApplyVisualResourcesFromTemplate(visualTemplate)
                .PreparePickupInteractionsForPlacement()
                .PrepareWeaponPickupInteractionGameObjects(),
            KeyItemFsmPatcher.GetAcquisitionFlags(acquisitionFlagsByItemId, drop.Id));
        replacement = replacement.WithSettings(
            replacement.Settings
                .Set("Update", true)
                .Set("Draw", true));

        logger.LogLine($"[KEY ITEM] Placing [{drop.CountEasy}, {drop.CountNormal}, {drop.CountMadhouse}]x " +
                       $"{_itemDefinitions.GetName(drop.Id)} at {plan.Placement.Position}.");
        logger.LogLine($"GUID: {plan.TargetGuid}");
        KeyItemFsmPatcher.LogAcquisitionFlags(logger, acquisitionFlagsByItemId, drop.Id);
        return replacement.WithGuid(plan.TargetGuid);
    }

    private static string? GetPreserveObjectShapeReason(
        ItemPlacement placement,
        BioRand.RE7.Extensions.RszExtensions.GameObjectMatch originalMatch,
        KeyItemRouteData routeData) {
        if (originalMatch.HasFsmInHierarchy)
            return "this placement is FSM-controlled";

        if (placement.IsExtra && ExtraPlacementModifier.IsPlainExtraItemPlacement(placement))
            return "this key item is using a generated extra pickup carrier";

        if (IsOriginalSupportedKeyItemPlacement(placement, routeData))
            return "this placement is an original key item carrier";

        if (!string.IsNullOrWhiteSpace(placement.Id)
            && !routeData.KeyItems.Any(rule => rule.Id.Equals(placement.Id, StringComparison.OrdinalIgnoreCase))
            && _itemDefinitions.FromId(placement.Id) is { } definition
            && IsPlainRandomItemTarget(definition)) {
            return "this key item is using an existing random-item pickup carrier";
        }

        return null;
    }

    private static void ApplyDropToItem(app.Item item, Rng rng, Item drop) {
        item.SaveGUID = rng.NextGuid();
        item.ItemDataID = drop.Id;
        item.ItemStackNum = drop.CountNormal;
        item._IsOverwriteDifficultItemNumSetting = true;
        item._DifficultItemNumSetting.EasyNum = drop.CountEasy;
        item._DifficultItemNumSetting.HardNum = drop.CountMadhouse;
        item.Enabled = true;
    }

    private static RszGameObject TryGetItemTemplate(
        IReeRandomizerContext context,
        RandomizerLogger logger,
        string templateItemId,
        RszGameObject originalGameObject) {
        try {
            return context.GetService<TemplateService>().GetItemTemplate(templateItemId);
        }
        catch (Exception ex) {
            logger.LogLine(
                $"Template {templateItemId} was not found; preserving original pickup object shape. {ex.Message}");
            return originalGameObject;
        }
    }

    private static void LogReplacement(
        RandomizerLogger logger,
        KeyItemReplacementPlan plan,
        app.Item originalItem,
        Item drop) {
        var replaceeName = _itemDefinitions.GetName(originalItem.ItemDataID);
        var replacerName = _itemDefinitions.GetName(drop.Id);
        var prefix = plan.Kind == KeyItemReplacementKind.KeyItem ? "[KEY ITEM]" : "[KEY ITEM FILLER]";
        logger.LogLine($"{prefix} Replacing {replaceeName} at {plan.Placement.Position} with " +
                       $"[{drop.CountEasy}, {drop.CountNormal}, {drop.CountMadhouse}]x {replacerName}.");
        logger.LogLine($"GUID: {plan.TargetGuid}");
    }

    private static string FormatScenePath(string path)
        => _areaDefinitions.FormatScenePath(path);

    private static T ReplaceGameObjects<T>(T node, IReadOnlyDictionary<Guid, RszGameObject> replacements)
        where T : IRszSceneNode {
        if (node.Children.IsDefaultOrEmpty)
            return node;

        var children = node.Children.ToBuilder();
        for (var i = 0; i < children.Count; i++) {
            if (children[i] is RszGameObject oldGameObject &&
                replacements.TryGetValue(oldGameObject.Guid, out var replacement)) {
                children[i] = replacement.WithGuid(oldGameObject.Guid);
            } else {
                children[i] = ReplaceGameObjects(children[i], replacements);
            }
        }

        return (T)node.WithChildren(children.ToImmutable());
    }
}
