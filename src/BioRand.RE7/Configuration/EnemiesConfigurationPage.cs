using BioRand.RE7.Modifiers;
using IntelOrca.Biohazard.BioRand;
using static IntelOrca.Biohazard.BioRand.RandomizerConfigurationDefinition;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using BioRand.RE7.Services;

namespace BioRand.RE7.Configuration;

internal static class EnemiesConfigurationPage {
    private static readonly ItemDefinitionRepository ItemDefinitions = ItemDefinitionRepository.Default;

    private sealed record DropChanceRow(string ConfigId, string Label, EnemyCategory Category);

    private static IEnumerable<DropChanceRow> GetDropChanceRows()
        => EnemyDefinitions.Instance.All
            .Where(enemy => enemy is not EvelineGrandmother and not MoldedBlade)
            .Select(enemy => new DropChanceRow(enemy.Id, GetEnemyDropProbabilityLabel(enemy), enemy.Category))
            .Concat(DlcEnemies.DropChanceGroups.Select(group => new DropChanceRow(
                group[0].Id,
                string.Join(" / ", group.Select(enemy => enemy.Name)),
                group[0].Category)))
            .OrderBy(row => row.Label);

    private static string GetEnemyDropProbabilityLabel(IEnemyDefinition enemy)
        => enemy is Molded
            ? "Molded (Normal / Blade)"
            : enemy.Name;

    private static string GetPoolWeightDescription(IEnemyDefinition enemy) {
        if (enemy is DlcEnemyDefinition)
            return "Relative selection weight. Set to 0 to exclude this enemy. Only applies with Experimental DLC Campaign Enemies.";

        return (enemy.EnemyId == EnemyID.Em2000
                ? "Relative selection weight. Set to 0 to exclude it. Only applies to extra enemy placements."
                : "Relative selection weight. Set to 0 to exclude this enemy from randomization.")
            + (enemy.Dlc != null ? " Requires Base Game Only disabled (Nightmare DLC variant)." : "");
    }

