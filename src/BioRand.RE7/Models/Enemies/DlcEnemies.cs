using System.Collections.Immutable;
using BioRand.RE7;
using BioRand.RE7.Metadata;

namespace BioRand.RE7.Models;

internal sealed record DlcEnemySource(string TemplateScene, string SpawnInfoScene, Guid SpawnInfo);

internal sealed class DlcEnemyDefinition : IEnemyDefinition {
    public required string Id { get; init; }
    public required EnemyID EnemyId { get; init; }
    public required string Name { get; init; }
    public required DlcType DlcType { get; init; }
    public required string ComponentFamily { get; init; }
    public required string PlacementId { get; init; }
    public required int BaseHealth { get; init; }
    public DlcSupportStatus Support { get; init; } = DlcSupportStatus.Discovered;
    public DlcEnemySource? Source { get; init; }
    public bool IsBoss { get; init; }
    public bool KeepsOwnGrappleMotion { get; init; }
    public EnemyID? HatchesInto { get; init; }
    public ImmutableDictionary<string, string> CampaignGrapples { get; init; } = ImmutableDictionary<string, string>.Empty;

    public EnemyCategory Category => EnemyCategory.Molded;
    public DlcType? Dlc => DlcType;
    public bool UsesEnemyGenerator => true;
    public string DirectivesHolderPath => "";
    public string ResistParamsHolderPath => "";
    public string OriginalPrefabPath => "";

    public string UnitAlias => EnemyId.ToString();
    public EnemyID SpawnInfoDonor => PlacementId switch {
        "MoldedFat" => EnemyID.Em4200,
        "MoldedQuick" => EnemyID.Em4100,
        _ => EnemyID.Em4000,
    };
    public string ChapterPrefix => DlcType == DlcType.NotAHero ? "CH8" : "CH9";
    public string RuntimeFamily => $"{ChapterPrefix}{ComponentFamily}";
    public string ComponentPrefix => $"app.{RuntimeFamily}";
    public string ActionControllerType => $"{ComponentPrefix}ActionController";
    public string GrappleType => $"{ComponentPrefix}Grapple";
    public string? SpawnOptionType => $"app.{ChapterPrefix}EnemySpawnInfoOption{ComponentFamily}";
    public bool IsSelectable => DlcCompatibilityRegistry.IsSelectableStatus(Support) && Source != null && !IsBoss;

    bool IEnemyDefinition.IsAllowed(IReeRandomizerContext context)
        => IsSelectable && DlcEnemies.IsEnabled(context);
}

internal static class DlcEnemies {
    public const string ConfigKey = "dlc-campaign-enemies";

    private const string Ch8Enemies = "ch8/scenes/chapter/chapter8/enemy_c08.scn";
    private const string Ch8Main300 = "ch8/scenes/chapter/chapter8/main300generator.scn";
    private const string Ch8Main400 = "ch8/scenes/chapter/chapter8/main400generator.scn";
    private const string Ch8Mother = "ch8/scenes/chapter/chapter8/mother_c08.scn";
    private const string Ch9Enemies2 = "ch9/scenes/chapter/enemy/chapter9_2/enemy_c09_2.scn";
    private const string Ch9Boat = "ch9/scenes/chapter/enemy/chapter9_2/steamboat/c09_2_enemyset_steamboat.scn";
    private const string Ch9Enemies3 = "ch9/scenes/chapter/enemy/chapter9_3/enemy_c09_3.scn";
    private const string Ch9Camp = "ch9/scenes/chapter/enemy/chapter9_2/camparea/c09_2_enemyset_camparea.scn";
    private const string Ch9Church = "ch9/scenes/chapter/enemy/chapter9_3/church/c09_3_enemyset_church.scn";

    private static readonly ImmutableDictionary<string, string> SwampMoldedGrapples = Grapples(
        ("Bite", "Em4000/grapple/Bite"),
        ("Mount", "Em4000/grapple/Mount"),
        ("Slash", "Em4000/grapple/Blade"),
        ("SneakB", "Em4000/grapple/Bite"),
        ("FinishblowL", "Em4000/grapple/Bite"),
        ("FinishblowR", "Em4000/grapple/Bite"),
        ("Gauntlet", "Em4000/grapple/Bite"));

