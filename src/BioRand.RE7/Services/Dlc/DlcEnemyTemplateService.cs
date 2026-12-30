using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Rsz;
using System.Collections.Immutable;
using System.Numerics;
using System.Text.RegularExpressions;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal sealed class DlcEnemyTemplateService(IReeRandomizerContext context) {
    private const string EnemyTag = "Enemy";
    private const string HatchlingField = "OptionSpawnInfo";
    private const string SpawnInfoType = "app.EnemySpawnInfo";
    private const string HatchlingInfoType = "app.CH8EnemySpawnInfo";
    private const string DelayField = "IsPermitDelayGenerate";
    private const string DlcSpawnOptionType = "app.EnemySpawnInfoOptionDLC";

    private readonly Dictionary<string, RszScene> _scenes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<EnemyID, RszGameObject> _enemyTemplates = [];
    private readonly Dictionary<EnemyID, RszGameObject> _spawnInfoTemplates = [];

    public RszGameObject GetEnemyTemplate(DlcEnemyDefinition enemy) {
        if (_enemyTemplates.TryGetValue(enemy.EnemyId, out var template))
            return template;

        var source = GetSource(enemy);
        template = ReadScene(enemy, source.TemplateScene).FindGameObject(gameObject =>
                gameObject.Name == enemy.UnitAlias && gameObject.FindComponent(enemy.ActionControllerType) != null)
            ?? throw new InvalidDataException(
                $"{source.TemplateScene} holds no '{enemy.UnitAlias}' with {enemy.ActionControllerType}.");
        if (template.Settings.Get<string>("Tag") != EnemyTag)
            throw new InvalidDataException($"DLC enemy '{enemy.UnitAlias}' is not tagged '{EnemyTag}'.");

        template = DlcEnemyGrapple.UseCampaignPairs(template, enemy);
        template = DlcEnemyDirectiveImport.UseCampaignDirective(template, enemy);
        template = DlcEnemyAttackImport.UseCappedAttacks(template, enemy);
        template = DlcEnemyNavigation.StayOnFloor(template);
        template = DlcEnemyHatching.LetHatch(template, enemy);
        template = DlcEnemyAwakeOrder.UseCampaignOrder(template, enemy, GetCampaignTemplate(enemy));
        _enemyTemplates.Add(enemy.EnemyId, template);
        return template;
    }

    public RszGameObject GetSpawnInfoTemplate(DlcEnemyDefinition enemy) {
        if (_spawnInfoTemplates.TryGetValue(enemy.EnemyId, out var template))
            return template;

        var source = GetSource(enemy);
        var dlcSpawnInfo = ReadScene(enemy, source.SpawnInfoScene).FindGameObject(source.SpawnInfo)
            ?? throw new InvalidDataException($"{source.SpawnInfoScene} holds no spawn info {source.SpawnInfo}.");
        var option = dlcSpawnInfo.FindComponent(enemy.SpawnOptionType!)
            ?? throw new InvalidDataException(
                $"Spawn info {source.SpawnInfo} for '{enemy.UnitAlias}' has no {enemy.SpawnOptionType}.");

        var donor = context.GetService<TemplateService>().GetEnemySpawnInfo(enemy.SpawnInfoDonor.ToString());
        var components = donor.Components
            .Where(component => !DlcEnemySpawnOption.IsSpawnInfoOption(component))
            .ToImmutableArray()
            .Add(DlcEnemyHatching.WatchAllAround(DlcEnemySpawnOption.Bake(option), enemy));
        if (dlcSpawnInfo.FindComponent(DlcSpawnOptionType) is { } dlcOption)
            components = components.Add(dlcOption);

        var spawnInfo = donor.FindComponent<app.EnemySpawnInfo>()!;
        spawnInfo.UnitAlias = enemy.UnitAlias;
        UseDlcRankDefaults(spawnInfo);
        template = donor.WithComponents(components).AddOrUpdateComponent(spawnInfo);
        if (enemy.HatchesInto is { } hatchling)
            template = template.WithChildren([CreateHatchling(hatchling, dlcSpawnInfo, option)]);

        _spawnInfoTemplates.Add(enemy.EnemyId, template);
        return template;
    }

    private RszGameObject CreateHatchling(EnemyID hatchlingId, RszGameObject sacSpawnInfo, RszObjectNode sacOption) {
        var hatchling = DlcEnemies.All.Single(enemy => enemy.EnemyId == hatchlingId);
        var guid = sacOption.Get<Guid>(HatchlingField);
        var source = sacSpawnInfo.FindGameObject(guid);
        var option = source?.FindComponent(hatchling.SpawnOptionType!)
            ?? throw new InvalidDataException($"Egg sac spawn info {sacSpawnInfo.Guid} holds no {hatchling.SpawnOptionType}.");
        var template = GetSpawnInfoTemplate(hatchling);
        var spawnInfo = template.FindComponent(SpawnInfoType)!;
        var hatchlingInfo = spawnInfo.Type.Fields.Aggregate(
            source.FindComponent(HatchlingInfoType)!,
            (info, field) => info.Set(field.Name, spawnInfo[field.Name]))
            .Set(DelayField, false);
        return template
            .WithComponents(template.Components.Replace(spawnInfo, hatchlingInfo))
            .WithGuid(guid)
            .WithName(hatchling.UnitAlias)
            .AddOrUpdateComponent(DlcEnemySpawnOption.Bake(option))
            .AddOrUpdateComponent(new GeneratedViaTransform {
                Position = Vector3.Zero,
                Rotation = Quaternion.Identity,
                Scale = Vector3.One,
            });
    }

    private RszGameObject GetCampaignTemplate(DlcEnemyDefinition enemy)
        => context.GetService<TemplateService>().GetEnemyTemplate(enemy.SpawnInfoDonor.ToString());

    private static void UseDlcRankDefaults(app.EnemySpawnInfo spawnInfo) {
        if (spawnInfo.specifiedRankParameter is not { } rank)
            return;

        rank.SpecifiedDirectivesName = "";
        rank.SpecifiedResistParameterName = "";
        rank.SpecifiedSlipParameterName = "";
    }

    private static DlcEnemySource GetSource(DlcEnemyDefinition enemy)
        => enemy.Source ?? throw new InvalidOperationException($"DLC enemy '{enemy.Name}' has no template source.");

    private RszScene ReadScene(DlcEnemyDefinition enemy, string path) {
        if (_scenes.TryGetValue(path, out var scene))
            return scene;

        var data = context.TryGetFile(path) ?? throw new RandomizerUserException(
            $"{enemy.Name} needs a baseline built from an installation that contains {DescribeDlc(enemy.DlcType)}. Missing: {path}");
        scene = new ScnFile(FileVersions.SceneFileVersion, data).ReadScene(context.TypeRepository);
        _scenes.Add(path, scene);
        return scene;
    }

    private static string DescribeDlc(DlcType dlc)
        => dlc == DlcType.NotAHero ? "Not a Hero" : "End of Zoe";
}

