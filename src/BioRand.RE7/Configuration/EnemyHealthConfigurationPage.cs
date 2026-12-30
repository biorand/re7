using IntelOrca.Biohazard.BioRand;
using static IntelOrca.Biohazard.BioRand.RandomizerConfigurationDefinition;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Configuration;

internal static class EnemyHealthConfigurationPage {
    private static GroupItem CreateHealthRangeItem(string prefix, IEnemyDefinition enemy, EnemyHealthPart healthPart,
        bool isMin) {
        var labelPrefix = isMin ? "Min" : "Max";
        var defaultValue = Math.Round(healthPart.BaseHealth * (isMin ? 0.75 : 1.25));
        var maxValue = Math.Max(defaultValue, Math.Round(healthPart.BaseHealth * (enemy.IsBoss ? 3.0 : 5.0)));

        return new GroupItem(){
            Id = $"{prefix}-health-{(isMin ? "min" : "max")}-{healthPart.ConfigId.ToLowerInvariant()}",
            Label = $"{GetHealthPartLabel(enemy, healthPart)}: {labelPrefix}. HP",
            Type = "range",
            Min = 1,
            Max = maxValue,
            Step = 1,
            Default = defaultValue
        };
    }

    private static string GetHealthPartLabel(IEnemyDefinition enemy, EnemyHealthPart healthPart) {
        return string.Equals(healthPart.Label, enemy.Name, StringComparison.Ordinal)
            ? enemy.Name
            : $"{enemy.Name} {healthPart.Label}";
    }

    public static void AddTo(RandomizerConfigurationDefinition configDefinition) {
        var bosses = EnemyDefinitions.Instance.Bosses.OrderBy(boss => boss.Name);
        var nonBosses = EnemyDefinitions.Instance.NonBosses
            .Concat<IEnemyDefinition>(DlcEnemies.Selectable)
            .OrderBy(nonBoss => nonBoss.Name);

        var page = configDefinition.CreatePage("Enemy Health");
        var group = page.CreateGroup("General");

        group.Items.Add(new GroupItem(){
            Id = IEnemyDefinition.BossRandomHealthConfigKey,
            Label = "Randomize Boss Health",
            Description = "Randomize boss health using the absolute HP ranges below.",
            Type = "switch",
            Default = false
        });

        group.Items.Add(new GroupItem(){
            Id = IEnemyDefinition.EnemyRandomHealthConfigKey,
            Label = "Randomize Regular Enemy Health",
            Description = "Randomize regular enemy health using the absolute HP ranges below.",
            Type = "switch",
            Default = false
        });

        group = page.CreateGroup("Regular Enemies");
        group.Warning = "Enable Randomize Regular Enemy Health for these values to take effect.";
        foreach (var enemy in nonBosses) {
            if (enemy is MargeStalker or MoldedBlade or EvelineGrandmother)
                continue;

            foreach (var healthPart in enemy.HealthParts) {
                group.Items.Add(CreateHealthRangeItem("enemy", enemy, healthPart, isMin: true));
                group.Items.Add(CreateHealthRangeItem("enemy", enemy, healthPart, isMin: false));
            }
        }

        group = page.CreateGroup("Bosses");
        group.Warning = "Enable Randomize Boss Health for these values to take effect.";
        foreach (var boss in bosses) {
            foreach (var healthPart in boss.HealthParts) {
                group.Items.Add(CreateHealthRangeItem("boss", boss, healthPart, isMin: true));
                group.Items.Add(CreateHealthRangeItem("boss", boss, healthPart, isMin: false));
            }
        }
    }
}