    public static ImmutableArray<DlcEnemyDefinition> All { get; } = [
        NotAHero("NotAHeroEm4210", EnemyID.Em4210, "Fat Headless Molded (Not a Hero)", "Em4200", "MoldedFat", 900,
            Source(Ch8Enemies, Ch8Main300, "d24585c0-9827-4fa7-bf44-bb3d1e53101c"),
            Grapples(("Mount", "Em4200/grapple/Mount")),
            fightsInCampaign: true),
        NotAHero("NotAHeroEm4400", EnemyID.Em4400, "Mama Mold (Not a Hero)", "Em4400", "MoldedFat", 6000,
            Source(Ch8Mother, Ch8Mother, "40d56ae9-6c1f-46f4-873d-e53efe05df88"),
            Grapples(("Mount", "Em4200/grapple/Mount"), ("AllFoursSmash", "Em4200/grapple/Mount")),
            keepsOwnGrappleMotion: true, fightsInCampaign: true),
        NotAHero("NotAHeroEm4450", EnemyID.Em4450, "Little Crawler (Not a Hero)", "Em4450", "MoldedQuick", 300,
            Source(Ch8Enemies, Ch8Main300, "c10f0f2f-9104-4f7a-b601-4e01f49fe8bf"),
            Grapples(("Exprotion", "Em4100/grapple/Aerial")),
            keepsOwnGrappleMotion: true, fightsInCampaign: true),
        NotAHero("NotAHeroEm4460", EnemyID.Em4460, "Egg Sac (Not a Hero)", "Em4460", "MoldedQuick", 300,
            Source(Ch8Enemies, Ch8Main300, "5ee2b610-a97d-4e1b-b1ec-fd82681dd517"),
            Grapples(("Explosion", "Em4100/grapple/Aerial")),
            keepsOwnGrappleMotion: true, fightsInCampaign: true, hatchesInto: EnemyID.Em4450),
        NotAHero("NotAHeroEm4470", EnemyID.Em4470, "Mama Mold Egg Sac (Not a Hero)", "Em4460", "MoldedQuick", 300,
            Source(Ch8Mother, Ch8Mother, "df9d63c4-0da7-4fdf-8d33-ca9c349bfd67"),
            Grapples(("Explosion", "Em4100/grapple/Aerial")),
            keepsOwnGrappleMotion: true, fightsInCampaign: true, hatchesInto: EnemyID.Em4450),
        NotAHero("NotAHeroEm4500", EnemyID.Em4500, "Mutated Lucas (Not a Hero)", "Em4500", "MoldedFat", 20000, isBoss: true),
        NotAHero("NotAHeroEm4600", EnemyID.Em4600, "Fumer (Not a Hero)", "Em4000", "Molded", 1200,
            Source(Ch8Enemies, Ch8Main400, "d575d54c-d089-4e33-a207-464788a57d69"),
            Grapples(
                ("Bite", "Em4000/grapple/Bite"),
                ("Mount", "Em4000/grapple/Mount"),
                ("Slash", "Em4000/grapple/Blade"),
                ("Counter", "Em4000/grapple/Bite"),
                ("Panch", "Em4000/grapple/Bite")),
            fightsInCampaign: true),
        EndOfZoe("EndOfZoeEm5700", EnemyID.Em5700, "Cut Flying Bug (End of Zoe)", "Em5700", "Molded", 1200),
        EndOfZoe("EndOfZoeEm5800", EnemyID.Em5800, "Cut Insect Hive (End of Zoe)", "Em5800", "Molded", 1200),
        EndOfZoe("EndOfZoeEm5850", EnemyID.Em5850, "Cut Insect Swarm (End of Zoe)", "Em5850", "Molded", 1200),
        EndOfZoe("EndOfZoeEm6700", EnemyID.Em6700, "Cut Swamp Claw Enemy (End of Zoe)", "Em6700", "Molded", 1200),
        EndOfZoe("EndOfZoeEm7500", EnemyID.Em7500, "Alligator (End of Zoe)", "Em7500", "MoldedFat", 6000,
            Source(Ch9Enemies2, Ch9Camp, "4a07d676-9fa0-435a-a466-548afd72b04a"),
            Grapples(
                ("SneakB", "Em4000/grapple/Bite"),
                ("DeathRoll", "Em4000/grapple/Bite"),
                ("DeathEscape", "Em4000/grapple/Bite")),
            keepsOwnGrappleMotion: true, fightsInCampaign: true),
        EndOfZoe("EndOfZoeEm7700", EnemyID.Em7700, "Swamp Molded (End of Zoe)", "Em7700", "Molded", 1200,
            Source(Ch9Enemies2, Ch9Boat, "3c73a190-f1d1-4fc3-8ad4-48ee0d74d2d7"),
            SwampMoldedGrapples, keepsOwnGrappleMotion: true, fightsInCampaign: true),
        EndOfZoe("EndOfZoeEm7700Blade", EnemyID.Em7700Blade, "Blade Swamp Molded (End of Zoe)", "Em7700", "Molded", 1200,
            Source(Ch9Enemies2, Ch9Boat, "423ff414-da93-4742-9cba-566156a9e1a7"),
            SwampMoldedGrapples, keepsOwnGrappleMotion: true, fightsInCampaign: true),
        EndOfZoe("EndOfZoeEm7800", EnemyID.Em7800, "Quick Swamp Molded (End of Zoe)", "Em7800", "MoldedQuick", 900,
            Source(Ch9Enemies3, Ch9Camp, "1a80fbda-595a-4533-b083-6e6bdcf9d182"),
            Grapples(("AerialThrust", "Em4100/grapple/Aerial"), ("SneakB", "Em4100/grapple/Aerial")),
            fightsInCampaign: true),
        EndOfZoe("EndOfZoeEm7900", EnemyID.Em7900, "Fat Swamp Molded (End of Zoe)", "Em7900", "MoldedFat", 6000,
            Source(Ch9Enemies3, Ch9Church, "61b989ae-5f79-4756-82eb-f3c0f935c0d2"),
            Grapples(("Mount", "Em4200/grapple/Mount")),
            fightsInCampaign: true),
    ];

