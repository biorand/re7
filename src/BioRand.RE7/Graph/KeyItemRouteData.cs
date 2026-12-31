using System.Collections.Immutable;
using System.Numerics;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Graph;

internal sealed class KeyItemRouteData {
    private const string ResourceName = "key_item_routes.json";
    private static readonly Lazy<KeyItemRouteData> _default = new(() => Load(EmbeddedData.GetFile(ResourceName)));

    public static KeyItemRouteData Default => _default.Value;

    public ImmutableArray<KeyItemRule> KeyItems { get; }
    public ImmutableHashSet<string> PreservedVanillaKeyItemIds { get; }
    public IReadOnlyDictionary<string, ImmutableArray<KeyItemAcquisitionFlag>> LevelFsmAcquisitionFlagsByItemId { get; }
    public IReadOnlyDictionary<string, KeyItemUnsafeFlagRule> UnsafeRelocatedFlagsByItemId { get; }
    public IReadOnlyDictionary<string, int> RouteMasksByKeyId { get; }
    public ImmutableArray<KeyItemRouteRoomDefinition> Rooms { get; }
    public ImmutableArray<KeyItemRouteEdgeDefinition> Edges { get; }
    public ImmutableArray<KeyItemTargetMatcher> UnsafeTargets { get; }
    public ImmutableArray<KeyItemTargetClassificationRule> TargetClassifications { get; }
    public ImmutableArray<KeyItemAccessRequirementRule> AccessRequirementRules { get; }
    public ImmutableArray<KeyItemTargetMatcher> HatchKeySafeTargets { get; }
    public int FloorDoorKeyMask { get; }
    public IReadOnlyDictionary<Guid, ReviewedKeyItemCarrier> ReviewedCarriers { get; }

    private KeyItemRouteData(
        ImmutableArray<KeyItemRule> keyItems,
        ImmutableHashSet<string> preservedVanillaKeyItemIds,
        IReadOnlyDictionary<string, ImmutableArray<KeyItemAcquisitionFlag>> levelFsmFlags,
        IReadOnlyDictionary<string, KeyItemUnsafeFlagRule> unsafeRelocatedFlags,
        IReadOnlyDictionary<string, int> routeMasksByKeyId,
        ImmutableArray<KeyItemRouteRoomDefinition> rooms,
        ImmutableArray<KeyItemRouteEdgeDefinition> edges,
        ImmutableArray<KeyItemTargetMatcher> unsafeTargets,
        ImmutableArray<KeyItemTargetClassificationRule> targetClassifications,
        ImmutableArray<KeyItemAccessRequirementRule> accessRequirementRules,
        ImmutableArray<KeyItemTargetMatcher> hatchKeySafeTargets,
        int floorDoorKeyMask,
        IReadOnlyDictionary<Guid, ReviewedKeyItemCarrier> reviewedCarriers) {
        KeyItems = keyItems;
        PreservedVanillaKeyItemIds = preservedVanillaKeyItemIds;
        LevelFsmAcquisitionFlagsByItemId = levelFsmFlags;
        UnsafeRelocatedFlagsByItemId = unsafeRelocatedFlags;
        RouteMasksByKeyId = routeMasksByKeyId;
        Rooms = rooms;
        Edges = edges;
        UnsafeTargets = unsafeTargets;
        TargetClassifications = targetClassifications;
        AccessRequirementRules = accessRequirementRules;
        HatchKeySafeTargets = hatchKeySafeTargets;
        FloorDoorKeyMask = floorDoorKeyMask;
        ReviewedCarriers = reviewedCarriers;
    }

