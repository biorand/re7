using BioRand.RE7.Configuration;
using IntelOrca.Biohazard.BioRand;
using static IntelOrca.Biohazard.BioRand.RandomizerConfigurationDefinition;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7;

internal static class Re7RandomizerConfigurationDefinition {
    internal static GroupItem CreateValuableDropSwitch(string prefix, string drop, bool defaultValue)
        => new(){
            Id = $"{prefix}-valuable-{drop}",
            Label = ItemDrops.GetHighValueDropLabel(drop),
            Description = GetValuableDropDescription(drop),
            Type = "switch",
            Default = defaultValue
        };

    private static string? GetValuableDropDescription(string drop)
        => drop switch{
            ItemDrops.Weapon => "Adds all supported weapon types to this drop pool.",
            ItemDrops.DlcCoin => "Adds all five DLC coins to this drop pool. Ignored while Base Game Only is enabled.",
            ItemDrops.BirthdaySkill => "Adds Jack's 55th Birthday passive skills. Requires Allow DLC Items and Base Game Only disabled.",
            ItemDrops.LockPick => "Adds lock picks.",
            ItemDrops.RepairKit => "Adds repair kits.",
            _ => null
        };

    public static RandomizerConfigurationDefinition Create() {
        var configDefinition = CreateDeclared();
        var defaultProfile = RandomizerConfiguration.FromJson(
            Encoding.UTF8.GetString(EmbeddedData.GetFile(DefaultProfile.FileName)));
        foreach (var item in configDefinition.AllItems) {
            if (defaultProfile.TryGetValue(item.Id!, out var defaultOverride)) {
                item.Default = defaultOverride;
            }
        }

        return configDefinition;
    }

    internal static RandomizerConfigurationDefinition CreateDeclared() {
        var configDefinition = new RandomizerConfigurationDefinition();

        GeneralConfigurationPage.AddTo(configDefinition);
        PlayerConfigurationPage.AddTo(configDefinition);
        EnemiesConfigurationPage.AddTo(configDefinition);
        EnemyHealthConfigurationPage.AddTo(configDefinition);
        ItemsConfigurationPage.AddTo(configDefinition);
        InventoryConfigurationPage.AddTo(configDefinition);
        WeaponsConfigurationPage.AddTo(configDefinition);
        RuntimeEventsConfigurationPage.AddTo(configDefinition);
        DebugConfigurationPage.AddTo(configDefinition);

        return configDefinition;
    }
}
