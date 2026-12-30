using System.Text;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

[Trait("Category", "RequiresPak")]
public class WalkthroughBehaviorTests {
    [Fact]
    public void Walkthrough_FixedSeed_RendersAllSections() {
        const int seed = 35825;
        var configuration = RandomizerTest.CreateFeatureTestConfiguration(config => {
            config["random-key-item-locations"] = true;
            config["random-starting-inventory-ethan"] = true;
            config["random-starting-inventory-mia"] = true;
            config["random-starting-inventory-vhs"] = true;
            config["random-items"] = true;
            config["replace-weapons"] = true;
            config["additional-items"] = true;
            config["random-bird-cage-magnum"] = true;
            config["weapon-mod-damage"] = true;
            config["weapon-mod-ammo-capacity"] = true;
            config["weapon-mod-reload-speed"] = true;
            config["boss-random-health"] = true;
        });

        var output = RandomizerTest.RunOutput(configuration.ToJson(), seed);
        var hintsAsset = output.Assets.Single(asset => asset.Key == "4-key-hints");
        var html = Encoding.UTF8.GetString(hintsAsset.Data);

        Assert.Equal($"biorand-re7-{seed}-key-items.html", hintsAsset.FileName);
        Assert.Contains($"Key Item Spoiler Maps (Seed {seed})", html);

        Assert.Contains("id=\"key-items\"", html);
        Assert.Contains("data:image/gif;base64,", html);
        Assert.Contains("class=\"map-marker\"", html);

        Assert.Contains("id=\"starting-inventory\"", html);
        Assert.Contains("Ethan", html);
        Assert.Contains("Clancy (VHS)", html);
        Assert.Contains("Mia", html);
        Assert.Contains("Mia (VHS)", html);

        Assert.Contains("id=\"weapon-placements\"", html);
        Assert.Contains("Weapon chest", html);
        Assert.Contains("Chapter 3", html);

        Assert.Contains("id=\"weapon-stats\"", html);
        Assert.Contains("Damage ", html);
        Assert.Contains("Ammo capacity ", html);
        Assert.Contains("Reload speed ", html);

        Assert.Contains("id=\"boss-health\"", html);
        Assert.Contains("Mia Winters (Chainsaw)", html);
        Assert.Contains("Marguerite Baker (Mutated)", html);
        Assert.Contains("Jack Baker (Mutated)", html);
        Assert.Contains("Final Eye", html);

        Assert.Contains("href=\"#key-items\"", html);
        Assert.Contains("href=\"#starting-inventory\"", html);
        Assert.Contains("href=\"#weapon-placements\"", html);
        Assert.Contains("href=\"#weapon-stats\"", html);
        Assert.Contains("href=\"#boss-health\"", html);
        Assert.DoesNotContain("<table", html);
    }

    [Fact]
    public void Walkthrough_WithoutKeyItemRandomization_StillEmitsHintsAsset() {
        const int seed = 35825;
        var configuration = RandomizerTest.CreateFeatureTestConfiguration(config => {
            config["random-starting-inventory-ethan"] = true;
            config["weapon-mod-damage"] = true;
            config["boss-random-health"] = true;
        });

        var output = RandomizerTest.RunOutput(configuration.ToJson(), seed);
        var hintsAsset = output.Assets.Single(asset => asset.Key == "4-key-hints");
        var html = Encoding.UTF8.GetString(hintsAsset.Data);

        Assert.DoesNotContain("id=\"key-items\"", html);
        Assert.Contains("id=\"starting-inventory\"", html);
        Assert.Contains("id=\"weapon-stats\"", html);
        Assert.Contains("id=\"boss-health\"", html);
    }
}
