using BioRand.RE7.Modifiers;
using IntelOrca.Biohazard.BioRand;
using static IntelOrca.Biohazard.BioRand.RandomizerConfigurationDefinition;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Configuration;

internal static class InventoryConfigurationPage {
    private static readonly ItemDefinitionRepository ItemDefinitions = ItemDefinitionRepository.Default;

    public static void AddTo(RandomizerConfigurationDefinition configDefinition) {
        var page = configDefinition.CreatePage("Inventory");

        var group = page.CreateGroup("Starting Weapons");
        group.Items.Add(new GroupItem(){
            Id = StartingInventoryModifier.RandomEthanConfigKey,
            Label = "Ethan: Random Starting Weapons",
            Description = "Give Ethan one random gun and one random bladed weapon at the start.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = StartingInventoryModifier.RandomMiaConfigKey,
            Label = "Mia: Random Starting Weapons",
            Description = "Give Mia one random gun and one random bladed weapon at the start.",
            Type = "switch",
            Default = true
        });

        foreach (var (character, configKey) in new[]{
                     ("Ethan", StartingInventoryModifier.AdditionalGunEthanConfigKey),
                     ("Mia", StartingInventoryModifier.AdditionalGunMiaConfigKey)
                 }) {
            group.Items.Add(new GroupItem(){
                Id = configKey,
                Label = $"{character}: Additional Random Gun",
                Description = $"Add one extra gun from {character}'s allowed gun categories, preferring a gun not already in the inventory. " +
                              "Works independently of Random Starting Weapons. Requires at least one allowed gun category.",
                Type = "switch",
                Default = false
            });
        }

        group.Items.Add(new GroupItem(){
            Id = StartingInventoryModifier.GiveAmmoConfigKey,
            Label = "Provide Starter Ammo",
            Description = "Provide an appropriate starter ammo loadout for each selected starting gun, including the additional gun.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = StartingInventoryModifier.RandomVhsConfigKey,
            Label = "Randomize VHS Inventories",
            Description = "Apply starting-inventory randomization to supported Clancy and Mia VHS sections.",
            Type = "switch",
            Default = true
        });

        group = page.CreateGroup("Starting Skills and Inventory Size");

        group.Items.Add(new GroupItem(){
            Id = StartingInventoryModifier.RandomSkillsEthanConfigKey,
            Label = "Ethan: Random Starting Skill",
            Description =
                "Give Ethan a random level-one passive skill from Jack's 55th Birthday. Requires RE Framework and Base Game Only disabled.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = StartingInventoryModifier.RandomSkillsMiaConfigKey,
            Label = "Mia: Random Starting Skill",
            Description =
                "Give Mia a random level-one passive skill from Jack's 55th Birthday. Requires RE Framework and Base Game Only disabled.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = InventorySizeModifier.EthanConfigKey,
            Label = "Ethan: Inventory Size",
            Description =
                "Set Ethan's inventory capacity.",
            Type = "dropdown",
            Options = ["12", "16", "20"],
            Default = "12"
        });

        group.Items.Add(new GroupItem(){
            Id = InventorySizeModifier.MiaConfigKey,
            Label = "Mia: Inventory Size",
            Description =
                "Set Mia's inventory capacity.",
            Type = "dropdown",
            Options = ["12", "16", "20"],
            Default = "12"
        });

        var categories = Enum.GetValues<StartingWeaponCategory>();
        foreach (var character in new[]{ "Ethan", "Mia" }) {
            group = page.CreateGroup($"{character}: Allowed Weapon Categories");
            foreach (var category in categories) {
                group.Items.Add(new GroupItem(){
                    Id = $"inventory-weapon-{category.ToString().ToLowerInvariant()}-{character.ToLowerInvariant()}",
                    Description = (category == StartingWeaponCategory.Bladed ? "Knives and Axe" : null),
                    Label = category.GetLabel(),
                    Type = "switch",
                    Default = category is StartingWeaponCategory.Bladed or StartingWeaponCategory.Handgun
                });
            }
        }

        group = page.CreateGroup("Crafting");
        group.Warning = "Adding recipes requires RE Framework to expand the crafting menu from 8 to 20 slots.";
        group.Items.Add(new GroupItem(){
            Id = RecipeModifier.AddNewRecipesConfigKey,
            Label = "Add Random Recipes",
            Description = "Add randomized recipes alongside the original recipe data.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = RecipeModifier.RandomizationModeConfigKey,
            Label = "Recipe Mode",
            Description = "Controls how ingredients and results are selected.\n" +
                          "Easy: Useful recipes only.\n" +
                          "Balanced: Ingredients and results stay within compatible item categories.\n" +
                          "Chaos: Recipes tend to require more resources for smaller results.\n" +
                          "Crazy: Deliberately nonsensical recipes.\n" +
                          "No crafting: Disables every crafting recipe.",
            Type = "dropdown",
            Options = ["Easy", "Balanced", "Chaos", "Crazy", "No crafting"],
            Default = "Balanced"
        });

        group.Items.Add(new GroupItem(){
            Id = UvarDefaultsModifier.UnlockCraftingFromStartConfigKey,
            Label = "Unlock Crafting from the Start",
            Description = "Make the combine menu available immediately in a new game.",
            Type = "switch",
            Default = true
        });

        group = page.CreateGroup("Recipe Generation");

        group.Items.Add(new GroupItem(){
            Id = RecipeModifier.AllowStabilizersAndSteroidsConfigKey,
            Label = "Allow Stat Upgrades as Results",
            Description = "Allow randomized recipes to produce stabilizers or steroids.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = RecipeModifier.RandomItemQuantitiesConfigKey,
            Label = "Randomize Item Quantities",
            Description = "Randomize ingredient and result quantities.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = RecipeModifier.CountMinConfigKey,
            Label = "Min. Item Quantity Multiplier",
            Description = "Minimum quantity multiplier when Randomize Item Quantities is enabled. " +
                          "Every ingredient still requires at least one item.",
            Type = "range",
            Min = 0.5,
            Max = 3,
            Step = 0.1,
            Default = 1
        });

        group.Items.Add(new GroupItem(){
            Id = RecipeModifier.CountMaxConfigKey,
            Label = "Max. Item Quantity Multiplier",
            Description = "Maximum quantity multiplier when Randomize Item Quantities is enabled.",
            Type = "range",
            Min = 1,
            Max = 3,
            Step = 0.1,
            Default = 2
        });

        group.Items.Add(new GroupItem(){
            Id = RecipeModifier.NewMinConfigKey,
            Label = "Min. Number of New Recipes",
            Description = "Minimum number of recipes to add when Add Random Recipes is enabled.",
            Type = "range",
            Min = 1,
            Max = RecipeModifier.MaxRecipeCount,
            Step = 1,
            Default = 4
        });

        group.Items.Add(new GroupItem(){
            Id = RecipeModifier.NewMaxConfigKey,
            Label = "Max. Number of New Recipes",
            Description = "Maximum number of recipes to add when Add Random Recipes is enabled.",
            Type = "range",
            Min = 1,
            Max = RecipeModifier.MaxRecipeCount,
            Step = 1,
            Default = 12
        });

        group = page.CreateGroup("Stack Limits");
        group.Advanced = true;

        var items = from item in ItemDefinitions.Items
            where item.IsStackLimitConfigurable
            select (item.StackLimitConfigId, item.Name, item.MaxStack);

        foreach ((string id, string? name, int maxStack) in items) {
            group.Items.Add(new GroupItem(){
                Id = id,
                Label = name ?? id,
                Type = "range",
                Min = 0,
                Max = 999,
                Step = 1,
                Default = maxStack
            });
        }
    }
}
