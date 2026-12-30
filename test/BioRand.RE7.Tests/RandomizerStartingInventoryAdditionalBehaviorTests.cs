using BioRand.RE7.Metadata;
using BioRand.RE7.Modifiers;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Rsz;

namespace BioRand.RE7.Tests;

[Trait("Category", "RequiresPak")]
public class RandomizerStartingInventoryAdditionalBehaviorTests {
    [Theory]
    [InlineData("Main House")]
    [InlineData("Normal")]
    public void MainHouseStart_InitializesConfiguredLoadoutOnce(string start) {
        using var result = RandomizerTest.RunState(config => {
            config["start-chapter"] = start;
            config["random-starting-inventory-ethan"] = true;
            config["random-starting-inventory-give-ammo"] = true;
            config["random-starting-inventory-skills-ethan"] = true;
            config["random-starting-inventory-additional-gun-ethan"] = true;
            foreach (var category in Enum.GetValues<StartingWeaponCategory>()) {
                config[$"inventory-weapon-{category.ToString().ToLowerInvariant()}-ethan"] = false;
            }
            config["inventory-weapon-handgun-ethan"] = true;
        });

        var inventory = result.ReadAfterUserFile<app.AddItemListData>(RandomizerTestPaths.EthanInventoryPath)._AddItems;
        Assert.True(inventory.Count(item => item.ItemDataID.StartsWith("Handgun_")) >= 2);
        Assert.Contains(inventory, item => item.ItemDataID == "HandgunBullet");
        Assert.Contains(inventory, item => item.ItemDataID == "RemedyM");
        Assert.Contains(inventory, item => item.ItemDataID == "RemedyL");
        Assert.Contains(inventory, item => item.ItemDataID.StartsWith("skl"));

        var before = result.ReadBeforeScene(StartingInventoryModifier.MainHouseStartScene)
            .FindGameObject(go => go.Name == StartingInventoryModifier.MainHouseStartObject)!;
        var after = result.ReadAfterScene(StartingInventoryModifier.MainHouseStartScene)
            .FindGameObject(go => go.Name == StartingInventoryModifier.MainHouseStartObject)!;
        var beforeActions = new List<RszObjectNode>();
        var afterActions = new List<RszObjectNode>();
        before.Visit(node => { if (node is RszObjectNode obj) beforeActions.Add(obj); });
        after.Visit(node => { if (node is RszObjectNode obj) afterActions.Add(obj); });
        var transfer = Assert.Single(beforeActions, obj => obj.Type.Name == "app.fsm.CopySaveItem2ItemBox");
        Assert.Contains(afterActions, obj => obj.Type.Name == "app.ForceFsmSave");
        if (start == "Main House") {
            Assert.DoesNotContain(afterActions, obj => obj.Type.Name == "app.fsm.CopySaveItem2ItemBox");
            var add = Assert.Single(afterActions, obj => obj.Type.Name == "app.AddItem");
            Assert.Equal(transfer.Get<uint>("v2_UID"), add.Get<uint>("v2_UID"));
            Assert.Contains("Ch1_StartInventory.user", add["Inventory"].ToString());
        } else {
            Assert.DoesNotContain(afterActions, obj => obj.Type.Name == "app.AddItem");
            Assert.Single(afterActions, obj => obj.Type.Name == "app.fsm.CopySaveItem2ItemBox");
        }
    }

    [Fact]
    public void StartingInventory_VhsEnabled_RandomizesVhsInventories() {
        using var result = RandomizerTest.RunState(config => {
            config["random-starting-inventory-ethan"] = true;
            config["random-starting-inventory-mia"] = false;
            config["random-starting-inventory-vhs"] = true;
            foreach (var category in Enum.GetValues<StartingWeaponCategory>()) {
                config[$"inventory-weapon-{category.ToString().ToLowerInvariant()}-ethan"] = false;
            }
            config["inventory-weapon-handgun-ethan"] = true;
            config["random-starting-inventory-give-ammo"] = false;
        });

        var beforeClancy = result.ReadBeforeUserFile<app.AddItemListData>(RandomizerTestPaths.ClancyInventoryPath)._AddItems;
        var afterClancy = result.ReadAfterUserFile<app.AddItemListData>(RandomizerTestPaths.ClancyInventoryPath)._AddItems;
        var beforeMiaVhs = result.ReadBeforeUserFile<app.AddItemListData>(RandomizerTestPaths.MiaVhsInventoryPath)._AddItems;
        var afterMiaVhs = result.ReadAfterUserFile<app.AddItemListData>(RandomizerTestPaths.MiaVhsInventoryPath)._AddItems;

        Assert.True(result.WasFileModified(RandomizerTestPaths.ClancyInventoryPath));
        Assert.False(result.WasFileModified(RandomizerTestPaths.MiaVhsInventoryPath));
        Assert.True(afterClancy.Count > beforeClancy.Count);
        Assert.Equal(beforeMiaVhs.Count, afterMiaVhs.Count);
    }
}
