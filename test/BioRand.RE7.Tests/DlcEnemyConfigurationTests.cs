using System.Text.RegularExpressions;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using static IntelOrca.Biohazard.BioRand.RandomizerConfigurationDefinition;

namespace BioRand.RE7.Tests;

public class DlcEnemyConfigurationTests {
    private static readonly Page EnemiesPage = GetPage("Enemies");

    private static Page GetPage(string label)
        => Assert.Single(Re7RandomizerConfigurationDefinition.Create().Pages, page => page.Label == label);

    private static HashSet<string> GroupIds(Page page, string label)
        => Assert.Single(page.Groups, group => group.Label == label).Items.Select(item => item.Id!).ToHashSet();

    [Fact]
    public void DlcEnemies_ShareTheEnemyGroupsWithBaseEnemies() {
        Assert.DoesNotContain(EnemiesPage.Groups, group => group.Label.Contains("DLC", StringComparison.Ordinal));
        Assert.Contains(DlcEnemies.ConfigKey, GroupIds(EnemiesPage, "Randomization"));

        var poolWeights = GroupIds(EnemiesPage, "Enemy Pool Weights");
        var dropChances = GroupIds(EnemiesPage, "Per-Enemy Drop Chances");
        var health = GroupIds(GetPage("Enemy Health"), "Regular Enemies");
        Assert.Contains("enemy-ratio-molded", poolWeights);
        foreach (var enemy in DlcEnemies.Selectable) {
            var id = enemy.Id.ToLowerInvariant();
            Assert.Contains($"enemy-ratio-{id}", poolWeights);
            Assert.Contains($"enemy-health-min-{id}", health);
            Assert.Contains($"enemy-health-max-{id}", health);
        }
        foreach (var group in DlcEnemies.DropChanceGroups) {
            Assert.Contains($"enemy-drop-probability-{group[0].Id.ToLowerInvariant()}", dropChances);
        }
    }

    [Fact]
    public void VarietyCap_CoversBaseAndDlcEnemies() {
        var variety = Assert.Single(EnemiesPage.Groups.SelectMany(group => group.Items), item => item.Id == "enemy-variety");
        var count = EnemyDefinitions.Instance.Randomizable.Count + DlcEnemies.Selectable.Length;
        Assert.Equal(count, Convert.ToInt32(variety.Max));
        Assert.Equal(count, Convert.ToInt32(variety.Default));
    }

    [Fact]
    public void LuaDropConfigIds_MapEveryDlcRuntimeFamilyToItsDropChanceRow() {
        var luaPath = Path.Combine(
            RepoHygieneTests.FindRepoRoot(),
            "src", "BioRand.RE7", "data", "reframework", "autorun", "BioRand7", "data.lua");
        var block = Regex.Match(File.ReadAllText(luaPath), @"drop_config_ids\s*=\s*\{(?<body>[^}]+)\}", RegexOptions.Singleline);
        Assert.True(block.Success, "Could not find drop_config_ids in data.lua");
        var luaDlcIds = Regex.Matches(block.Groups["body"].Value, @"(CH[89]Em\d{4})\s*=\s*""([^""]+)""")
            .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);

        var expected = DlcEnemies.DropChanceGroups
            .ToDictionary(group => group[0].RuntimeFamily, group => group[0].Id.ToLowerInvariant());
        Assert.Equal(expected.OrderBy(pair => pair.Key), luaDlcIds.OrderBy(pair => pair.Key));
    }
}
