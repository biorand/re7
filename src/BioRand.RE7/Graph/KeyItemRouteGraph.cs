using IntelOrca.Biohazard.BioRand.Routing;
using System.Collections.Immutable;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Graph;

internal sealed class KeyItemRouteGraph {
    internal const int MaxRouteSeedAttempts = 64;
    private const int MaxRouteDeadEndsPerAttempt = 1024;
    private const int RouteDepthPadding = 8;

    private static readonly ItemDefinitionRepository _itemDefinitions = ItemDefinitionRepository.Default;
    private static readonly AreaDefinitionRepository _areaDefinitions = AreaDefinitionRepository.Default;

    private readonly KeyItemRouteData _data;
    private readonly GraphBuilder _builder = new();
    private readonly ImmutableArray<KeyItemRule> _activeRules;
    private readonly Dictionary<string, Key> _routeKeys;
    private readonly Dictionary<string, KeyItemRule> _activeRulesById;
    private readonly Dictionary<string, Node> _roomsById = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Node, string> _distributionAreaByRoomNode = [];
    private readonly Dictionary<Node, ItemReplacementTarget> _targetsByNode = [];
    private readonly Dictionary<Node, string> _regionByNode = [];
    private readonly Dictionary<Node, string> _distributionAreaByNode = [];
    private readonly Dictionary<Node, int> _routeOrderByTargetNode = [];
    private readonly Dictionary<Node, int> _routeOrderByNode = [];
    private readonly Dictionary<Node, string> _diagramNodeIds = [];
    private readonly List<KeyItemRouteGraphNode> _diagramNodes = [];
    private readonly List<KeyItemRouteGraphEdge> _diagramEdges = [];

    public KeyItemRouteGraph(ImmutableArray<KeyItemRule> activeRules, KeyItemRouteData? data = null) {
        _data = data ?? KeyItemRouteData.Default;
        _activeRules = activeRules;
        _routeKeys = activeRules.ToDictionary(
            rule => rule.Id,
            rule => _builder.Key(_itemDefinitions.GetName(rule.Id), rule.RouteMask),
            StringComparer.OrdinalIgnoreCase);
        _activeRulesById = activeRules.ToDictionary(rule => rule.Id, StringComparer.OrdinalIgnoreCase);

        foreach (var room in _data.Rooms) {
            var node = Room(room.Id, room.Label, room.Row, room.Column);
            _roomsById[room.Id] = node;
            if (!string.IsNullOrWhiteSpace(room.DistributionArea)) {
                _distributionAreaByRoomNode[node] = room.DistributionArea;
            }
        }

        foreach (var edge in _data.Edges) {
            var source = _roomsById[edge.SourceId];
            var target = _roomsById[edge.TargetId];
            var keys = RouteKeys(edge.Keys);
            if (edge.IsNoReturn) {
                NoReturn(source, target, keys);
            } else {
                Door(source, target, keys);
            }
        }
    }

    public void TryAddTarget(ItemReplacementTarget target) {
        var routeTarget = GetRouteTarget(target);
        if (routeTarget == null)
            return;

        AddTargetNode(target, routeTarget, routeTarget.GroupMask);
    }

    public bool TryAddFixedTarget(ItemReplacementTarget target, KeyItemRule rule) {
        var routeTarget = GetRouteTarget(target);
        if (routeTarget == null || (routeTarget.GroupMask & rule.RouteMask) != rule.RouteMask)
            return false;

        AddTargetNode(target, routeTarget, rule.RouteMask);
        return true;
    }

    public RouteTarget? GetRouteTarget(ItemReplacementTarget target) {
        var routeTarget = ClassifyTarget(target);
        if (routeTarget == null)
            return null;

        var groupMask = routeTarget.GroupMask & ~GetTargetAccessRequirementMask(target);
        var routeOrder = _routeOrderByNode[routeTarget.Room];
        foreach (var rule in _activeRules) {
            if (routeOrder < rule.EarliestSafePhase) {
                groupMask &= ~rule.RouteMask;
            }
        }

        if (!string.IsNullOrWhiteSpace(target.Placement.Id) &&
            _activeRulesById.TryGetValue(target.Placement.Id, out var sourceKeyRule)) {
            groupMask &= ~sourceKeyRule.RouteMask;
        }

        return groupMask == 0
            ? null
            : routeTarget with { GroupMask = groupMask };
    }