    public static ImmutableArray<string> RequiredAssetPaths { get; } = [.. System.Text.Encoding.UTF8
        .GetString(EmbeddedData.GetFile("dlc_enemy_assets.txt"))
        .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Order(StringComparer.Ordinal)];

    public static ImmutableArray<string> BaselineAssetPaths { get; } = [.. RequiredAssetPaths.Where(Re7Randomizer.IsBaselineFile)];

    public static ImmutableArray<DlcEnemyDefinition> Selectable { get; } = [.. All.Where(enemy => enemy.IsSelectable)];

    public static ImmutableArray<ImmutableArray<DlcEnemyDefinition>> DropChanceGroups { get; } = [.. Selectable
        .GroupBy(enemy => enemy.RuntimeFamily)
        .Select(group => group.ToImmutableArray())];

    public static bool IsEnabled(IReeRandomizerContext context)
        => DlcContent.IsAllowed(context) && context.GetConfigOption(ConfigKey, false);

    public static ImmutableArray<DlcEnemyDefinition> GetSelectable(IReeRandomizerContext context)
        => IsEnabled(context) ? Selectable : [];

    internal static IEnumerable<DlcEnemyCompatibilityEntry> CreateCompatibilityEntries()
        => All.Select(enemy => new DlcEnemyCompatibilityEntry(
            Id: enemy.Id,
            Name: enemy.Name,
            Dlc: enemy.DlcType,
            SourceChapter: enemy.DlcType == DlcType.NotAHero ? 8 : 9,
            SupportStatus: enemy.Support,
            Category: enemy.PlacementId,
            UnitAlias: enemy.UnitAlias,
            ComponentFamilyAlias: enemy.ComponentPrefix,
            OptionType: enemy.SpawnOptionType!,
            SourceTemplateScene: enemy.Source?.TemplateScene ?? "",
            SourceSpawnInfoScene: enemy.Source?.SpawnInfoScene ?? ""));

    private static DlcEnemySource Source(string templateScene, string spawnInfoScene, string spawnInfo)
        => new(templateScene.SceneFile(), spawnInfoScene.SceneFile(), new Guid(spawnInfo));

    private static ImmutableDictionary<string, string> Grapples(params (string Name, string CampaignPair)[] grapples)
        => grapples.ToImmutableDictionary(grapple => grapple.Name, grapple => grapple.CampaignPair);

    private static DlcEnemyDefinition NotAHero(
        string id, EnemyID enemyId, string name, string family, string placementId, int health,
        DlcEnemySource? source = null, ImmutableDictionary<string, string>? grapples = null, bool isBoss = false,
        bool keepsOwnGrappleMotion = false, bool fightsInCampaign = false, EnemyID? hatchesInto = null)
        => Create(DlcType.NotAHero, id, enemyId, name, family, placementId, health, source, grapples, isBoss, keepsOwnGrappleMotion, fightsInCampaign, hatchesInto);

    private static DlcEnemyDefinition EndOfZoe(
        string id, EnemyID enemyId, string name, string family, string placementId, int health,
        DlcEnemySource? source = null, ImmutableDictionary<string, string>? grapples = null,
        bool keepsOwnGrappleMotion = false, bool fightsInCampaign = false)
        => Create(DlcType.EndOfZoe, id, enemyId, name, family, placementId, health, source, grapples, false, keepsOwnGrappleMotion, fightsInCampaign);

    private static DlcEnemyDefinition Create(
        DlcType dlc, string id, EnemyID enemyId, string name, string family, string placementId, int health,
        DlcEnemySource? source, ImmutableDictionary<string, string>? grapples, bool isBoss, bool keepsOwnGrappleMotion,
        bool fightsInCampaign, EnemyID? hatchesInto = null)
        => new() {
            Id = id,
            EnemyId = enemyId,
            Name = name,
            DlcType = dlc,
            ComponentFamily = family,
            PlacementId = placementId,
            BaseHealth = health,
            Source = source,
            Support = source == null ? DlcSupportStatus.Discovered
                : fightsInCampaign ? DlcSupportStatus.Certified : DlcSupportStatus.Experimental,
            CampaignGrapples = grapples ?? ImmutableDictionary<string, string>.Empty,
            IsBoss = isBoss,
            KeepsOwnGrappleMotion = keepsOwnGrappleMotion,
            HatchesInto = hatchesInto,
        };
}
