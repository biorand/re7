using BioRand.RE7.Extensions;
using BioRand.RE7.Modifiers;
using IntelOrca.Biohazard.BioRand;
using static IntelOrca.Biohazard.BioRand.RandomizerConfigurationDefinition;

namespace BioRand.RE7.Configuration;

internal static class DebugConfigurationPage {
    public static void AddTo(RandomizerConfigurationDefinition configDefinition) {
        var page = configDefinition.CreatePage("Debug");
        page.Advanced = true;
        var group = page.CreateGroup("Developer Tools");
        group.Warning = "These options are intended for development and troubleshooting.";
        group.Items.Add(new GroupItem(){
            Id = Re7RandomizerGenerator.DebugDownloadDataConfigKey,
            Label = "Refresh Spreadsheet Data",
            Description = "Development only: download current spreadsheet data instead of the version shipped with this build. This can change a seed's results.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = Re7RandomizerGenerator.DebugForceREFrameworkConfigKey,
            Label = "Force RE Framework Artifacts",
            Description = "Install RE Framework artifacts even when no enabled feature requires them.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = Re7RandomizerGenerator.DebugDownloadREFrameworkNightlyConfigKey,
            Label = "Download RE Framework Nightly",
            Description = "Download and install the latest RE Framework nightly build from praydog's GitHub repository.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = "verbose-reframework-plugin-logging",
            Label = "Verbose RE Framework Logging",
            Description = "Write additional BioRand runtime diagnostics to the RE Framework log.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = Re7ContextExtensions.EnableSpecialConfigKey,
            Label = "Enable Personal Touch",
            Description = "Enables a personal touch or meme for the current user.",
            Type = "switch",
            Default = true
        });
        group.Items.Add(new GroupItem(){
            Id = EnemyModifier.DebugUniqueEnemyHpConfigKey,
            Label = "Unique Enemy HP",
            Description = "Assign a distinct HP value to each enemy to help identify it in game data.",
            Type = "switch",
            Default = false
        });
    }
}
