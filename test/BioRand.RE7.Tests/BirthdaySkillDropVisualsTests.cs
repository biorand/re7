using BioRand.RE7.Metadata;
using BioRand.RE7.Modifiers;
using BioRand.RE7.Services;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using System.Text.RegularExpressions;

namespace BioRand.RE7.Tests;

public class BirthdaySkillDropVisualsTests {
    [Fact]
    public void StageRuntimeEnemyDropBirthdaySkills_CopiesAllSixteenWhenEnabled() {
        var config = new RandomizerConfiguration();
        config[DlcContent.BaseGameOnlyConfigKey] = false;
        config[ItemRandomizer.AllowDlcItemsConfigKey] = true;
        config[Re7RandomizerGenerator.RandomEnemyDropsConfigKey] = true;
        config["enemy-drop-valuable-birthday-skill"] = true;

        using var generator = TestGenerator.CreateWithoutGame(config, 1234);
        ItemDropTableModifier.StageRuntimeEnemyDropBirthdaySkills(generator);

        foreach (var skillId in ItemDrops.BirthdaySkillIds) {
            Assert.True(generator.HasAdditionalOutputAssetBundle(skillId), $"Expected bundle for {skillId}");
        }
    }

    [Fact]
    public void StageRuntimeEnemyDropBirthdaySkills_FallsBackToItemDropKeyWhenEnemyKeyAbsent() {
        var config = new RandomizerConfiguration();
        config[DlcContent.BaseGameOnlyConfigKey] = false;
        config[ItemRandomizer.AllowDlcItemsConfigKey] = true;
        config[Re7RandomizerGenerator.RandomEnemyDropsConfigKey] = true;
        config["item-drop-valuable-birthday-skill"] = true;

        using var generator = TestGenerator.CreateWithoutGame(config, 1234);
        ItemDropTableModifier.StageRuntimeEnemyDropBirthdaySkills(generator);

        foreach (var skillId in ItemDrops.BirthdaySkillIds) {
            Assert.True(generator.HasAdditionalOutputAssetBundle(skillId), $"Expected bundle for {skillId}");
        }
    }

    [Fact]
    public void StageRuntimeEnemyDropBirthdaySkills_ExplicitFalseEnemyKeyOverridesItemDropKey() {
        var config = new RandomizerConfiguration();
        config[DlcContent.BaseGameOnlyConfigKey] = false;
        config[ItemRandomizer.AllowDlcItemsConfigKey] = true;
        config[Re7RandomizerGenerator.RandomEnemyDropsConfigKey] = true;
        config["enemy-drop-valuable-birthday-skill"] = false;
        config["item-drop-valuable-birthday-skill"] = true;

        using var generator = TestGenerator.CreateWithoutGame(config, 1234);
        ItemDropTableModifier.StageRuntimeEnemyDropBirthdaySkills(generator);

        foreach (var skillId in ItemDrops.BirthdaySkillIds) {
            Assert.False(generator.HasAdditionalOutputAssetBundle(skillId), $"Unexpected bundle for {skillId}");
        }
    }

    [Fact]
    public void StageRuntimeEnemyDropBirthdaySkills_SkipsWhenBaseGameOnly() {
        var baseGameConfig = new RandomizerConfiguration();
        baseGameConfig[DlcContent.BaseGameOnlyConfigKey] = true;
        baseGameConfig[ItemRandomizer.AllowDlcItemsConfigKey] = true;
        baseGameConfig[Re7RandomizerGenerator.RandomEnemyDropsConfigKey] = true;
        baseGameConfig["enemy-drop-valuable-birthday-skill"] = true;

        using var baseGenerator = TestGenerator.CreateWithoutGame(baseGameConfig, 1234);
        ItemDropTableModifier.StageRuntimeEnemyDropBirthdaySkills(baseGenerator);

        foreach (var skillId in ItemDrops.BirthdaySkillIds) {
            Assert.False(baseGenerator.HasAdditionalOutputAssetBundle(skillId), $"Unexpected bundle for {skillId}");
        }
    }

    [Fact]
    public void LuaBirthdaySkillList_MatchesItemDropsBirthdaySkillIds() {
        var luaPath = Path.Combine(
            RepoHygieneTests.FindRepoRoot(),
            "src", "BioRand.RE7", "data", "reframework", "autorun", "BioRand7", "data.lua");
        var lua = File.ReadAllText(luaPath);
        var block = Regex.Match(lua, @"birthday_skills\s*=\s*\{(?<body>[^}]+)\}", RegexOptions.Singleline);
        Assert.True(block.Success, "Could not find birthday_skills in data.lua");
        var luaSkills = Regex.Matches(block.Groups["body"].Value, @"""(skl\d+)""")
            .Select(m => m.Groups[1].Value)
            .ToArray();

        Assert.Equal(ItemDrops.BirthdaySkillIds, luaSkills);
    }
}