    public static KeyItemRouteData Load(byte[] jsonBytes) {
        var raw = jsonBytes.DeserializeJson<RawKeyItemRouteData>();
        var phases = new Dictionary<string, int>(raw.Phases, StringComparer.OrdinalIgnoreCase);

        var keyItemsBuilder = ImmutableArray.CreateBuilder<KeyItemRule>(raw.KeyItems.Count);
        var preservedBuilder = ImmutableHashSet.CreateBuilder<string>(StringComparer.OrdinalIgnoreCase);
        var levelFsmFlags = new Dictionary<string, ImmutableArray<KeyItemAcquisitionFlag>>(StringComparer.OrdinalIgnoreCase);
        var unsafeRelocatedFlags = new Dictionary<string, KeyItemUnsafeFlagRule>(StringComparer.OrdinalIgnoreCase);
        var routeMasksByKeyId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in raw.KeyItems) {
            if (item.Bit is < 0 or > 30) {
                throw new InvalidDataException($"Key item '{item.Id}' has invalid bit index {item.Bit}.");
            }

            var mask = 1 << item.Bit;
            if (!routeMasksByKeyId.TryAdd(item.Id, mask)) {
                throw new InvalidDataException($"Duplicate key item rule '{item.Id}'.");
            }

            var phaseName = string.IsNullOrWhiteSpace(item.EarliestSafePhase) ? "Any" : item.EarliestSafePhase;
            if (!phases.TryGetValue(phaseName, out var earliestSafePhase)) {
                throw new InvalidDataException($"Unknown phase '{phaseName}' on key item '{item.Id}'.");
            }

            keyItemsBuilder.Add(new KeyItemRule(
                item.Id,
                item.Chapter,
                mask,
                item.Count ?? 1,
                item.Priority ?? 100,
                earliestSafePhase));

            if (item.PreservedVanilla) {
                preservedBuilder.Add(item.Id);
            }

            if (item.LevelFsmFlags is { Count: > 0 }) {
                levelFsmFlags[item.Id] = item.LevelFsmFlags
                    .Select(flag => new KeyItemAcquisitionFlag(
                        flag.Name,
                        flag.Guid,
                        flag.Value,
                        ParseFlagSource(flag.Source)))
                    .ToImmutableArray();
            }

            if (item.UnsafeRelocatedFlag != null) {
                unsafeRelocatedFlags[item.Id] = new KeyItemUnsafeFlagRule(
                    item.UnsafeRelocatedFlag.Name,
                    item.UnsafeRelocatedFlag.Guid);
            }
        }

        int ResolveKeyMask(IEnumerable<string>? keyIds) {
            var mask = 0;
            if (keyIds == null)
                return mask;

            foreach (var keyId in keyIds) {
                if (!routeMasksByKeyId.TryGetValue(keyId, out var keyMask)) {
                    throw new InvalidDataException($"Unknown key item '{keyId}' referenced in route mask.");
                }

                mask |= keyMask;
            }

            return mask;
        }

