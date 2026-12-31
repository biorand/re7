using BioRand.RE7.Extensions;
using System.Text.Json.Nodes;

namespace BioRand.RE7.Tests;

[Trait("Category", "RequiresPak")]
public class RandomizerEnemyDropPluginBehaviorTests {
    [Fact]
    public void EnemyDrops_EnableREFrameworkConfigAndInjectPluginSeedMetadata() {
        var configuration = RandomizerTest.CreateFeatureTestConfiguration(config => {
            config["random-enemy-drops"] = true;
            config["enemy-drop-probability"] = 0.25;
            config["enemy-drop-probability-flyingbug"] = 0.1;
            config["recipes-add-new"] = false;
        });

        var (zip, _) = RandomizerTest.Run(configuration.ToJson(), seed: 0x12345678);
        using var zipDisposable = zip;

        var rootConfigEntry = zip.GetEntry("config.json");
        var reframeworkConfigEntry = zip.GetEntry("reframework/data/BioRand7/config.json");

        Assert.NotNull(rootConfigEntry);
        Assert.NotNull(reframeworkConfigEntry);

        var rootConfig = JsonNode.Parse(rootConfigEntry!.GetBytes())!.AsObject();
        var reframeworkConfig = JsonNode.Parse(reframeworkConfigEntry!.GetBytes())!.AsObject();

        Assert.Null(rootConfig["biorand-seed"]);
        Assert.Equal(0x12345678, reframeworkConfig["biorand-seed"]!.GetValue<int>());
        Assert.True(reframeworkConfig["random-enemy-drops"]!.GetValue<bool>());
        Assert.Equal(0.25, reframeworkConfig["enemy-drop-probability"]!.GetValue<double>());
        Assert.Equal(0.1, reframeworkConfig["enemy-drop-probability-flyingbug"]!.GetValue<double>());
    }
}