using System.Text;
using BioRand.RE7.Modifiers;
using BioRand.RE7.Services;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public sealed class DlcCompatibilityRegistryTests {
    [Fact]
    public void DefaultRegistry_CoversAllFourteenDlcWeaponsAsExperimental() {
        var registry = DlcCompatibilityRegistry.Default;

        Assert.Equal(14, registry.Weapons.Length);
        Assert.Equal(DlcWeaponCatalog.Weapons.Select(w => w.ItemId), registry.Weapons.Select(w => w.Id));
        Assert.All(registry.Weapons, entry => {
            Assert.Equal(DlcContentKind.Weapon, entry.Kind);
            Assert.Equal(DlcSupportStatus.Experimental, entry.SupportStatus);
            Assert.Equal(entry.SourceChapter == 8 ? DlcType.NotAHero : DlcType.EndOfZoe, entry.Dlc);
            Assert.False(string.IsNullOrWhiteSpace(entry.Name));
            Assert.False(string.IsNullOrWhiteSpace(entry.ComponentType));
            Assert.False(string.IsNullOrWhiteSpace(entry.SourceSettingsFile));
            Assert.False(string.IsNullOrWhiteSpace(entry.SourceResourceScene));
            Assert.False(string.IsNullOrWhiteSpace(entry.InventoryPrefab));
        });

        Assert.Empty(registry.GetSelectableWeapons(allowExperimental: false));
        Assert.Equal(14, registry.GetSelectableWeapons(allowExperimental: true).Length);
        Assert.Equal([DlcCampaignItems.Ch9FirstAidMedId], registry.GetSelectableItems(allowExperimental: false).Select(e => e.Id));
        Assert.Equal(
            [DlcCampaignItems.Ch9FirstAidMedId],
            registry.GetEntriesByStatus(DlcSupportStatus.Certified).Where(e => e.Kind != DlcContentKind.Enemy).Select(e => e.Id));
        Assert.Equal(14, registry.GetEntriesByStatus(DlcSupportStatus.Experimental).Count(e => e.Kind != DlcContentKind.Enemy));
    }

    [Theory]
    [InlineData(DlcSupportStatus.Discovered, false, false)]
    [InlineData(DlcSupportStatus.Discovered, true, false)]
    [InlineData(DlcSupportStatus.StaticReady, false, false)]
    [InlineData(DlcSupportStatus.StaticReady, true, false)]
    [InlineData(DlcSupportStatus.Experimental, false, false)]
    [InlineData(DlcSupportStatus.Experimental, true, true)]
    [InlineData(DlcSupportStatus.Certified, false, true)]
    [InlineData(DlcSupportStatus.Certified, true, true)]
    public void IsSelectableStatus_EnforcesCertificationAndExperimentalGate(
        DlcSupportStatus status,
        bool allowExperimental,
        bool expected) {
        Assert.Equal(expected, DlcCompatibilityRegistry.IsSelectableStatus(status, allowExperimental));
    }

    [Fact]
    public void Registry_FiltersWeaponsItemsAndEnemiesBySupportStatus() {
        var registry = CreateMixedRegistry();

        Assert.Equal(["wp-certified"], registry.GetSelectableWeapons(allowExperimental: false).Select(e => e.Id));
        Assert.Equal(["wp-experimental", "wp-certified"], registry.GetSelectableWeapons(allowExperimental: true).Select(e => e.Id));

        Assert.Equal(["item-certified"], registry.GetSelectableItems(allowExperimental: false).Select(e => e.Id));
        Assert.Equal(["item-experimental", "item-certified"], registry.GetSelectableItems(allowExperimental: true).Select(e => e.Id));

        Assert.Equal(["enemy-certified"], registry.GetSelectableEnemies(allowExperimental: false).Select(e => e.Id));
        Assert.Equal(["enemy-experimental", "enemy-certified"], registry.GetSelectableEnemies(allowExperimental: true).Select(e => e.Id));

        Assert.Equal(
            ["wp-certified", "item-certified", "enemy-certified"],
            registry.GetSelectableEntries(allowExperimental: false).Select(e => e.Id));
        Assert.Equal(
            ["wp-experimental", "wp-certified", "item-experimental", "item-certified", "enemy-experimental", "enemy-certified"],
            registry.GetSelectableEntries(allowExperimental: true).Select(e => e.Id));

        Assert.Equal(DlcSupportStatus.StaticReady, registry.GetSupportStatus("WP-STATIC"));
        Assert.Null(registry.GetSupportStatus("unknown-id"));
        Assert.True(registry.TryGetEnemy("enemy-experimental", out var enemy));
        Assert.Equal("CH8Em4200", enemy!.ComponentFamilyAlias);
        Assert.Equal("Em4210", enemy.UnitAlias);
    }

    [Fact]
    public void Registry_RejectsDuplicateOrEmptyIds() {
        var first = CreateWeaponEntry("dup-id", DlcSupportStatus.Discovered);
        var second = CreateItemEntry("DUP-ID", DlcSupportStatus.Certified);

        Assert.Throws<ArgumentException>(() => new DlcCompatibilityRegistry(weapons: [first], items: [second]));
        Assert.Throws<ArgumentException>(() => new DlcCompatibilityRegistry(items: [CreateItemEntry("", DlcSupportStatus.Discovered)]));
    }

    [Fact]
    public void WeaponSource_SupportStatusGatesCampaignCandidateAndSelection() {
        var sample = DlcWeaponCatalog.Weapons[0];

        var discovered = sample with { SupportStatus = DlcSupportStatus.Discovered };
        Assert.False(discovered.IsCampaignCandidate);
        Assert.False(discovered.IsCertified);
        Assert.False(discovered.IsSelectable(allowExperimental: false));
        Assert.False(discovered.IsSelectable(allowExperimental: true));

        var staticReady = sample with { SupportStatus = DlcSupportStatus.StaticReady };
        Assert.False(staticReady.IsCampaignCandidate);
        Assert.False(staticReady.IsCertified);
        Assert.False(staticReady.IsSelectable(allowExperimental: false));
        Assert.False(staticReady.IsSelectable(allowExperimental: true));

        var experimental = sample with { SupportStatus = DlcSupportStatus.Experimental };
        Assert.True(experimental.IsCampaignCandidate);
        Assert.False(experimental.IsCertified);
        Assert.False(experimental.IsSelectable(allowExperimental: false));
        Assert.True(experimental.IsSelectable(allowExperimental: true));

        var certified = sample with { SupportStatus = DlcSupportStatus.Certified };
        Assert.True(certified.IsCampaignCandidate);
        Assert.True(certified.IsCertified);
        Assert.True(certified.IsSelectable(allowExperimental: false));
        Assert.True(certified.IsSelectable(allowExperimental: true));

        var noAdapter = certified with { Adapter = DlcWeaponAdapter.None };
        Assert.False(noAdapter.IsLabCandidate);
        Assert.False(noAdapter.IsCampaignCandidate);
        Assert.False(noAdapter.IsSelectable(allowExperimental: false));
        Assert.False(noAdapter.IsSelectable(allowExperimental: true));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    public void ContextCertificationGate_RespectsBaseGameOnlyAllowDlcItemsAndExperimentalOption(
        bool baseGameOnly,
        bool allowDlcItems,
        bool experimentalWeapons) {
        var registry = CreateMixedRegistry();
        using var randomizer = TestGenerator.Create(new RandomizerInput {
            Configuration = RandomizerTest.CreateFeatureTestConfiguration(c => {
                c[DlcContent.BaseGameOnlyConfigKey] = baseGameOnly;
                c[ItemRandomizer.AllowDlcItemsConfigKey] = allowDlcItems;
                c[DlcCampaignWeapons.ConfigKey] = experimentalWeapons;
            }),
        }, "unused");

        var dlcAllowed = !baseGameOnly;
        var itemsAllowed = dlcAllowed && allowDlcItems;

        Assert.False(DlcContent.IsRegistryEntrySelectable(randomizer, "wp-discovered", registry));
        Assert.False(DlcContent.IsRegistryEntrySelectable(randomizer, "wp-static", registry));
        Assert.Equal(itemsAllowed && experimentalWeapons, DlcContent.IsRegistryEntrySelectable(randomizer, "wp-experimental", registry));
        Assert.Equal(itemsAllowed, DlcContent.IsRegistryEntrySelectable(randomizer, "wp-certified", registry));

        Assert.False(DlcContent.IsRegistryEntrySelectable(randomizer, "item-discovered", registry));
        Assert.False(DlcContent.IsRegistryEntrySelectable(randomizer, "item-static", registry));
        Assert.False(DlcContent.IsRegistryEntrySelectable(randomizer, "item-experimental", registry));
        Assert.Equal(itemsAllowed, DlcContent.IsRegistryEntrySelectable(randomizer, "item-certified", registry));

        Assert.False(DlcContent.IsRegistryEntrySelectable(randomizer, "enemy-discovered", registry));
        Assert.False(DlcContent.IsRegistryEntrySelectable(randomizer, "enemy-static", registry));
        Assert.False(DlcContent.IsRegistryEntrySelectable(randomizer, "enemy-experimental", registry));
        Assert.Equal(dlcAllowed, DlcContent.IsRegistryEntrySelectable(randomizer, "enemy-certified", registry));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DefaultProfilePools_NeverIncludeEntriesBelowCertified(bool baseGameOnly) {
        var config = Re7RandomizerConfigurationDefinition.Create().GetDefault();
        config[DlcContent.BaseGameOnlyConfigKey] = baseGameOnly;

        using var randomizer = TestGenerator.Create(new RandomizerInput { Configuration = config }, "unused");
        var itemRandomizer = randomizer.GetService<ItemRandomizer>();
        var uncertified = DlcCompatibilityRegistry.Default.AllEntries
            .Where(e => e.SupportStatus < DlcSupportStatus.Certified)
            .ToArray();
        var uncertifiedIds = uncertified.Select(e => e.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.NotEmpty(uncertified);

        foreach (var entry in uncertified) {
            var definition = ItemDefinitionRepository.Default.FromId(entry.Id);
            if (definition != null) {
                Assert.False(itemRandomizer.IsItemAllowed(definition),
                    $"Uncertified entry '{entry.Id}' ({entry.SupportStatus}) must not be allowed in default profile.");
            }
            Assert.False(itemRandomizer.IsGeneralDropAvailable(entry.Id),
                $"Uncertified entry '{entry.Id}' ({entry.SupportStatus}) must not be available as a general drop.");
        }

        var rng = randomizer.GetRng("certification-gate-guns");
        for (var i = 0; i < 64; i++) {
            var gun = itemRandomizer.GetRandomGun(rng, allowReoccurance: true);
            if (gun != null) {
                Assert.DoesNotContain(gun.Id, uncertifiedIds);
            }
        }

        var dropSettings = randomizer.GetService<StaticItemRandomizationService>().RandomItemSettings;
        var dropBag = itemRandomizer.CreateGeneralItemPool(dropSettings, randomizer.GetRng("certification-gate-drops"));
        for (var i = 0; i < 200; i++) {
            Assert.DoesNotContain(dropBag.Next(), uncertifiedIds);
        }

        var allowDlc = DlcContent.IsAllowed(randomizer)
            && randomizer.GetConfigOption<bool>(ItemRandomizer.AllowDlcItemsConfigKey);
        var experimentalWeapons = DlcCampaignWeapons.IsEnabled(randomizer);
        foreach (var category in Enum.GetValues<StartingWeaponCategory>()) {
            var ids = category.GetItemIds(experimentalWeapons, allowDlc).Select(id => id.ToString());
            Assert.All(ids, id => Assert.DoesNotContain(id, uncertifiedIds));
        }

        var cageCsv = Encoding.UTF8.GetBytes(
            "Enabled,ItemId,MinAmount,MaxAmount,CoinsMin,CoinsMax,InputItemIds\n" +
            "true,Handgun_Albert_C,1,1,3,5,Coin CoinOld\n" +
            "true,Herb,1,1,1,2,Coin CoinOld\n");
        var cagePool = BirdCageModifier.ReadPool(randomizer, cageCsv);
        Assert.DoesNotContain(cagePool, b => uncertifiedIds.Contains(b.ItemId));
        Assert.Contains(cagePool, b => b.ItemId == "Herb");

        Assert.Empty(DlcCampaignWeapons.GetSelectableSources(randomizer));
        Assert.False(DlcCampaignWeapons.HasSelectableWeapons(randomizer));
        Assert.DoesNotContain(DlcImports.GetSteps(randomizer), step => step.Name == "DLC campaign weapons");

        foreach (var enemy in EnemyDefinitions.Instance.Randomizable.Where(e => e.IsAllowed(randomizer))) {
            Assert.DoesNotContain(enemy.Id, uncertifiedIds);
            Assert.DoesNotContain(enemy.EnemyId.ToString(), uncertifiedIds);
        }
    }

    private static DlcCompatibilityRegistry CreateMixedRegistry() => new(
        weapons: [
            CreateWeaponEntry("wp-discovered", DlcSupportStatus.Discovered),
            CreateWeaponEntry("wp-static", DlcSupportStatus.StaticReady),
            CreateWeaponEntry("wp-experimental", DlcSupportStatus.Experimental),
            CreateWeaponEntry("wp-certified", DlcSupportStatus.Certified),
        ],
        items: [
            CreateItemEntry("item-discovered", DlcSupportStatus.Discovered),
            CreateItemEntry("item-static", DlcSupportStatus.StaticReady),
            CreateItemEntry("item-experimental", DlcSupportStatus.Experimental),
            CreateItemEntry("item-certified", DlcSupportStatus.Certified),
        ],
        enemies: [
            CreateEnemyEntry("enemy-discovered", DlcSupportStatus.Discovered),
            CreateEnemyEntry("enemy-static", DlcSupportStatus.StaticReady),
            CreateEnemyEntry("enemy-experimental", DlcSupportStatus.Experimental),
            CreateEnemyEntry("enemy-certified", DlcSupportStatus.Certified),
        ]);

    private static DlcWeaponCompatibilityEntry CreateWeaponEntry(string id, DlcSupportStatus status) => new(
        Id: id,
        Name: id,
        Dlc: DlcType.NotAHero,
        SourceChapter: 8,
        WeaponId: 49,
        ComponentType: "app.CH8WeaponGun",
        Adapter: DlcWeaponAdapter.Gun,
        SourceSettingsFile: DlcWeaponCatalog.SettingsPath(8),
        SourceResourceScene: "ch8/scenes/items/resources_chapter8/chrishandgun.scn",
        InventoryPrefab: $"BioRand/DlcWeapons/{id}/Item.pfb",
        IsStackWeapon: false,
        SupportStatus: status);

    private static DlcItemCompatibilityEntry CreateItemEntry(string id, DlcSupportStatus status) => new(
        Id: id,
        Name: id,
        Dlc: DlcType.EndOfZoe,
        SourceChapter: 9,
        SupportStatus: status,
        Category: "Drug",
        MaxStack: 5);

    private static DlcEnemyCompatibilityEntry CreateEnemyEntry(string id, DlcSupportStatus status) => new(
        Id: id,
        Name: id,
        Dlc: DlcType.NotAHero,
        SourceChapter: 8,
        SupportStatus: status,
        Category: "Molded",
        UnitAlias: "Em4210",
        ComponentFamilyAlias: "CH8Em4200",
        GeneratorType: "app.CH8EnemyGenerator",
        PoolType: "app.CH8EnemyPool",
        SpawnInfoType: "app.CH8EnemySpawnInfo",
        OptionType: "app.CH8EnemySpawnInfoOptionEm4200");
}