        var maskGroups = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (groupName, keyIds) in raw.MaskGroups) {
            maskGroups[groupName] = ResolveKeyMask(keyIds);
        }

        var rooms = raw.Rooms
            .Select(room => new KeyItemRouteRoomDefinition(
                room.Id,
                room.Label,
                room.Row,
                room.Column,
                room.DistributionArea))
            .ToImmutableArray();
        var roomIds = rooms.Select(r => r.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var edges = raw.Edges
            .Select(edge => {
                if (!roomIds.Contains(edge.Source) || !roomIds.Contains(edge.Target)) {
                    throw new InvalidDataException($"Edge '{edge.Source}' -> '{edge.Target}' references an unknown room.");
                }

                var keys = edge.Keys == null ? ImmutableArray<string>.Empty : [.. edge.Keys];
                foreach (var keyId in keys) {
                    if (!routeMasksByKeyId.ContainsKey(keyId)) {
                        throw new InvalidDataException($"Edge '{edge.Source}' -> '{edge.Target}' references unknown key '{keyId}'.");
                    }
                }

                return new KeyItemRouteEdgeDefinition(edge.Source, edge.Target, keys, edge.NoReturn);
            })
            .ToImmutableArray();

        var unsafeTargets = raw.UnsafeTargets
            .Select(CompileMatcher)
            .ToImmutableArray();

        var classifications = raw.TargetClassifications
            .Select(rule => {
                var mask = 0;
                if (!string.IsNullOrWhiteSpace(rule.AllowedMaskGroup)) {
                    if (!maskGroups.TryGetValue(rule.AllowedMaskGroup, out var groupMask)) {
                        throw new InvalidDataException($"Unknown mask group '{rule.AllowedMaskGroup}'.");
                    }

                    mask |= groupMask;
                }

                mask |= ResolveKeyMask(rule.AllowedKeys);
                mask &= ~ResolveKeyMask(rule.ExcludedKeys);

                if (!rule.Exclude && (string.IsNullOrWhiteSpace(rule.RoomId) || !roomIds.Contains(rule.RoomId))) {
                    throw new InvalidDataException($"Classification rule references unknown room '{rule.RoomId}'.");
                }

                return new KeyItemTargetClassificationRule(
                    rule.Chapter,
                    CompileMatcher(rule.Match),
                    rule.Exclude,
                    rule.RoomId,
                    mask,
                    rule.RegionName ?? "");
            })
            .ToImmutableArray();

        var accessRules = raw.AccessRequirementRules
            .Select(rule => new KeyItemAccessRequirementRule(
                CompileMatcher(rule.Match),
                ResolveKeyMask(rule.ExcludedKeys)))
            .ToImmutableArray();

        var hatchKeySafeTargets = raw.HatchKeySafeTargets
            .Select(CompileMatcher)
            .ToImmutableArray();

        var floorDoorKeyMask = routeMasksByKeyId.TryGetValue("FloorDoorKey", out var fdMask) ? fdMask : 0;

        var reviewedCarriers = new Dictionary<Guid, ReviewedKeyItemCarrier>(raw.ReviewedCarriers.Count);
        foreach (var carrier in raw.ReviewedCarriers) {
            var pos = carrier.Position is { Length: 3 }
                ? new Vector3(carrier.Position[0], carrier.Position[1], carrier.Position[2])
                : default;
            reviewedCarriers[carrier.Guid] = new ReviewedKeyItemCarrier(
                carrier.Scene,
                carrier.Extra,
                pos);
        }

        return new KeyItemRouteData(
            keyItemsBuilder.ToImmutable(),
            preservedBuilder.ToImmutable(),
            levelFsmFlags,
            unsafeRelocatedFlags,
            routeMasksByKeyId,
            rooms,
            edges,
            unsafeTargets,
            classifications,
            accessRules,
            hatchKeySafeTargets,
            floorDoorKeyMask,
            reviewedCarriers);
    }

    private static KeyItemAcquisitionFlagSource ParseFlagSource(string? source)
        => string.Equals(source, "NativeTriggerOnly", StringComparison.OrdinalIgnoreCase)
            ? KeyItemAcquisitionFlagSource.NativeTriggerOnly
            : KeyItemAcquisitionFlagSource.RelocatedPickup;

    private static KeyItemTargetMatcher CompileMatcher(RawTargetMatcher raw)
        => new(
            raw.SceneContainsAny is { Count: > 0 } ? [.. raw.SceneContainsAny] : [],
            raw.SceneExcludesAny is { Count: > 0 } ? [.. raw.SceneExcludesAny] : [],
            raw.Guids is { Count: > 0 } ? [.. raw.Guids] : [],
            raw.ItemId,
            raw.IsExtra,
            raw.Comment,
            raw.MaxPosY,
            raw.Unless != null ? CompileMatcher(raw.Unless) : null);

    private sealed class RawKeyItemRouteData {
        public Dictionary<string, int> Phases { get; set; } = [];
        public List<RawKeyItemRule> KeyItems { get; set; } = [];
        public Dictionary<string, List<string>> MaskGroups { get; set; } = [];
        public List<RawRoom> Rooms { get; set; } = [];
        public List<RawEdge> Edges { get; set; } = [];
        public List<RawTargetMatcher> UnsafeTargets { get; set; } = [];
        public List<RawClassificationRule> TargetClassifications { get; set; } = [];
        public List<RawAccessRequirementRule> AccessRequirementRules { get; set; } = [];
        public List<RawTargetMatcher> HatchKeySafeTargets { get; set; } = [];
        public List<RawReviewedCarrier> ReviewedCarriers { get; set; } = [];
    }

    private sealed class RawKeyItemRule {
        public string Id { get; set; } = "";
        public int Chapter { get; set; }
        public int Bit { get; set; }
        public int? Count { get; set; }
        public int? Priority { get; set; }
        public string? EarliestSafePhase { get; set; }
        public bool PreservedVanilla { get; set; }
        public List<RawLevelFsmFlag>? LevelFsmFlags { get; set; }
        public RawUnsafeFlag? UnsafeRelocatedFlag { get; set; }
    }

    private sealed class RawLevelFsmFlag {
        public string Name { get; set; } = "";
        public Guid Guid { get; set; }
        public bool Value { get; set; }
        public string? Source { get; set; }
    }

    private sealed class RawUnsafeFlag {
        public string Name { get; set; } = "";
        public Guid Guid { get; set; }
    }

    private sealed class RawRoom {
        public string Id { get; set; } = "";
        public string Label { get; set; } = "";
        public int Row { get; set; }
        public int Column { get; set; }
        public string? DistributionArea { get; set; }
    }

    private sealed class RawEdge {
        public string Source { get; set; } = "";
        public string Target { get; set; } = "";
        public List<string>? Keys { get; set; }
        public bool NoReturn { get; set; }
    }

    private sealed class RawTargetMatcher {
        public List<string>? SceneContainsAny { get; set; }
        public List<string>? SceneExcludesAny { get; set; }
        public List<Guid>? Guids { get; set; }
        public string? ItemId { get; set; }
        public bool? IsExtra { get; set; }
        public string? Comment { get; set; }
        public float? MaxPosY { get; set; }
        public RawTargetMatcher? Unless { get; set; }
    }

    private sealed class RawClassificationRule {
        public int Chapter { get; set; }
        public RawTargetMatcher Match { get; set; } = new();
        public bool Exclude { get; set; }
        public string? RoomId { get; set; }
        public string? AllowedMaskGroup { get; set; }
        public List<string>? AllowedKeys { get; set; }
        public List<string>? ExcludedKeys { get; set; }
        public string? RegionName { get; set; }
    }

    private sealed class RawAccessRequirementRule {
        public RawTargetMatcher Match { get; set; } = new();
        public List<string> ExcludedKeys { get; set; } = [];
    }

    private sealed class RawReviewedCarrier {
        public Guid Guid { get; set; }
        public string Scene { get; set; } = "";
        public bool Extra { get; set; }
        public float[]? Position { get; set; }
    }
}

