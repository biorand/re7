using BioRand.RE7.Modifiers;
using BioRand.RE7.Services;
using BioRand.RE7.Tests.TestInfrastructure;
using Enums.app;
using Enums.app.Item;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Messages;
using IntelOrca.Biohazard.REE.Rsz;
using BioRand.RE7;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public sealed class DlcCampaignItemTests {
    private static readonly Guid ExpectedNameMsgGuid = new("e2b48d1f-c893-487a-b81f-04fe6ddf33ba");
    private static readonly Guid ExpectedManualMsgGuid = new("5c9704e8-ab3d-4499-b349-7b1e809b6baf");

    [Fact]
    public void NumaItem013_IsRegisteredInCompatibilityRegistryAndItemDefinitions() {
        var registry = DlcCompatibilityRegistry.Default;
        Assert.True(registry.TryGetItem(DlcCampaignItems.Ch9FirstAidMedId, out var entry));
        Assert.NotNull(entry);
        Assert.Equal(DlcContentKind.Item, entry!.Kind);
        Assert.Equal(DlcType.EndOfZoe, entry.Dlc);
        Assert.Equal(9, entry.SourceChapter);
        Assert.Equal(DlcSupportStatus.Certified, entry.SupportStatus);
        Assert.Equal("Drug", entry.Category);
        Assert.Equal(3, entry.MaxStack);
        Assert.Equal("CampaignRemedyAdapter", entry.BehaviorFamily);
        Assert.Equal("BioRand/DlcItems/NumaItem013/Item.pfb", entry.InventoryPrefab);
        Assert.Contains("app.WeaponRemedyAppend", entry.RequiredServices);

        var definition = ItemDefinitionRepository.Default.FromId(DlcCampaignItems.Ch9FirstAidMedId);
        Assert.NotNull(definition);
        Assert.Equal("First Aid Med (End of Zoe)", definition!.Name);
        Assert.Equal(ItemCategoryType.Drug, definition.CategoryType);
        Assert.Equal(ItemSlotSize.Slot1, definition.Size);
        Assert.Equal(DlcType.EndOfZoe, definition.Dlc);
        Assert.Equal(3, definition.MaxStack);
        Assert.True(definition.CanStoreInItemBox);

        Assert.Contains(DlcCampaignItems.Ch9FirstAidMedId, ItemDrops.GenericDrops);
        Assert.Contains(DlcCampaignItems.Ch9FirstAidMedId, ItemDrops.GenericRuntimeDrops);
        Assert.Equal(ItemDrops.CategoryHealth, ItemDrops.GetCategory(DlcCampaignItems.Ch9FirstAidMedId));
        Assert.Equal(0.05, ItemDrops.GetDefaultGenericDropRatio(DlcCampaignItems.Ch9FirstAidMedId));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void NumaItem013_GatingRespectsBaseGameOnlyAndAllowDlcItems(bool baseGameOnly, bool allowDlcItems) {
        var expected = !baseGameOnly && allowDlcItems;
        using var randomizer = TestGenerator.Create(new RandomizerInput {
            Configuration = RandomizerTest.CreateFeatureTestConfiguration(c => {
                c[DlcContent.BaseGameOnlyConfigKey] = baseGameOnly;
                c[ItemRandomizer.AllowDlcItemsConfigKey] = allowDlcItems;
            }),
        }, "unused");

        var itemRandomizer = randomizer.GetService<ItemRandomizer>();
        var definition = ItemDefinitionRepository.Default.FromId(DlcCampaignItems.Ch9FirstAidMedId)!;

        Assert.Equal(expected, DlcContent.IsRegistryEntrySelectable(randomizer, DlcCampaignItems.Ch9FirstAidMedId));
        Assert.Equal(expected, DlcCampaignItems.IsItemSelectable(randomizer, DlcCampaignItems.Ch9FirstAidMedId));
        Assert.Equal(expected, itemRandomizer.IsItemAllowed(definition));
        Assert.Equal(expected, itemRandomizer.IsGeneralDropAvailable(DlcCampaignItems.Ch9FirstAidMedId));
        Assert.Equal(expected, DlcImports.GetSteps(randomizer).Any(s => s.Name == "DLC campaign items"));

        foreach (var id in ItemDrops.GenericDrops) {
            randomizer.Input.Configuration[$"item-drop-ratio-{ItemDrops.GetConfigId(id)}"] =
                id == DlcCampaignItems.Ch9FirstAidMedId ? 1.0 : 0.0;
        }
        var dropSettings = randomizer.GetService<StaticItemRandomizationService>().RandomItemSettings;
        var bag = itemRandomizer.CreateGeneralItemPool(dropSettings, randomizer.GetRng("numaitem013-gate"));
        Assert.Equal(expected ? DlcCampaignItems.Ch9FirstAidMedId : "Herb", bag.Next());

        var templates = randomizer.GetService<TemplateService>();
        if (expected) {
            var template = templates.GetItemTemplate(DlcCampaignItems.Ch9FirstAidMedId);
            Assert.Equal("ItemTemplate_NumaItem013", template.Name);
            Assert.Equal(DlcCampaignItems.Ch9FirstAidMedId, template.FindComponent<app.Item>()!.ItemDataID);
        } else {
            Assert.ThrowsAny<Exception>(() => templates.GetItemTemplate(DlcCampaignItems.Ch9FirstAidMedId));
        }
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void NumaItem013_ImportAdaptsUserdataRemedyValuesMessagesAndResources() {
        using var state = RandomizerTest.RunState(config => {
            config[DlcContent.BaseGameOnlyConfigKey] = false;
            config[ItemRandomizer.AllowDlcItemsConfigKey] = true;
        });

        var randomizer = state.Randomizer;
        var source = DlcCampaignItems.Sources.Single(x => x.ItemId == DlcCampaignItems.Ch9FirstAidMedId);

        var campaignSettings = randomizer.DeserializeUserFile<app.ItemSettings>(DlcCampaignItemImport.CampaignSettingsPath);
        var itemData = Assert.Single(campaignSettings._Settings, x => x.ItemDataID == DlcCampaignItems.Ch9FirstAidMedId);
        Assert.Equal(ItemCategoryType.Drug, itemData.Category);
        Assert.Equal(ItemSlotSize.Slot1, itemData.SlotSize);
        Assert.Equal(3, itemData.MaxStackNum);
        Assert.True(itemData.CanStoreItembox);
        Assert.Equal(150, itemData.UISetting.IconFrameNo);
        Assert.Equal(ExpectedNameMsgGuid, itemData.NameMsg);
        Assert.Equal(ExpectedManualMsgGuid, itemData.ManualMsg);
        Assert.Equal(source.CampaignPrefab, itemData.ItemPrefab.Path.ToString());
        Assert.True(itemData.ItemPrefab.Standby);
        Assert.Equal(source.CampaignDropPrefab, itemData.DropItemSetting.DropItemPrefab.Path.ToString());
        Assert.True(itemData.DropItemSetting.DropItemPrefab.Standby);

        var uiMessages = randomizer.GetMsgFile(DlcCampaignItemImport.CampaignMessagesPath);
        var nameMsg = uiMessages.FindMessage(ExpectedNameMsgGuid);
        var manualMsg = uiMessages.FindMessage(ExpectedManualMsgGuid);
        Assert.NotNull(nameMsg);
        Assert.NotNull(manualMsg);
        Assert.Equal("First Aid Med", nameMsg!.Values.Single(v => v.Language == LanguageId.English).Text);
        Assert.Contains("Partially restores health.", manualMsg!.Values.Single(v => v.Language == LanguageId.English).Text);

        var itemPrefabPath = DlcCampaignItemImport.PrefabPath(source.CampaignPrefab);
        var itemPfb = randomizer.GetPfbFile(itemPrefabPath);
        var itemScene = itemPfb.ReadScene(randomizer.TypeRepository);
        var itemComponents = itemScene.GetGameObjects().SelectMany(go => go.Components).ToArray();

        var itemComponent = Assert.Single(itemComponents, c => c.Type.Name == "app.Item");
        Assert.Equal(DlcCampaignItems.Ch9FirstAidMedId, itemComponent.Get<string>("ItemDataID"));
        Assert.Equal(1, itemComponent.Get<int>("ItemStackNum"));

        var weaponItem = Assert.Single(itemComponents, c => c.Type.Name == "app.WeaponItem");
        Assert.Equal((int)WeaponID.Remedy, weaponItem.Get<int>("WeaponID"));

        var remedyAppend = Assert.Single(itemComponents, c => c.Type.Name == "app.WeaponRemedyAppend");
        Assert.True(remedyAppend.Get<bool>("Enabled"));
        Assert.Equal(1000f, remedyAppend.Get<float>("RecoveryValue"));
        Assert.DoesNotContain(itemComponents, c => c.Type.Name is "app.CH9WeaponRemedyAppend" or "app.CH8WeaponRemedyAppend");

        foreach (var prefabRef in new[] { source.CampaignDropPrefab, source.CampaignDetailPrefab }) {
            var pfb = randomizer.GetPfbFile(DlcCampaignItemImport.PrefabPath(prefabRef));
            Assert.DoesNotContain(pfb.Resources, r => r.Contains("ch9", StringComparison.OrdinalIgnoreCase)
                || r.Contains("chp9", StringComparison.OrdinalIgnoreCase));
            var scene = pfb.ReadScene(randomizer.TypeRepository);
            var appItem = Assert.Single(scene.GetGameObjects().SelectMany(go => go.Components), c => c.Type.Name == "app.Item");
            Assert.Equal(DlcCampaignItems.Ch9FirstAidMedId, appItem.Get<string>("ItemDataID"));
        }

        var resourceScene = randomizer.GetScnFile(source.ResourceScene.SceneFile()).ReadScene(randomizer.TypeRepository);
        var itemResource = Assert.Single(resourceScene.GetGameObjects().SelectMany(go => go.Components), c => c.Type.Name == "app.ItemResource");
        Assert.Equal(DlcCampaignItems.Ch9FirstAidMedId, itemResource.Get<string>("_ItemDataId"));
        Assert.Equal(source.CampaignDetailPrefab, itemResource.Get<RszResourceNode>("_ResourcePrefab.Path").Value);

        var itemResourcesRoot = randomizer.GetScnFile(DlcCampaignItemImport.ItemResourcesScenePath).ReadScene(randomizer.TypeRepository);
        var folder = Assert.Single(itemResourcesRoot.Children.OfType<RszFolder>(), f => f.Name == DlcCampaignItems.Ch9FirstAidMedId);
        Assert.Equal(source.ResourceScene, folder.Settings.Get<RszResourceNode>("ScenePath").Value);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [Trait("Category", "RequiresPak")]
    public void NumaItem013_GatingExcludesImportAndDropsWhenDisabled(bool baseGameOnly, bool allowDlcItems) {
        using var state = RandomizerTest.RunState(config => {
            config[DlcContent.BaseGameOnlyConfigKey] = baseGameOnly;
            config[ItemRandomizer.AllowDlcItemsConfigKey] = allowDlcItems;
            config["item-drop-ratio-numaitem013"] = 1.0;
        });

        var randomizer = state.Randomizer;
        new ItemDropTableModifier(randomizer).Apply(new RandomizerLogger());

        var campaignSettings = randomizer.DeserializeUserFile<app.ItemSettings>(DlcCampaignItemImport.CampaignSettingsPath);
        Assert.DoesNotContain(campaignSettings._Settings, x => x.ItemDataID == DlcCampaignItems.Ch9FirstAidMedId);
        Assert.DoesNotContain(state.ChangedFiles.Keys, path => path.Contains("/biorand/dlcitems/", StringComparison.OrdinalIgnoreCase));

        var dropTable = randomizer.DeserializeUserFile<app.ReliefItemTable>(RandomizerTestPaths.Chapter4DropTablePath);
        Assert.DoesNotContain(dropTable.DataList, d => d.ItemID == DlcCampaignItems.Ch9FirstAidMedId);
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void NumaItem013_PlacementInCampaignScenesAndDropTablesWhenEnabled() {
        using var state = RandomizerTest.RunState(config => {
            config[DlcContent.BaseGameOnlyConfigKey] = false;
            config[ItemRandomizer.AllowDlcItemsConfigKey] = true;
            config[ItemModifier.RandomItemsConfigKey] = true;
            foreach (var id in ItemDrops.GenericDrops) {
                config[$"item-drop-ratio-{ItemDrops.GetConfigId(id)}"] =
                    id == DlcCampaignItems.Ch9FirstAidMedId ? 1.0 : 0.0;
            }
        });

        var randomizer = state.Randomizer;
        new ItemDropTableModifier(randomizer).Apply(new RandomizerLogger());

        var dropTable = randomizer.DeserializeUserFile<app.ReliefItemTable>(RandomizerTestPaths.Chapter4DropTablePath);
        var drop = Assert.Single(dropTable.DataList, d => d.ItemID == DlcCampaignItems.Ch9FirstAidMedId);
        Assert.Equal((100u, 100u, 100u), (drop.EasyDropRate, drop.NormalDropRate, drop.HardDropRate));
        Assert.Equal((1u, 1u, 1u), (drop.ReliefNum, drop.NormalDropNum, drop.ReliefDropNum));

        var placedCount = state.ChangedFiles.Keys
            .Where(path => path.EndsWith(".scn.20", StringComparison.OrdinalIgnoreCase)
                && !path.Contains("/biorand/dlcitems/", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(path, DlcCampaignItemImport.ItemResourcesScenePath, StringComparison.OrdinalIgnoreCase))
            .Sum(path => state.ReadAfterScene(path)
                .GetGameObjects()
                .Select(go => go.FindComponent<app.Item>())
                .Count(item => item != null && item.ItemDataID == DlcCampaignItems.Ch9FirstAidMedId));
        Assert.True(placedCount > 0, "Expected NumaItem013 to be placed in at least one campaign scene.");
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void NumaItem013_SeedDeterminismProducesIdenticalOutput() {
        static void Configure(RandomizerConfiguration config) {
            config[DlcContent.BaseGameOnlyConfigKey] = false;
            config[ItemRandomizer.AllowDlcItemsConfigKey] = true;
            config[ItemModifier.RandomItemsConfigKey] = true;
            config["item-drop-ratio-numaitem013"] = 0.5;
        }

        using var first = RandomizerTest.RunState(Configure, seed: 35825);
        using var second = RandomizerTest.RunState(Configure, seed: 35825);

        var source = DlcCampaignItems.Sources.Single(x => x.ItemId == DlcCampaignItems.Ch9FirstAidMedId);
        string[] pathsToVerify = [
            DlcCampaignItemImport.CampaignSettingsPath,
            DlcCampaignItemImport.CampaignMessagesPath,
            DlcCampaignItemImport.ItemResourcesScenePath,
            DlcCampaignItemImport.PrefabPath(source.CampaignPrefab),
            DlcCampaignItemImport.PrefabPath(source.CampaignDropPrefab),
            DlcCampaignItemImport.PrefabPath(source.CampaignDetailPrefab),
            source.ResourceScene.SceneFile(),
        ];

        foreach (var path in pathsToVerify) {
            Assert.Equal(first.ReadAfterBytes(path), second.ReadAfterBytes(path));
        }

        Assert.Equal(
            first.ChangedFiles.Keys.Order(StringComparer.Ordinal),
            second.ChangedFiles.Keys.Order(StringComparer.Ordinal));
    }
}
