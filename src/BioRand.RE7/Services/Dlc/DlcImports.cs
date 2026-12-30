using System.Collections.Immutable;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal static class DlcImports {
    internal sealed record Step(string Name, Action<IReeRandomizerContext> Apply);

    private static readonly Step BirthdaySkills = new(
        "Birthday skills", context => new BirthdaySkillInventoryImport(context).Apply());

    private static readonly Step GoldenCrowbar = new(
        "Golden Crowbar", context => new GoldenCrowbarInventoryImport(context).Apply());

    private static readonly Step CampaignItems = new(
        "DLC campaign items", context => new DlcCampaignItemImport(context).Apply());

    private static readonly Step CampaignWeapons = new(
        "DLC campaign weapons", context => new DlcCampaignWeaponImport(context).Apply());

    private static readonly Step EnemyAssets = new(
        "DLC enemy assets", context => new DlcEnemyAssetImport(context).Apply());

    private static readonly Step EnemySystemObjects = new(
        "DLC enemy system objects", context => new DlcEnemySystemObjectImport(context).Apply());

    private static readonly Step EnemyDirectives = new(
        "DLC enemy directives", context => new DlcEnemyDirectiveImport(context).Apply());

    private static readonly Step EnemyAttacks = new(
        "DLC enemy attacks", context => new DlcEnemyAttackImport(context).Apply());

    internal static ImmutableArray<Step> GetSteps(IReeRandomizerContext context) {
        if (!DlcContent.IsAllowed(context))
            return [];

        var steps = ImmutableArray.CreateBuilder<Step>();
        steps.Add(BirthdaySkills);
        steps.Add(GoldenCrowbar);
        if (DlcCampaignItems.HasSelectableItems(context))
            steps.Add(CampaignItems);
        if (DlcCampaignWeapons.HasSelectableWeapons(context))
            steps.Add(CampaignWeapons);
        if (!DlcEnemySystemObjectImport.GetHosts(context).IsEmpty)
            steps.AddRange(EnemyAssets, EnemyDirectives, EnemyAttacks, EnemySystemObjects);
        return steps.ToImmutable();
    }

    internal static bool ImportsGoldenCrowbar(IReeRandomizerContext context) => GetSteps(context).Contains(GoldenCrowbar);

    public static void Apply(IReeRandomizerContext context) {
        foreach (var step in GetSteps(context)) {
            step.Apply(context);
        }
    }
}
