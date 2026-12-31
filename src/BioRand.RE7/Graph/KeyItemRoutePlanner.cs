using System.Collections.Immutable;
using System.Numerics;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Graph;

internal sealed class KeyItemRoutePlanner {
    private const int MaxPreferredRuleSubsetAttempts = 8192;

    private static readonly ItemDefinitionRepository _itemDefinitions = ItemDefinitionRepository.Default;
    private static readonly AreaDefinitionRepository _areaDefinitions = AreaDefinitionRepository.Default;

    private readonly KeyItemRouteData _data;

    public KeyItemRoutePlanner(KeyItemRouteData? data = null) {
        _data = data ?? KeyItemRouteData.Default;
    }

    public KeyItemReplacementPlanSet? CreateReplacementPlans(
        RandomizerLogger logger,
        Rng rng,
        IReadOnlyCollection<ItemReplacementTarget> availableTargets) {
        var supportedIds = _data.KeyItems
            .Select(rule => rule.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var randomizableRules = _data.KeyItems
            .Where(rule => !_data.PreservedVanillaKeyItemIds.Contains(rule.Id))
            .ToImmutableArray();
        var routeSeed = rng.Next();

        foreach (var preservedRule in _data.KeyItems.Where(rule => _data.PreservedVanillaKeyItemIds.Contains(rule.Id))) {
            logger.LogLine(
                $"Skipped key item {_itemDefinitions.GetName(preservedRule.Id)}: vanilla placement is preserved until exact access-sphere data is available.");
        }

        foreach (var activeRules in EnumerateRuleSubsets(randomizableRules)) {
            var activeIds = activeRules
                .Select(rule => rule.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var activeTargets = availableTargets
                .Where(target => !supportedIds.Contains(target.Placement.Id) || activeIds.Contains(target.Placement.Id))
                .ToList();
            var planSet = TryCreateReplacementPlans(routeSeed, activeRules, activeTargets,
                randomizableRules.Length, logger);
            if (planSet == null)
                continue;

            foreach (var skippedRule in randomizableRules.Where(rule => !activeIds.Contains(rule.Id))) {
                logger.LogLine(
                    $"Skipped key item {_itemDefinitions.GetName(skippedRule.Id)}: no complete safe route was found after excluding drawer-backed pickups; vanilla placement is preserved.");
            }

            return planSet;
        }

        logger.LogLine(
            "Skipped key item randomization: no supported key item could be placed on a complete safe route " +
            $"after {MaxPreferredRuleSubsetAttempts} preferred fallback attempts and a deterministic greedy fallback.");
        return null;
    }

    private KeyItemReplacementPlanSet? TryCreateReplacementPlans(
        int routeSeed,
        ImmutableArray<KeyItemRule> activeRules,
        IReadOnlyCollection<ItemReplacementTarget> availableTargets,
        int fullRuleCount,
        RandomizerLogger logger) {
        var routeGraph = new KeyItemRouteGraph(activeRules, _data);
        foreach (var target in availableTargets
                     .OrderBy(target => target.Placement.SceneFile, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(target => target.TargetGuid)) {
            routeGraph.TryAddTarget(target);
        }

        foreach (var rule in activeRules) {
            if (!routeGraph.HasCandidate(rule)) {
                if (activeRules.Length == fullRuleCount) {
                    logger.LogLine(
                        $"Skipped key item {_itemDefinitions.GetName(rule.Id)}: no route-safe candidate placement was found.");
                }

                return null;
            }
        }

        if (!routeGraph.TryGenerateAssignments(routeSeed, out var assignments, out var routeFailureLog)) {
            if (activeRules.Length == fullRuleCount) {
                logger.LogLine(
                    $"Skipped full key item route: route graph could not assign and validate every progression key after {KeyItemRouteGraph.MaxRouteSeedAttempts} bounded attempts.");
                if (!string.IsNullOrWhiteSpace(routeFailureLog)) {
                    logger.LogLine(routeFailureLog);
                }
            }

            return null;
        }

        if (assignments.Length != activeRules.Length) {
            return null;
        }

        var result = new Dictionary<KeyItemReplacementKey, KeyItemReplacementPlan>();
        foreach (var assignment in assignments) {
            if (result.ContainsKey(assignment.Target.Key)) {
                logger.LogLine(
                    $"Skipped key item randomization: route graph assigned multiple key items to {_areaDefinitions.FormatScenePath(assignment.Target.Placement.SceneFile)}.");
                return null;
            }

            result[assignment.Target.Key] = KeyItemReplacementPlan.KeyItem(
                assignment.Target.Placement,
                assignment.Target.TargetGuid,
                assignment.Rule);
            logger.LogLine($"[KEY ITEM ROUTE] {_itemDefinitions.GetName(assignment.Rule.Id)} " +
                           $"-> {assignment.RegionName}: {_areaDefinitions.FormatScenePath(assignment.Target.Placement.SceneFile)} " +
                           $"[{assignment.Target.Placement.Position}]");
            logger.LogLine($"GUID: {assignment.Target.TargetGuid}");
        }

        return new KeyItemReplacementPlanSet(result, activeRules, assignments);
    }

    private static IEnumerable<ImmutableArray<KeyItemRule>> EnumerateRuleSubsets(ImmutableArray<KeyItemRule> rules) {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var subset in EnumeratePreferredRuleSubsets(rules).Take(MaxPreferredRuleSubsetAttempts)) {
            if (seen.Add(GetRuleSubsetSignature(subset)))
                yield return subset;
        }

        var activeRules = rules;
        while (activeRules.Length > 0) {
            if (seen.Add(GetRuleSubsetSignature(activeRules)))
                yield return activeRules;

            var dropRule = activeRules
                .OrderBy(rule => rule.Priority)
                .ThenBy(rule => rule.Id, StringComparer.OrdinalIgnoreCase)
                .First();
            activeRules = activeRules.Remove(dropRule);
        }
    }

    private static IEnumerable<ImmutableArray<KeyItemRule>> EnumeratePreferredRuleSubsets(
        ImmutableArray<KeyItemRule> rules) {
        for (var omittedCount = 0; omittedCount < rules.Length; omittedCount++) {
            var candidates = EnumerateIndexCombinations(rules.Length, omittedCount)
                .Select(omittedIndices => new {
                    OmittedIndices = omittedIndices,
                    OmittedPriority = omittedIndices.Sum(index => rules[index].Priority),
                    OmittedMask = omittedIndices.Aggregate(
                        BigInteger.Zero,
                        (mask, index) => mask | (BigInteger.One << index)),
                })
                .OrderBy(candidate => candidate.OmittedPriority)
                .ThenByDescending(candidate => candidate.OmittedMask);

            foreach (var candidate in candidates) {
                var omitted = candidate.OmittedIndices.ToHashSet();
                yield return rules
                    .Where((_, index) => !omitted.Contains(index))
                    .ToImmutableArray();
            }
        }
    }

    private static IEnumerable<ImmutableArray<int>> EnumerateIndexCombinations(int itemCount, int selectionCount) {
        if (selectionCount == 0) {
            yield return [];
            yield break;
        }

        var selected = new int[selectionCount];
        foreach (var result in Enumerate(0, 0))
            yield return result;

        IEnumerable<ImmutableArray<int>> Enumerate(int depth, int startIndex) {
            if (depth == selectionCount) {
                yield return [.. selected];
                yield break;
            }

            var remaining = selectionCount - depth;
            for (var index = startIndex; index <= itemCount - remaining; index++) {
                selected[depth] = index;
                foreach (var result in Enumerate(depth + 1, index + 1))
                    yield return result;
            }
        }
    }

    private static string GetRuleSubsetSignature(ImmutableArray<KeyItemRule> rules)
        => string.Join('\u001F', rules.Select(rule => rule.Id));
}
