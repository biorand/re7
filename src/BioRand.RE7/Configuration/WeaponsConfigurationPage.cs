using BioRand.RE7.Modifiers;
using IntelOrca.Biohazard.BioRand;
using static IntelOrca.Biohazard.BioRand.RandomizerConfigurationDefinition;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using BioRand.RE7.Services;

namespace BioRand.RE7.Configuration;

internal static class WeaponsConfigurationPage {
    private static readonly ItemDefinitionRepository ItemDefinitions = ItemDefinitionRepository.Default;
    private static readonly WeaponDefinitionRepository WeaponDefinitions = WeaponDefinitionRepository.Default;

    public static void AddTo(RandomizerConfigurationDefinition configDefinition) {
        var page = configDefinition.CreatePage("Weapons");
        var group = page.CreateGroup("Damage");

        group.Items.Add(new GroupItem(){
            Id = WeaponModifier.RandomizeDamageConfigKey,
            Label = "Randomize Damage",
            Description = "Randomize weapon damage using the per-weapon multiplier ranges below.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = WeaponModifier.DamageIncludeStunConfigKey,
            Label = "Include Stun",
            Description = "Apply the damage multipliers to stun values as well.",
            Type = "switch",
            Default = true
        });

        group.Items.Add(new GroupItem(){
            Id = WeaponModifier.DamageIncludePlayerDamageConfigKey,
            Label = "Include Self-Damage",
            Description = "Apply the multipliers to attacks that can damage the player, such as remote bombs.",
            Type = "switch",
            Default = true
        });

        group = page.CreateGroup("Damage Ranges");
        group.Warning = "Enable Randomize Damage for these ranges to take effect.";

        var weapons = WeaponDefinitions.PlayerWeapons
            .Where(wp => !wp.WeaponId.ToString().Contains("blaster", StringComparison.InvariantCultureIgnoreCase))
            .OrderBy(gun => gun.Name ?? gun.WeaponId.ToString());
        foreach (var definition in weapons) {
            var sanitizedId = definition.WeaponId.ToString().ToLowerInvariant().Replace("_", "-");
            var name = ItemDefinitions.FromId(definition.WeaponId.ToString())!.Name;
            group.Items.Add(new GroupItem(){
                Id = $"weapon-damage-min-{sanitizedId}",
                Label = $"{name}: Min. Damage Multiplier",
                Type = "range",
                Min = 0,
                Max = 2,
                Step = 0.1,
                Default = 0.8
            });

            group.Items.Add(new GroupItem(){
                Id = $"weapon-damage-max-{sanitizedId}",
                Label = $"{name}: Max. Damage Multiplier",
                Type = "range",
                Min = 0,
                Max = 2,
                Step = 0.1,
                Default = 1.2
            });
        }

        group = page.CreateGroup("Ammo Capacity");
        group.Warning = "Ammo-capacity changes only take effect in a new game.";

        group.Items.Add(new GroupItem(){
            Id = WeaponModifier.RandomizeAmmoCapacityConfigKey,
            Label = "Randomize Ammo Capacity",
            Description = "Randomize gun capacities using the per-weapon multiplier ranges below.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = WeaponModifier.AmmoCapacityPreventZeroConfigKey,
            Label = "Prevent Zero Capacity",
            Description = "Clamp randomized gun capacities to at least one round.",
            Type = "switch",
            Default = true
        });

        var guns = WeaponDefinitions.Guns
            .Where(gun => gun.UserType == Enums.app.CharacterDefine.Type.Player)
            .OrderBy(gun => gun.Name ?? gun.WeaponId.ToString());
        foreach (var definition in guns) {
            var sanitizedId = definition.WeaponId.ToString().ToLowerInvariant().Replace("_", "-");
            var name = ItemDefinitions.FromId(definition.WeaponId.ToString())!.Name;
            group.Items.Add(new GroupItem(){
                Id = $"weapon-ammo-capacity-min-{sanitizedId}",
                Label = $"{name}: Min. Capacity Multiplier",
                Type = "range",
                Min = 0,
                Max = 2,
                Step = 0.1,
                Default = 0.8
            });

            group.Items.Add(new GroupItem(){
                Id = $"weapon-ammo-capacity-max-{sanitizedId}",
                Label = $"{name}: Max. Capacity Multiplier",
                Type = "range",
                Min = 0,
                Max = 2,
                Step = 0.1,
                Default = 1.2
            });
        }

        group = page.CreateGroup("Reload Speed");
        group.Warning = "This feature requires RE Framework.";
        group.Items.Add(new GroupItem(){
            Id = WeaponModifier.RandomizeReloadSpeedConfigKey,
            Label = "Randomize Reload Speed",
            Description = "Randomize gun reload speeds using the per-weapon ranges below.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = WeaponModifier.ReloadSpeedIncludeStabilizersConfigKey,
            Label = "Include Stabilizers",
            Description = "Also apply randomized reload speeds after stabilizer upgrades.",
            Type = "switch",
            Default = true
        });

        foreach (var definition in guns) {
            var sanitizedId = definition.WeaponId.ToString().ToLowerInvariant().Replace("_", "-");
            var name = ItemDefinitions.FromId(definition.WeaponId.ToString())!.Name;
            group.Items.Add(new GroupItem(){
                Id = $"weapon-reload-speed-min-{sanitizedId}",
                Label = $"{name}: Min. Reload Speed Multiplier",
                Type = "range",
                Min = 0.1,
                Max = 2,
                Step = 0.1,
                Default = 0.3
            });

            group.Items.Add(new GroupItem(){
                Id = $"weapon-reload-speed-max-{sanitizedId}",
                Label = $"{name}: Max. Reload Speed Multiplier",
                Type = "range",
                Min = 0.1,
                Max = 2,
                Step = 0.1,
                Default = 1.8
            });
        }

        foreach (var stat in WeaponModifier.GunStatRandomizations) {
            group = page.CreateGroup(stat.GroupLabel);
            group.Items.Add(new GroupItem(){
                Id = stat.ToggleConfigId,
                Label = stat.ToggleLabel,
                Description = stat.ToggleDescription,
                Type = "switch",
                Default = false
            });

            foreach (var definition in guns) {
                var name = ItemDefinitions.FromId(definition.WeaponId.ToString())!.Name;
                group.Items.Add(new GroupItem(){
                    Id = stat.GetMinConfigId(definition.WeaponId),
                    Label = $"{name}: Min. {stat.SliderLabel}",
                    Type = "range",
                    Min = stat.Min,
                    Max = stat.Max,
                    Step = stat.Step,
                    Default = stat.DefaultMin
                });

                group.Items.Add(new GroupItem(){
                    Id = stat.GetMaxConfigId(definition.WeaponId),
                    Label = $"{name}: Max. {stat.SliderLabel}",
                    Type = "range",
                    Min = stat.Min,
                    Max = stat.Max,
                    Step = stat.Step,
                    Default = stat.DefaultMax
                });
            }
        }
    }
}