    public static void AddTo(RandomizerConfigurationDefinition configDefinition) {
        var allEnemies = EnemyDefinitions.Instance.Randomizable
            .Concat<IEnemyDefinition>(DlcEnemies.Selectable)
            .OrderBy(enemy => enemy.Name);
        var speedConfigurableEnemies = EnemyDefinitions.Instance.All
            .Where(enemy => enemy.SupportsSpeedRandomization).OrderBy(enemy => enemy.Name);

        var page = configDefinition.CreatePage("Enemies");
        var group = page.CreateGroup("Randomization");

        group.Items.Add(new GroupItem(){
            Id = EnemyModifier.RandomEnemiesConfigKey,
            Label = "Randomize Enemies",
            Description = "Replace supported enemies with enemies selected from the configured pool.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = EnemyModifier.ExtraEnemyAmountConfigKey,
            Label = "Extra Enemy Placements",
            Description =
                "Select this percentage of configured extra spawn locations, including some peaceful areas and boss arenas.",
            Type = "percent",
            Min = 0,
            Max = 1,
            Step = 0.01,
            Default = 0.25
        });

        group.Items.Add(new GroupItem(){
            Id = DlcEnemies.ConfigKey,
            Label = "Experimental DLC Campaign Enemies",
            Description = "Let Not a Hero and End of Zoe enemies replace campaign Molded, for Ethan, Mia and Clancy. " +
                "They only take ordinary Molded slots, never bosses or scripted encounters. Experimental: requires RE Framework, " +
                "Base Game Only disabled, the Not a Hero and End of Zoe DLC, and a baseline built by setup from an installation with that DLC.",
            Type = "switch",
            Default = false
        });

        group = page.CreateGroup("Population");
        group.Items.Add(new GroupItem(){
            Id = EnemyMultiplierModifier.EnemyMultiplierConfigKey,
            Label = "Enemy Multiplier",
            Description =
                "Scale the number of existing enemies. Values below 1 remove enemies; values above 1 duplicate them. " +
                "High values may cause stability or performance problems.",
            Type = "range",
            Min = 0.25,
            Max = 5,
            Step = 0.05,
            Default = 1
        });

        var enemyCount = allEnemies.Count();
        group.Items.Add(new GroupItem(){
            Id = EnemyModifier.EnemyVarietyConfigKey,
            Label = "Max. Enemy Types per Area",
            Description = "Limit how many different enemy types may be selected for one area.",
            Type = "range",
            Min = 1,
            Max = enemyCount,
            Step = 1,
            Default = enemyCount,
        });

        group.Items.Add(new GroupItem(){
            Id = EnemyModifier.EnemyPackMaxSizeConfigKey,
            Label = "Max. Enemy Pack Size",
            Description = "Allow up to this many adjacent enemies to use the same replacement type.",
            Type = "range",
            Min = 1,
            Max = 10,
            Step = 1,
            Default = 1,
        });

        group.Items.Add(new GroupItem(){
            Id = EnemyModifier.EnemyForceTargetingProbabilityConfigKey,
            Label = "Forced Player Targeting Chance",
            Description = "Chance that supported enemies are forced to target the player after spawning.",
            Type = "percent",
            Min = 0,
            Max = 1,
            Step = 0.01,
            Default = 0.0,
        });

        group = page.CreateGroup("Size");
        group.Items.Add(new GroupItem(){
            Id = EnemyModifier.EnemyScaleProbabilityConfigKey,
            Label = "Random Scale Chance",
            Description = "Chance that an enemy receives a scale multiplier from the range below.",
            Type = "percent",
            Min = 0.0,
            Max = 1,
            Step = 0.01,
            Default = 0.05
        });

        group.Items.Add(new GroupItem(){
            Id = EnemyModifier.EnemyScaleMinConfigKey,
            Label = "Min. Enemy Scale",
            Description = "The minimum scale multiplier of enemies.",
            Type = "range",
            Min = 0.25,
            Max = 4.00,
            Step = 0.05,
            Default = 0.25
        });

        group.Items.Add(new GroupItem(){
            Id = EnemyModifier.EnemyScaleMaxConfigKey,
            Label = "Max. Enemy Scale",
            Description = "The maximum scale multiplier of enemies.",
            Type = "range",
            Min = 0.25,
            Max = 4.00,
            Step = 0.05,
            Default = 2
        });

        group = page.CreateGroup("Speed");
        group.Items.Add(new GroupItem(){
            Id = IEnemyDefinition.RandomEnemySpeedConfigKey,
            Label = "Randomize Enemy Speed",
            Description = "Randomize supported enemy speeds using the per-enemy ranges below.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = IEnemyDefinition.EnemySpeedProbabilityConfigKey,
            Label = "Random Speed Chance",
            Description = "Chance that a supported enemy receives a randomized speed multiplier.",
            Type = "percent",
            Min = 0,
            Max = 1,
            Step = 0.01,
            Default = 1.0
        });

        group = page.CreateGroup("Speed Ranges");
        group.Warning =
            "Enable Randomize Enemy Speed for these ranges to take effect.";
        foreach (var enemy in speedConfigurableEnemies) {
            var speedConfigId = enemy.SpeedConfigId.ToLowerInvariant();
            group.Items.Add(new GroupItem(){
                Id = $"enemy-speed-min-{speedConfigId}",
                Label = $"Min. {enemy.Name} Speed Multiplier",
                Type = "range",
                Min = 0.5,
                Max = 2.00,
                Step = 0.05,
                Default = 0.5
            });

            group.Items.Add(new GroupItem(){
                Id = $"enemy-speed-max-{speedConfigId}",
                Label = $"Max. {enemy.Name} Speed Multiplier",
                Type = "range",
                Min = 0.5,
                Max = 2.00,
                Step = 0.05,
                Default = 2.00
            });
        }

        group = page.CreateGroup("Damage");
        group.Items.Add(new GroupItem(){
            Id = EnemyDirectiveModifier.RandomEnemyDamageConfigKey,
            Label = "Randomize Enemy Damage",
            Description = "Randomize damage from all enemies using the multiplier range below.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = EnemyDirectiveModifier.EnemyInstaDeathConfigKey,
            Label = "One-Hit Enemy Damage",
            Description = "Any enemy damage kills the player immediately.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = EnemyDirectiveModifier.EnemyDamageMinConfigKey,
            Label = "Min. Enemy Damage",
            Description = "The minimum damage multiplier for enemies.",
            Type = "range",
            Min = 0.1,
            Max = 3.00,
            Step = 0.1,
            Default = 0.8
        });

        group.Items.Add(new GroupItem(){
            Id = EnemyDirectiveModifier.EnemyDamageMaxConfigKey,
            Label = "Max. Enemy Damage",
            Description = "The maximum damage multiplier for enemies.",
            Type = "range",
            Min = 0.1,
            Max = 3.00,
            Step = 0.1,
            Default = 1.2
        });

        group = page.CreateGroup("Progression Balance");
        group.Items.Add(new GroupItem(){
            Id = EnemyModifier.BalancedEnemiesConfigKey,
            Label = "Balanced Enemies",
            Description =
                "Limit enemy strength in the Guest House and early Main House. Smaller bosses become eligible in the Old House, " +
                "and larger bosses in the Testing Area and Boat House. Enemy sliders still control their relative frequency.",
            Type = "switch",
            Default = true
        });

        group = page.CreateGroup("Special Cases");
        group.Items.Add(new GroupItem(){
            Id = "enemy-evelineelderly-explosive-behavior",
            Label = "Explosive Eveline Elderly",
            Description = "Make Eveline Elderly detonate after the player gets close, or after three minutes " +
                "without approaching her, then despawn.",
            Type = "switch",
            Default = true
        });

        group = page.CreateGroup("Enemy Pool Weights");
        foreach (var enemy in allEnemies) {
            group.Items.Add(new GroupItem(){
                Id = $"enemy-ratio-{enemy.Id.ToLowerInvariant()}",
                Label = enemy.Name,
                Category = new GroupItemCategory(enemy.Category.ToConfigCategory()),
                Type = "range",
                Description = GetPoolWeightDescription(enemy),
                Min = 0,
                Max = 1,
                Step = 0.01,
                Default = 0.5
            });
        }

        var genericEnemyDrops =
            ItemDrops.GenericRuntimeDrops.OrderBy(drop => ItemDefinitions.FromId(drop.ToString())!.CategoryType);

        group = page.CreateGroup("Enemy Drops");
        group.Warning = "This feature requires RE Framework.";
        group.Items.Add(new GroupItem(){
            Id = Re7RandomizerGenerator.RandomEnemyDropsConfigKey,
            Label = "Enable Enemy Drops",
            Description = "Allow defeated enemies to drop randomized items through RE Framework. Bosses always drop a reward; an empty boss reward pool falls back to a strong first aid med.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = "enemy-drop-probability",
            Label = "Default Enemy Drop Chance",
            Description =
                "The fallback probability that a defeated enemy drops an item. Per-enemy probabilities below override this value. Bosses always drop a reward regardless of these probabilities.",
            Type = "percent",
            Min = 0,
            Max = 1,
            Step = 0.01,
            Default = 0.5
        });

        group = page.CreateGroup("Per-Enemy Drop Chances");
        foreach (var row in GetDropChanceRows()) {
            group.Items.Add(new GroupItem(){
                Id = $"enemy-drop-probability-{row.ConfigId.ToLowerInvariant()}",
                Label = row.Label,
                Category = new GroupItemCategory(row.Category.ToConfigCategory()),
                Type = "percent",
                Min = 0,
                Max = 1,
                Step = 0.01,
                Default = 0.5
            });
        }

        group = page.CreateGroup("Drop Settings");
        group.Items.Add(new GroupItem(){
            Id = "enemy-drop-respect-difficulty",
            Label = "Scale Ammo Quantities by Difficulty",
            Description = "Drop more ammo on Easy/Normal and less on Madhouse. Disable to use one quantity on every difficulty.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = "enemy-drop-ammo-only-available-weapons",
            Label = "Only Drop Ammo for Available Weapons",
            Description = "Only drop ammo for weapons that are available before or in the chapter with the drop.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = "enemy-drop-ammo-min",
            Label = "Min. Ammo Quantity",
            Description = "The minimum percentage of an ammo stack to drop.",
            Type = "percent",
            Min = 0.1,
            Max = 1,
            Step = 0.1,
            Default = 0.1
        });

        group.Items.Add(new GroupItem(){
            Id = "enemy-drop-ammo-max",
            Label = "Max. Ammo Quantity",
            Description = "The maximum percentage of an ammo stack to drop.",
            Type = "percent",
            Min = 0.1,
            Max = 10,
            Step = 0.1,
            Default = 0.4
        });

        group = page.CreateGroup("Enemy Drop Weights");

        foreach (var drop in genericEnemyDrops) {
            var category = ItemDrops.GetCategory(drop);
            var (bgColor, textColor) = ItemDrops.GetColor(category);
            group.Items.Add(new GroupItem(){
                Id = $"enemy-drop-ratio-{ItemDrops.GetConfigId(drop)}",
                Label = ItemDefinitions.FromId(drop)!.Name,
                Description = "Relative drop weight. Set to 0 to exclude this item from enemy drops."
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
                "enemy-drop",
                drop,
                defaultValue: false));
        }
    }
}
