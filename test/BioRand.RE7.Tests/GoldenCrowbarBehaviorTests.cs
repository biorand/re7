using BioRand.RE7.Services;
using BioRand.RE7.Tests.TestInfrastructure;
using Enums.app;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Messages;
using IntelOrca.Biohazard.REE.Rsz;
using System.Buffers.Binary;
using System.Text;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public class GoldenCrowbarImportTests {
    private static readonly Guid NameMsg = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ManualMsg = new("22222222-2222-2222-2222-222222222222");

    [Fact]
    public void Import_RegistersTheUsableEntryItsMessagesAndItsDlcFiles() {
        var root = WriteGameFolder();
        try {
            using var generator = TestGenerator.Create(
                new RandomizerInput { Seed = 1, Configuration = new RandomizerConfiguration() }, root);

            new GoldenCrowbarInventoryImport(generator).Apply();

            var settings = generator.DeserializeUserFile<app.ItemSettings>(
                GoldenCrowbarInventoryImport.CampaignSettingsPath)._Settings;
            Assert.Equal(["Knife", "GoldenBar"], settings.Select(item => item.ItemDataID));
            var gold = settings[1];
            Assert.Equal(Enums.app.Item.ItemCategoryType.Weapon, gold.Category);
            Assert.True(gold.CanStoreItembox);

            var output = generator.GetOutputFilesSnapshot();
            foreach (var path in GoldenCrowbarInventoryImport.DlcDependencies)
                Assert.Equal(Encoding.UTF8.GetBytes(path), output[path]);

            var messages = generator.GetMsgFile(GoldenCrowbarInventoryImport.ItemMessagePath);
            Assert.Equal("Golden Crowbar", messages.GetString(gold.NameMsg, LanguageId.English));
            Assert.Equal("It may burst into flames.", messages.GetString(gold.ManualMsg, LanguageId.English));
            Assert.Equal("Golden Crowbar", messages.GetString(gold.NameMsg, LanguageId.French));
        }
        finally {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string WriteGameFolder() {
        var root = Directory.CreateTempSubdirectory("biorand-re7-crowbar-").FullName;
        using var writer = TestGenerator.CreateWithoutGame(new RandomizerConfiguration());
        writer.SetFile(GoldenCrowbarInventoryImport.CampaignSettingsPath, EmptyItemSettings());
        writer.SetFile(GoldenCrowbarInventoryImport.BirthdaySettingsPath, EmptyItemSettings());
        writer.SerializeUserFile(GoldenCrowbarInventoryImport.CampaignSettingsPath,
            new app.ItemSettings { _Settings = [Item("Knife")] });
        var goldenBar = Item("GoldenBar");
        goldenBar.NameMsg = NameMsg;
        goldenBar.ManualMsg = ManualMsg;
        goldenBar.CanStoreItembox = true;
        writer.SerializeUserFile(GoldenCrowbarInventoryImport.BirthdaySettingsPath,
            new app.ItemSettings { _Settings = [Item("GoldenBarNo"), goldenBar] });

        var campaign = new MsgFile.Builder();
        campaign.Languages.AddRange([LanguageId.English, LanguageId.French]);
        var birthday = new MsgFile.Builder();
        birthday.Languages.Add(LanguageId.English);
        birthday.Messages.Add(Message(NameMsg, "Item_GoldenBar_Name", "Golden Crowbar"));
        birthday.Messages.Add(Message(ManualMsg, "Item_GoldenBar_Manual", "It may burst into flames."));
        writer.SetFile(GoldenCrowbarInventoryImport.ItemMessagePath, campaign.Build().Data.ToArray());
        writer.SetFile(GoldenCrowbarInventoryImport.BirthdayMessagePath, birthday.Build().Data.ToArray());
        foreach (var path in GoldenCrowbarInventoryImport.DlcDependencies)
            writer.SetFile(path, Encoding.UTF8.GetBytes(path));

        foreach (var (path, data) in writer.GetOutputFilesSnapshot()) {
            var fullPath = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllBytes(fullPath, data);
        }

        return root;
    }

    private static byte[] EmptyItemSettings() {
        const int headerSize = 0x30;
        var repository = EmbeddedData.RszTypeRepository;
        var rsz = new RszFile.Builder(repository, 16) { Objects = [repository.Create("app.ItemSettings")] }.Build();
        var bytes = new byte[headerSize + rsz.Data.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 0x525355);
        foreach (var offset in new[] { 0x10, 0x18, 0x20 })
            BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(offset), headerSize);
        rsz.Data.CopyTo(bytes.AsMemory(headerSize));
        return bytes;
    }

    private static app.ItemData Item(string id) {
        var item = RszSerializer.Deserialize<app.ItemData>(EmbeddedData.RszTypeRepository.Create("app.ItemData"))!;
        item.ItemDataID = id;
        item.Category = Enums.app.Item.ItemCategoryType.Weapon;
        return item;
    }

    private static Msg Message(Guid guid, string name, string english) {
        var message = new Msg { Guid = guid, Name = name };
        message.Values.Add(new MsgValue(LanguageId.English, english));
        return message;
    }
}

[Trait("Category", "RequiresPak")]
public class GoldenCrowbarBehaviorTests {
    private const string InventoryPrefab = "natives/stm/prefab/weapon/wp1370_goldenbar/item/wp1370_goldenbar_item.pfb.17";
    private static readonly string ResourceSettings = GoldenCrowbarInventoryImport.CampaignSettingsPath;

    [Fact]
    public void GoldenCrowbar_HasCampaignInventoryDefinitionMessagesAndDlcDependencies() {
        using var result = RandomizerTest.RunState();
        var before = result.ReadBeforeUserFile<app.ItemSettings>(ResourceSettings)._Settings;
        var after = result.ReadAfterUserFile<app.ItemSettings>(ResourceSettings)._Settings;
        Assert.DoesNotContain(before, item => item.ItemDataID == "GoldenBar");
        var gold = Assert.Single(after, item => item.ItemDataID == "GoldenBar");
        Assert.DoesNotContain(after, item => item.ItemDataID == "GoldenBarNo");
        Assert.Equal(before.Count + 1 + DlcCampaignItems.GetSelectableSources(result.Randomizer).Length, after.Count);
        Assert.Equal(Enums.app.Item.ItemCategoryType.Weapon, gold.Category);
        Assert.Equal("Prefab/Weapon/wp1370_GoldenBar/Item/wp1370_GoldenBar_Item.pfb", gold.ItemPrefab.Path.ToString());
        Assert.True(gold.CanStoreItembox);

        foreach (var path in GoldenCrowbarInventoryImport.DlcDependencies) {
            Assert.True(result.WasFileModified(path), $"DLC dependency must be shipped: {path}");
            Assert.Equal(result.ReadBeforeBytes(path), result.ReadAfterBytes(path));
        }

        var prefab = result.ReadAfterPfb(InventoryPrefab);
        var item = prefab.GetGameObjects().Single(go => go.FindComponent<app.Item>() != null);
        Assert.Equal("GoldenBar", item.FindComponent<app.Item>()!.ItemDataID);
        Assert.Equal(WeaponID.GoldenBar, item.FindComponent<app.Weapon>()!.WeaponID);
        var messages = result.ReadAfterMsgFile(RandomizerTestPaths.UiItemMessagePath);
        Assert.Equal("Golden Crowbar", messages.GetString(gold.NameMsg, LanguageId.English));
        Assert.Contains("burst into flames", messages.GetString(gold.ManualMsg, LanguageId.English));
        Assert.Equal(messages.ToBuilder().Languages, messages.FindMessage(gold.NameMsg)!.Values.Select(value => value.Language));
    }

    [Theory]
    [InlineData("Normal")]
    [InlineData("Main House")]
    public void GoldenCrowbar_DebugStartingInventoryResolvesToRegisteredWeapon(string chapter) {
        using var result = RandomizerTest.RunState(config => {
            config["start-chapter"] = chapter;
            config["tags"] = "re7:debugger";
            config["random-starting-inventory-ethan"] = true;
        }, prepareRandomizer: randomizer => randomizer.GetService<DynamicData>().SetData(
            DynamicDataName.DebugStartItems, Encoding.UTF8.GetBytes("ItemId,Quantity\nGoldenBar,1\n")));
        var inventory = result.ReadAfterUserFile<app.AddItemListData>(RandomizerTestPaths.EthanInventoryPath)._AddItems;
        Assert.Single(inventory, item => item.ItemDataID == "GoldenBar" && item.Num == 1);
        Assert.Single(result.ReadAfterUserFile<app.ItemSettings>(ResourceSettings)._Settings,
            item => item.ItemDataID == "GoldenBar");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GoldenCrowbar_BirdCageRewardHasRegisteredItemAndRequestedModel(bool preserveModels) {
        const string scenePath = "natives/stm/leveldesign/itemset/chapter3/mainhouse_hall/hard.scn.20";
        using var result = RandomizerTest.RunState(config => {
            config["random-bird-cage-drugs-coins"] = true;
            config["preserve-item-models"] = preserveModels;
        }, prepareRandomizer: randomizer => randomizer.GetService<DynamicData>().SetData(DynamicDataName.BirdCages,
            Encoding.UTF8.GetBytes("Enabled,ItemId,MinAmount,MaxAmount,CoinsMin,CoinsMax,InputItemIds\ntrue,GoldenBar,1,1,3,3,Coin CoinOld\n")));
        var before = result.ReadBeforeScene(scenePath);
        var after = result.ReadAfterScene(scenePath);
        var rewards = RandomizerTestHelpers.GetBirdCageStates(after).Where(cage => cage.ItemId == "GoldenBar").ToArray();
        Assert.NotEmpty(rewards);
        Assert.Single(result.ReadAfterUserFile<app.ItemSettings>(ResourceSettings)._Settings,
            item => item.ItemDataID == "GoldenBar");
        foreach (var reward in rewards) {
            Assert.Equal(1, reward.ItemCount);
            Assert.Equal(3, reward.CoinCount);
            var mesh = GetRewardMesh(after, reward.ContainerGuid);
            var beforeMesh = GetRewardMesh(before, reward.ContainerGuid);
            Assert.Equal(preserveModels ? ((RszResourceNode)beforeMesh["Mesh"]).Value : GoldenCrowbarInventoryImport.MeshPath,
                ((RszResourceNode)mesh["Mesh"]).Value);
            Assert.Equal(preserveModels ? ((RszResourceNode)beforeMesh["Material"]).Value : GoldenCrowbarInventoryImport.MaterialPath,
                ((RszResourceNode)mesh["Material"]).Value);
        }
    }

    private static RszObjectNode GetRewardMesh(RszScene scene, Guid containerGuid)
        => scene.FindGameObject(containerGuid)!.Children.Single(go => go.FindComponent<app.Item>() != null)
            .FindComponent("via.render.Mesh")!;
}