    public bool HasCandidate(KeyItemRule rule)
        => _targetsByNode.Keys.Any(node => (node.Group & rule.RouteMask) == rule.RouteMask);

    public bool TryGenerateAssignments(
        int seed,
        out ImmutableArray<KeyItemRouteAssignment> assignments,
        out string? failureLog) {
        failureLog = null;
        assignments = [];
        for (var attempt = 0; attempt < MaxRouteSeedAttempts; attempt++) {
            if (!TryCreateMatchingAssignments(unchecked(seed + attempt), out var candidateAssignments,
                    out failureLog)) {
                continue;
            }

            if (TryValidateAssignments(candidateAssignments, unchecked(seed + attempt), out failureLog)) {
                assignments = candidateAssignments;
                return true;
            }
        }

        return false;
    }

    public bool HasAssignmentsForAllRules(Route route)
        => _activeRules.All(rule => {
            var routeKey = RouteKey(rule.Id);
            return route.GetItemsContainingKey(routeKey)
                .Where(_targetsByNode.ContainsKey)
                .Take(2)
                .Count() == 1;
        });

    public bool TryGenerateRoute(int seed, out Route route, out string? failureLog) {
        var deadEnds = 0;
        try {
            route = _builder.ToGraph().GenerateRoute(seed, new RouteFinderOptions {
                DebugDepthLimit = _activeRules.Length + RouteDepthPadding,
                DebugDeadendCallback = _ => {
                    deadEnds++;
                    if (deadEnds > MaxRouteDeadEndsPerAttempt) {
                        throw new RouteFinderException(
                            $"Route dead-end budget exceeded ({MaxRouteDeadEndsPerAttempt}).", _);
                    }
                },
            });
            failureLog = null;
            return true;
        }
        catch (RouteFinderException ex) {
            route = null!;
            failureLog = $"{ex.Message} Seed={seed}, dead ends={deadEnds}.";
            return false;
        }
    }

    public string ToMermaid(bool includeItems)
        => _builder.ToGraph().ToMermaid(useLabels: true, includeItems);

    public KeyItemRouteGraphDiagram ToDiagram()
        => new([.. _diagramNodes], [.. _diagramEdges]);

    private void AddTargetNode(ItemReplacementTarget target, RouteTarget routeTarget, int groupMask) {
        var node = _builder.Item(
            $"{target.Label} @ {_areaDefinitions.FormatScenePath(target.Placement.SceneFile)}",
            groupMask,
            routeTarget.Room);
        _targetsByNode[node] = target;
        _regionByNode[node] = routeTarget.RegionName;
        _distributionAreaByNode[node] = _distributionAreaByRoomNode.TryGetValue(routeTarget.Room, out var area)
            ? area
            : target.Placement.SceneFile;
        _routeOrderByTargetNode[node] = _routeOrderByNode[routeTarget.Room];
    }