internal static class DlcEnemyHatching {
    internal const int MaxLiveHatchlings = 4;

    internal const float SearchAngle = 360;
    internal const float SearchDistance = 8;

    private const string SacType = "app.CH8Em4460ActionWithMotion";
    private const string MaxLiveHatchlingsField = "babySpawnMax";

    internal static RszGameObject LetHatch(RszGameObject template, DlcEnemyDefinition enemy)
        => enemy.HatchesInto == null
            ? template
            : template.AddOrUpdateComponent(template.FindComponent(SacType)!.Set(MaxLiveHatchlingsField, MaxLiveHatchlings));

    internal static RszObjectNode WatchAllAround(RszObjectNode option, DlcEnemyDefinition enemy)
        => enemy.HatchesInto == null
            ? option
            : option.Set("playerSearch.angle", SearchAngle).Set("playerSearch.distance", SearchDistance);
}

internal static class DlcEnemyNavigation {
    internal const float FloorReach = 5;

    private const string SurfaceType = "via.navigation.NavigationSurface";
    private const string FloorReachField = "UnderSearchLength";

    internal static RszGameObject StayOnFloor(RszGameObject template)
        => template.FindComponent(SurfaceType) is { } surface && surface.Get<float>(FloorReachField) > FloorReach
            ? template.AddOrUpdateComponent(surface.Set(FloorReachField, FloorReach))
            : template;
}