internal sealed record KeyItemRule(
    string Id,
    int Chapter,
    int RouteMask,
    int Count = 1,
    int Priority = 100,
    int EarliestSafePhase = 0);

internal enum KeyItemAcquisitionFlagSource {
    RelocatedPickup,
    NativeTriggerOnly,
}

internal sealed record KeyItemAcquisitionFlag(
    string Name,
    Guid Guid,
    bool Value,
    KeyItemAcquisitionFlagSource Source = KeyItemAcquisitionFlagSource.RelocatedPickup);

internal sealed record KeyItemUnsafeFlagRule(string Name, Guid Guid);

internal sealed record KeyItemRouteRoomDefinition(
    string Id,
    string Label,
    int Row,
    int Column,
    string? DistributionArea);

internal sealed record KeyItemRouteEdgeDefinition(
    string SourceId,
    string TargetId,
    ImmutableArray<string> Keys,
    bool IsNoReturn);

internal sealed record ReviewedKeyItemCarrier(
    string Scene,
    bool Extra,
    Vector3 Position = default);

internal sealed record KeyItemTargetMatcher(
    ImmutableArray<string> SceneContainsAny,
    ImmutableArray<string> SceneExcludesAny,
    ImmutableHashSet<Guid> Guids,
    string? ItemId,
    bool? IsExtra,
    string? Comment,
    float? MaxPosY,
    KeyItemTargetMatcher? Unless) {
    public bool Matches(ItemPlacement placement) {
        if (!SceneContainsAny.IsDefaultOrEmpty &&
            !SceneContainsAny.Any(fragment => placement.SceneFile.Contains(fragment, StringComparison.OrdinalIgnoreCase))) {
            return false;
        }

        if (!SceneExcludesAny.IsDefaultOrEmpty &&
            SceneExcludesAny.Any(fragment => placement.SceneFile.Contains(fragment, StringComparison.OrdinalIgnoreCase))) {
            return false;
        }

        if (!Guids.IsEmpty && !Guids.Contains(placement.Guid)) {
            return false;
        }

        if (ItemId != null && !placement.Id.Equals(ItemId, StringComparison.OrdinalIgnoreCase)) {
            return false;
        }

        if (IsExtra.HasValue && placement.IsExtra != IsExtra.Value) {
            return false;
        }

        if (Comment != null && !string.Equals(placement.Comment, Comment, StringComparison.OrdinalIgnoreCase)) {
            return false;
        }

        if (MaxPosY.HasValue && !(placement.Position.Y < MaxPosY.Value)) {
            return false;
        }

        if (Unless != null && Unless.Matches(placement)) {
            return false;
        }

        return true;
    }
}