    private bool TryCreateMatchingAssignments(
        int seed,
        out ImmutableArray<KeyItemRouteAssignment> assignments,
        out string? failureLog) {
        assignments = [];
        failureLog = null;
        var rng = new Rng(seed);
        var candidatesByRule = new Dictionary<KeyItemRule, List<Node>>();
        foreach (var rule in _activeRules) {
            var candidates = _targetsByNode.Keys
                .Where(node => (node.Group & rule.RouteMask) == rule.RouteMask)
                .OrderBy(node => _targetsByNode[node].Placement.SceneFile, StringComparer.OrdinalIgnoreCase)
                .ThenBy(node => _targetsByNode[node].TargetGuid.ToString("D"), StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (candidates.Count == 0) {
                failureLog =
                    $"No route-safe candidate placement was found for {_itemDefinitions.GetName(rule.Id)}.";
                return false;
            }

            Shuffle(candidates, rng);
            candidatesByRule[rule] = candidates;
        }

        var targetAssignments = new Dictionary<Node, KeyItemRule>();
        var ruleAssignments = new Dictionary<KeyItemRule, Node>();
        foreach (var rule in _activeRules
                     .OrderBy(rule => candidatesByRule[rule].Count)
                     .ThenByDescending(rule => rule.Priority)
                     .ThenBy(rule => rule.Id, StringComparer.OrdinalIgnoreCase)) {
            if (!TryAssign(rule, [])) {
                failureLog = $"No complete route-safe key item matching was found. " +
                             $"Could not reserve a unique target for {_itemDefinitions.GetName(rule.Id)} " +
                             $"from {candidatesByRule[rule].Count} candidate placements. " +
                             $"Candidates: {DescribeCandidates(rule)}. " +
                             "Candidate counts: " +
                             string.Join(", ", _activeRules
                                 .OrderBy(candidateRule => candidateRule.Id, StringComparer.OrdinalIgnoreCase)
                                 .Select(candidateRule =>
                                     $"{_itemDefinitions.GetName(candidateRule.Id)}={candidatesByRule[candidateRule].Count}"));
                return false;
            }
        }

        assignments = _activeRules
            .Select(rule => {
                var node = ruleAssignments[rule];
                return new KeyItemRouteAssignment(
                    rule,
                    _targetsByNode[node],
                    _regionByNode[node],
                    _routeOrderByTargetNode[node]);
            })
            .ToImmutableArray();

        var duplicateLocation = assignments
            .GroupBy(assignment => assignment.Target.LocationKey)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateLocation != null) {
            failureLog = "No complete route-safe key item matching was found. " +
                         $"Multiple key items were assigned to the same physical location in {duplicateLocation.Key.SceneFile}.";
            return false;
        }

        return true;

        bool TryAssign(KeyItemRule rule, HashSet<Node> visitedTargets) {
            var candidates = rule.Chapter == 3
                ? candidatesByRule[rule]
                    .OrderBy(candidate => targetAssignments.Count(assigned =>
                        assigned.Value != rule && string.Equals(
                            _distributionAreaByNode[assigned.Key], _distributionAreaByNode[candidate],
                            StringComparison.OrdinalIgnoreCase)))
                    .ThenBy(candidate => targetAssignments.ContainsKey(candidate))
                    .ToArray()
                : candidatesByRule[rule].ToArray();
            foreach (var candidate in candidates) {
                if (!visitedTargets.Add(candidate))
                    continue;

                if (targetAssignments.TryGetValue(candidate, out var currentRule) &&
                    !TryAssign(currentRule, visitedTargets)) {
                    continue;
                }

                targetAssignments[candidate] = rule;
                ruleAssignments[rule] = candidate;
                return true;
            }

            return false;
        }

        string DescribeCandidates(KeyItemRule rule)
            => string.Join("; ", candidatesByRule[rule]
                .OrderBy(node => _targetsByNode[node].Placement.SceneFile, StringComparer.OrdinalIgnoreCase)
                .ThenBy(node => _targetsByNode[node].TargetGuid.ToString("D"), StringComparer.OrdinalIgnoreCase)
                .Select(node =>
                    $"{_regionByNode[node]} / {_areaDefinitions.FormatScenePath(_targetsByNode[node].Placement.SceneFile)} / {_targetsByNode[node].TargetGuid}"));
    }