internal static partial class DlcEnemyAwakeOrder {
    internal static RszGameObject UseCampaignOrder(
        RszGameObject template, DlcEnemyDefinition enemy, RszGameObject campaignTemplate) {
        if (enemy.DlcType != DlcType.EndOfZoe)
            return template;

        var roles = campaignTemplate.Components.Select(GetRole).ToList();
        return template.WithComponents([.. template.Components.OrderBy(component => {
            var index = roles.IndexOf(GetRole(component));
            return index == -1 ? roles.Count : index;
        })]);
    }

    internal static string GetRole(RszObjectNode component)
        => EnemyClassPrefix().Replace(component.Type.Name, "$1");

    [GeneratedRegex(@"^(app\.(?:AI\.)?)(?:CH[89])?(?:Em\d{4})?")]
    private static partial Regex EnemyClassPrefix();
}

internal static class DlcEnemyGrapple {
    private const string CampaignPrefabRoot = "Prefab/Character/";
    private const string EnemySide = "EnemyJack.Path";
    private const string PlayerSide = "PlayerJack.Path";

    internal static string EnemyPrefab(string campaignPair) => $"{CampaignPrefabRoot}{campaignPair}_EM.pfb";

    internal static string PlayerPrefab(string campaignPair) => $"{CampaignPrefabRoot}{campaignPair}_PL.pfb";

    internal static RszGameObject UseCampaignPairs(RszGameObject template, DlcEnemyDefinition enemy) {
        if (template.FindComponent(enemy.GrappleType) is not { } grapple)
            return template;

        var grapples = grapple.Get<RszArrayNode>("Params");
        var redirected = grapples.Children.Select(node => node is RszObjectNode param ? Redirect(param, enemy) : node);
        return template.AddOrUpdateComponent(grapple.Set("Params", new RszArrayNode(grapples.Type, [.. redirected])));
    }

    private static RszObjectNode Redirect(RszObjectNode grapple, DlcEnemyDefinition enemy) {
        var name = grapple.Get<string>("Name").TrimEnd('\0');
        if (!enemy.CampaignGrapples.TryGetValue(name, out var campaignPair))
            throw new InvalidDataException($"DLC enemy '{enemy.UnitAlias}' has no campaign grapple for '{name}'.");

        grapple = grapple.Set(PlayerSide, new RszResourceNode(PlayerPrefab(campaignPair)));
        return enemy.KeepsOwnGrappleMotion
            ? grapple
            : grapple.Set(EnemySide, new RszResourceNode(EnemyPrefab(campaignPair)));
    }
}

internal static class DlcEnemySpawnOption {
    private const string AppearType = "ThinkSet.AppearSet.AppearType";
    private const string ThinkState = "ThinkSet.StateSet.ThinkState";
    private const string CommonState = "ThinkSet.StateSet.CommonState";

    private static readonly (string Field, bool Value)[] Flags = [
        ("ThinkSet.IsAppear", true),
        ("ThinkSet.IsUseGenerator", true),
        ("isEscape", false),
        ("isUseContaminationEffect", false),
        ("isAppearPressHiPower", false),
        ("IsNoTargeting", false),
        ("IsForceTargetingToPlayer", true),
        ("isForcePlayerTargeting", true),
    ];

    private static readonly string[] States = [AppearType, ThinkState, CommonState];
    private static readonly string[] LevelNames = ["WayPointName", "EscapeTargetName"];

    internal static bool IsSpawnInfoOption(RszObjectNode component)
        => component.Type.Name.Contains("EnemySpawnInfoOption", StringComparison.Ordinal);

    internal static RszObjectNode Bake(RszObjectNode option) {
        foreach (var state in States) {
            if (HasField(option, state))
                option = option.Set(state, 0);
        }

        foreach (var (field, value) in Flags) {
            if (HasField(option, field))
                option = option.Set(field, value);
        }

        foreach (var name in LevelNames) {
            if (HasField(option, name))
                option = option.Set(name, "");
        }

        if (HasField(option, "SpawnAreaID"))
            option = option.Set("SpawnAreaID", 0);
        return option;
    }

    private static bool HasField(RszObjectNode node, string path) {
        var separator = path.IndexOf('.');
        if (separator == -1)
            return node.Type.FindFieldIndex(path) != -1;

        var index = node.Type.FindFieldIndex(path[..separator]);
        return index != -1 && node.Children[index] is RszObjectNode child && HasField(child, path[(separator + 1)..]);
    }
}
