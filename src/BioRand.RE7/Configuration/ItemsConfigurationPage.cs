using BioRand.RE7.Modifiers;
using BioRand.RE7.Services;
using IntelOrca.Biohazard.BioRand;
using static IntelOrca.Biohazard.BioRand.RandomizerConfigurationDefinition;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Configuration;

internal static class ItemsConfigurationPage {
    private static readonly ItemDefinitionRepository ItemDefinitions = ItemDefinitionRepository.Default;

    public static void AddTo(RandomizerConfigurationDefinition configDefinition) {
        var genericItemDrops =
            ItemDrops.GenericDrops.OrderBy(drop => ItemDefinitions.FromId(drop.ToString())!.CategoryType);

        var page = configDefinition.CreatePage("Items");
        var group = page.CreateGroup("Item Randomization");

        group.Items.Add(new GroupItem(){
            Id = ItemModifier.RandomItemsConfigKey,
            Label = "Randomize Items",
            Description =
                "Randomize most static item pickups. Key items, model shotguns, and other unsafe placements are excluded.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = KeyItemLocationModifier.ConfigKey,
            Label = "Randomize Key Item Locations",
            Description = "Place supported key items in route-safe normal item locations.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = ItemModifier.ReplaceMadhouseTapesConfigKey,
            Label = "Include Madhouse Cassette Tapes",
            Description = "Allow Madhouse cassette-tape pickups to be replaced during item randomization.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = ItemModifier.ReplaceWeaponsConfigKey,
            Label = "Include Placed Weapons",
            Description =
                "Allow placed weapons, such as the garage G17, to be replaced. Some weapons may then be unavailable in a seed.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = BirdCageModifier.RandomMagnumConfigKey,
            Label = "Randomize Bird Cage 44 MAG",
            Description = "Replace the bird-cage 44 MAG with an appropriate guaranteed reward.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = BirdCageModifier.RandomDrugsAndPowerCoinsConfigKey,
            Label = "Randomize Bird Cage Drugs and Coins",
            Description =
                "Replace bird-cage steroids, stabilizers, and coins with appropriate guaranteed rewards.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = ItemModifier.PreserveItemModelsConfigKey,
            Label = "Preserve In-World Item Models",
            Description = "Keep each pickup's original in-world model even when its item behavior is randomized.",
            Type = "switch",
            Default = false,
        });

        group = page.CreateGroup("Drop Settings");

        group.Items.Add(new GroupItem(){
            Id = ItemRandomizer.RespectDifficultyConfigKey,
            Label = "Scale Ammo Quantities by Difficulty",
            Description = "Drop more ammo on Easy/Normal and less on Madhouse. Disable to use one quantity on every difficulty.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = ItemDropTableModifier.AmmoOnlyAvailableWeaponsConfigKey,
            Label = "Only Drop Ammo for Available Weapons",
            Description = "Only drop ammo for weapons that are available before or in the chapter with the drop. " +
                          "This currently applies to item crates; static ammo replacements remain unrestricted.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = ItemDropTableModifier.AmmoMinConfigKey,
            Label = "Min. Ammo Quantity",
            Description = "The minimum percentage of an ammo stack to drop.",
            Type = "percent",
            Min = 0.1,
            Max = 1,
            Step = 0.1,
            Default = 0.1
        });

        group.Items.Add(new GroupItem(){
            Id = ItemDropTableModifier.AmmoMaxConfigKey,
            Label = "Max. Ammo Quantity",
            Description = "The maximum percentage of an ammo stack to drop.",
            Type = "percent",
            Min = 0.1,
            Max = 10,
            Step = 0.1,
            Default = 0.4
        });

        group = page.CreateGroup("Additional Items");
        group.Items.Add(new GroupItem(){
            Id = ExtraPlacementModifier.AdditionalItemsConfigKey,
            Label = "Add Extra Items",
            Description = "Spawn randomized items at additional preselected locations.",
            Type = "switch",
            Default = true,
        });

        group.Items.Add(new GroupItem(){
            Id = ExtraPlacementModifier.PreferHealingConfigKey,
            Label = "Prefer Healing Items and Stat Upgrades",
            Description = "Give extra placements more herbs, first aid medicine, steroids, and stabilizers.",
            Type = "switch",
            Default = false,
        });

        group.Items.Add(new GroupItem(){
            Id = ExtraPlacementModifier.AdditionalWoodenCratesConfigKey,
            Label = "Add Wooden Item Crates",
            Description = "Spawn wooden crates containing randomized items at additional locations.",
            Type = "switch",
            Default = true,
        });

        group.Items.Add(new GroupItem(){
            Id = ExtraPlacementModifier.AllowFakeCratesConfigKey,
            Label = "Allow Unmarked Explosive Crates",
            Description =
                "Some added crates become explosive traps like those in Ethan Must Die and End of Zoe. " +
                "They are not identified by a different model or ticking sound.",
            Type = "switch",
            Default = true,
        });

        group.Items.Add(new GroupItem(){
            Id = ExtraPlacementModifier.FakeCratesPctMinConfigKey,
            Label = "Min. Fake Crate Probability",
            Description = "Minimum chance that an added wooden crate becomes an explosive trap.",
            Type = "percent",
            Min = 0.1,
            Max = 1,
            Step = 0.1,
            Default = 0.3
        });

        group.Items.Add(new GroupItem(){
            Id = ExtraPlacementModifier.FakeCratesPctMaxConfigKey,
            Label = "Max. Fake Crate Probability",
            Description = "Maximum chance that an added wooden crate becomes an explosive trap.",
            Type = "percent",
            Min = 0.1,
            Max = 1,
            Step = 0.1,
            Default = 0.5
        });

        group = page.CreateGroup("Item Drop Weights");
        foreach (var drop in genericItemDrops) {
            var category = ItemDrops.GetCategory(drop);
            var (bgColor, textColor) = ItemDrops.GetColor(category);
            group.Items.Add(new GroupItem(){
                Id = $"item-drop-ratio-{ItemDrops.GetConfigId(drop)}",
                Label = ItemDefinitions.FromId(drop)!.Name,
                Description = "Relative drop weight. Set to 0 to exclude this item from randomized item drops."
                    + (DlcContent.IsDlcItem(drop) ? " Ignored while Base Game Only is enabled." : "")
                    + (DlcCampaignItems.Contains(drop) ? " Requires Allow DLC Items." : "")
                    + (DlcCampaignWeapons.Contains(drop) ? " Requires both DLC campaign weapons and Allow DLC Items." : ""),
                Category = new GroupItemCategory(){
                    Label = category,
                    BackgroundColor = bgColor,
                    TextColor = textColor,
                },
                Type = "range",
                Min = 0,
                Max = 1,
                Step = 0.01,
                Default = ItemDrops.GetDefaultGenericDropRatio(drop)
            });
        }

        group = page.CreateGroup("Valuable Drops");
        group.Advanced = true;
        foreach (var drop in ItemDrops.HighValueDrops) {
            group.Items.Add(Re7RandomizerConfigurationDefinition.CreateValuableDropSwitch(
                "item-drop",
                drop,
                defaultValue: ItemDrops.GetEnabledValuableDrops().Contains(drop)));
        }
    }
}