    private bool TryValidateAssignments(
        ImmutableArray<KeyItemRouteAssignment> assignments,
        int seed,
        out string? failureLog) {
        var validationGraph = new KeyItemRouteGraph(_activeRules, _data);
        foreach (var assignment in assignments) {
            if (!validationGraph.TryAddFixedTarget(assignment.Target, assignment.Rule)) {
                failureLog =
                    $"Route-safe matching assigned {_itemDefinitions.GetName(assignment.Rule.Id)} to an invalid target.";
                return false;
            }
        }

        failureLog = null;
        for (var attempt = 0; attempt < MaxRouteSeedAttempts; attempt++) {
            if (!validationGraph.TryGenerateRoute(unchecked(seed + attempt), out var route,
                    out var candidateFailureLog)) {
                failureLog = candidateFailureLog ?? failureLog;
                continue;
            }

            if (route.AllNodesVisited && validationGraph.HasAssignmentsForAllRules(route))
                return true;

            failureLog = route.Log;
        }

        return false;
    }

    private static void Shuffle<T>(IList<T> items, Rng rng) {
        for (var i = 0; i < items.Count; i++) {
            var j = rng.Next(0, i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private Key RouteKey(string itemId)
        => _routeKeys[itemId];

    private Key[] RouteKeys(ImmutableArray<string> itemIds)
        => [
            .. itemIds
                .Where(_routeKeys.ContainsKey)
                .Select(RouteKey)
        ];

    private Node Room(string id, string label, int row, int column) {
        var node = _builder.Room(label);
        _routeOrderByNode[node] = row;
        _diagramNodeIds[node] = id;
        _diagramNodes.Add(new(id, label, row, column));
        return node;
    }

    private void Door(Node source, Node target, params Key[] keys) {
        _builder.Door(source, target, [.. keys.Select(key => (Requirement)key)]);
        AddDiagramEdge(source, target, keys, isNoReturn: false);
    }

    private void NoReturn(Node source, Node target, params Key[] keys) {
        _builder.NoReturn(source, target, [.. keys.Select(key => (Requirement)key)]);
        AddDiagramEdge(source, target, keys, isNoReturn: true);
    }

    private void AddDiagramEdge(Node source, Node target, Key[] keys, bool isNoReturn) {
        var labels = keys
            .Select(key => key.Label ?? key.ToString())
            .ToImmutableArray();
        _diagramEdges.Add(new(
            _diagramNodeIds[source],
            _diagramNodeIds[target],
            labels,
            isNoReturn));
    }

    private RouteTarget? ClassifyTarget(ItemReplacementTarget target) {
        var placement = target.Placement;
        if (ScriptedSceneSafety.IsFlashbackPath(placement.SceneFile))
            return null;

        if (_data.UnsafeTargets.Any(matcher => matcher.Matches(placement)))
            return null;

        foreach (var rule in _data.TargetClassifications) {
            if (rule.Chapter != placement.Chapter)
                continue;

            if (!rule.Match.Matches(placement))
                continue;

            if (rule.Exclude)
                return null;

            return new RouteTarget(_roomsById[rule.RoomId!], rule.GroupMask, rule.RegionName);
        }

        return null;
    }

    private int GetTargetAccessRequirementMask(ItemReplacementTarget target) {
        var mask = 0;
        foreach (var rule in _data.AccessRequirementRules) {
            if (rule.Match.Matches(target.Placement)) {
                mask |= rule.ExcludedMask;
            }
        }

        if (!_data.HatchKeySafeTargets.Any(matcher => matcher.Matches(target.Placement))) {
            mask |= _data.FloorDoorKeyMask;
        }

        return mask;
    }

    internal sealed record RouteTarget(Node Room, int GroupMask, string RegionName);
}

internal sealed record KeyItemRouteGraphDiagram(
    ImmutableArray<KeyItemRouteGraphNode> Nodes,
    ImmutableArray<KeyItemRouteGraphEdge> Edges);

internal sealed record KeyItemRouteGraphNode(
    string Id,
    string Label,
    int Row,
    int Column);

internal sealed record KeyItemRouteGraphEdge(
    string SourceId,
    string TargetId,
    ImmutableArray<string> Requirements,
    bool IsNoReturn);
