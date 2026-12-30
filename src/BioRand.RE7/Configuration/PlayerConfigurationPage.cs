using BioRand.RE7.Modifiers;
using IntelOrca.Biohazard.BioRand;
using static IntelOrca.Biohazard.BioRand.RandomizerConfigurationDefinition;

namespace BioRand.RE7.Configuration;

internal static class PlayerConfigurationPage {
    public static void AddTo(RandomizerConfigurationDefinition configDefinition) {
        var page = configDefinition.CreatePage("Player");
        var group = page.CreateGroup("Health");

        group.Items.Add(new GroupItem(){
            Id = PlayerModifier.RandomMaxHealthConfigKey,
            Label = "Randomize Max Health",
            Description = "Randomize Ethan's maximum health using the ranges below.",
            Type = "switch",
            Default = false
        });

        group = page.CreateGroup("Health Ranges");

        foreach (var healthLevel in PlayerModifier.MaxHealthLevels) {
            group.Items.Add(new GroupItem(){
                Id = healthLevel.FromConfigId,
                Label = $"{healthLevel.Label}: Min. HP",
                Type = "range",
                Min = 1,
                Max = 9999,
                Step = 1,
                Default = healthLevel.DefaultFromHealth
            });

            group.Items.Add(new GroupItem(){
                Id = healthLevel.ToConfigId,
                Label = $"{healthLevel.Label}: Max. HP",
                Type = "range",
                Min = 1,
                Max = 9999,
                Step = 1,
                Default = healthLevel.DefaultToHealth
            });
        }

        group = page.CreateGroup("Base Reload Rate");

        group.Items.Add(new GroupItem(){
            Id = PlayerModifier.RandomReloadSpeedConfigKey,
            Label = "Randomize Base Reload Rate",
            Description = "Randomize the player's base reload rate and stabilizer upgrades using the ranges below.",
            Type = "switch",
            Default = false
        });

        group = page.CreateGroup("Reload Rate Ranges");

        foreach (var reloadSpeedLevel in PlayerModifier.ReloadSpeedLevels) {
            group.Items.Add(new GroupItem(){
                Id = reloadSpeedLevel.FromConfigId,
                Label = $"{reloadSpeedLevel.Label}: Min. Reload Rate",
                Type = "range",
                Min = 0.1,
                Max = 5,
                Step = 0.05,
                Default = reloadSpeedLevel.DefaultFromRate
            });

            group.Items.Add(new GroupItem(){
                Id = reloadSpeedLevel.ToConfigId,
                Label = $"{reloadSpeedLevel.Label}: Max. Reload Rate",
                Type = "range",
                Min = 0.1,
                Max = 5,
                Step = 0.05,
                Default = reloadSpeedLevel.DefaultToRate
            });
        }

        group = page.CreateGroup("Psychostimulants");

        group.Items.Add(new GroupItem(){
            Id = PlayerModifier.RandomPsychostimulantsConfigKey,
            Label = "Randomize Psychostimulants",
            Description = "Randomize psychostimulant effect duration and detection range.",
            Type = "switch",
            Default = false
        });

        group = page.CreateGroup("Psychostimulant Ranges");

        group.Items.Add(new GroupItem(){
            Id = PlayerModifier.PsychostimulantDurationMinConfigKey,
            Label = "Min. Duration Multiplier",
            Type = "range",
            Min = 0.1,
            Max = 5,
            Step = 0.05,
            Default = 0.75
        });

        group.Items.Add(new GroupItem(){
            Id = PlayerModifier.PsychostimulantDurationMaxConfigKey,
            Label = "Max. Duration Multiplier",
            Type = "range",
            Min = 0.1,
            Max = 5,
            Step = 0.05,
            Default = 1.5
        });

        group.Items.Add(new GroupItem(){
            Id = PlayerModifier.PsychostimulantRangeMinConfigKey,
            Label = "Min. Range Multiplier",
            Type = "range",
            Min = 0.1,
            Max = 5,
            Step = 0.05,
            Default = 0.75
        });

        group.Items.Add(new GroupItem(){
            Id = PlayerModifier.PsychostimulantRangeMaxConfigKey,
            Label = "Max. Range Multiplier",
            Type = "range",
            Min = 0.1,
            Max = 5,
            Step = 0.05,
            Default = 1.5
        });
    }
}
