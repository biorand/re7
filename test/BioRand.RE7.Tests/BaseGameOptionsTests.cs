using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Package;
using System.IO.Compression;
using System.Text.Json;
using BioRand.RE7.Metadata;

namespace BioRand.RE7.Tests;

public class BaseGameOptionsTests {
    [Fact]
    public void DefaultAndLegacyProfiles_TargetTheBaseGame() {
        Assert.True(Re7RandomizerConfigurationDefinition.Create().GetDefault().GetValueOrDefault<bool>(DlcContent.BaseGameOnlyConfigKey));
        using var legacy = TestGenerator.Create(new RandomizerInput {
            Configuration = RandomizerConfiguration.FromJson("{\"allow-dlc-items\":true,\"dlc-campaign-weapons\":true}"),
        }, "unused");
        Assert.False(DlcContent.IsAllowed(legacy));
        Assert.False(DlcContent.IsItemAllowed(legacy, "skl002"));
        Assert.False(DlcContent.IsItemAllowed(legacy, "GoodLuckCoinA_Buy"));
        Assert.True(DlcContent.IsItemAllowed(legacy, "Herb"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BothArchives_DescribeCompatibilityAndPersistItForRuntime(bool baseGameOnly) {
        var configuration = RandomizerTest.CreateFeatureTestConfiguration(config => config[DlcContent.BaseGameOnlyConfigKey] = baseGameOnly);
        configuration["debug-force-reframework"] = true;
        using var generator = TestGenerator.CreateWithoutGame(configuration, 123);
        var output = TestArchives.Build(generator);
        foreach (var bytes in new[] { output.Patch, output.Fluffy }) {
            using var zip = new ZipArchive(new MemoryStream(bytes));
            using var reader = new StreamReader(zip.GetEntry("requirements.txt")!.Open());
            Assert.Contains(baseGameOnly ? "no DLC required" : "all DLC installed", reader.ReadToEnd());
            using var json = JsonDocument.Parse(zip.GetEntry("reframework/data/BioRand7/config.json")!.Open());
            Assert.Equal(baseGameOnly, json.RootElement.GetProperty(DlcContent.BaseGameOnlyConfigKey).GetBoolean());
        }
    }

    [Fact]
    public void OverriddenDlcOptions_DoNotRequireRuntimeOnTheirOwn() {
        var configuration = RandomizerTest.CreateFeatureTestConfiguration(config => {
            config[DlcContent.BaseGameOnlyConfigKey] = true;
            config["allow-dlc-items"] = true;
            config["random-starting-inventory-skills-ethan"] = true;
            config["random-starting-inventory-skills-mia"] = true;
        });
        using var randomizer = TestGenerator.Create(new RandomizerInput { Configuration = configuration }, "unused");
        Assert.False(randomizer.IsREFrameworkRequired());
    }
}