internal sealed record KeyItemTargetClassificationRule(
    int Chapter,
    KeyItemTargetMatcher Match,
    bool Exclude,
    string? RoomId,
    int GroupMask,
    string RegionName);

internal sealed record KeyItemAccessRequirementRule(
    KeyItemTargetMatcher Match,
    int ExcludedMask);

internal enum KeyItemReplacementKind {
    KeyItem,
    Filler,
}

internal sealed record KeyItemReplacementPlanSet(
    Dictionary<KeyItemReplacementKey, KeyItemReplacementPlan> Plans,
    ImmutableArray<KeyItemRule> ActiveRules,
    ImmutableArray<KeyItemRouteAssignment> Assignments);

internal sealed record KeyItemRouteAssignment(
    KeyItemRule Rule,
    ItemReplacementTarget Target,
    string RegionName,
    int RouteOrder);

internal readonly record struct KeyItemReplacementKey(string SceneFile, Guid Guid);

internal readonly record struct KeyItemReplacementLocationKey(string SceneFile, int X, int Y, int Z);

internal sealed record ItemReplacementTarget(
    ItemPlacement Placement,
    ItemDefinition? Definition,
    Guid TargetGuid,
    string Label) {
    public KeyItemReplacementKey Key => new(Placement.SceneFile, TargetGuid);

    public KeyItemReplacementLocationKey LocationKey => new(
        Placement.SceneFile,
        QuantizeLocation(Placement.Position.X),
        QuantizeLocation(Placement.Position.Y),
        QuantizeLocation(Placement.Position.Z));

    private static int QuantizeLocation(float value)
        => (int)MathF.Round(value * 2, MidpointRounding.AwayFromZero);
}

internal sealed record KeyItemReplacementPlan(
    KeyItemReplacementKind Kind,
    ItemPlacement Placement,
    Guid TargetGuid,
    Item Drop) {
    public static KeyItemReplacementPlan KeyItem(ItemPlacement placement, Guid targetGuid, KeyItemRule rule)
        => new(KeyItemReplacementKind.KeyItem, placement, targetGuid, new Item(rule.Id, rule.Count));

    public static KeyItemReplacementPlan Filler(ItemPlacement placement, Guid targetGuid, Item drop)
        => new(KeyItemReplacementKind.Filler, placement, targetGuid, drop);
}
