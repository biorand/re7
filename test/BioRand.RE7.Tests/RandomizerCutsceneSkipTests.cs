using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Package;
using System.IO.Compression;
using System.Text.Json;

namespace BioRand.RE7.Tests;

public class RandomizerCutsceneSkipTests {
    private const string ConfigKey = "skip-cutscenes";
    private const string ScriptPath = "reframework/autorun/BioRand7/cutscene_skip.lua";

    [Fact]
    public void CutsceneSkip_IsOptIn() {
        var definition = Assert.Single(Re7RandomizerConfigurationDefinition.Create().AllItems, item => item.Id == ConfigKey);
        Assert.Equal("switch", definition.Type);
        Assert.Equal(false, definition.Default);
        Assert.False(Re7RandomizerConfigurationDefinition.Create().GetDefault().GetValueOrDefault<bool>(ConfigKey));
        using var profile = JsonDocument.Parse(EmbeddedData.GetFile("default-profile.json"));
        Assert.False(profile.RootElement.GetProperty(ConfigKey).GetBoolean());
    }

    [Fact]
    public void CutsceneSkip_AndTheTrainerShareOneOwnershipSignal() {
        const string sharedState = "BIORAND_CUTSCENE_SKIP";
        var seedScript = System.Text.Encoding.UTF8.GetString(EmbeddedData.GetFile(ScriptPath));
        var trainer = System.Text.Encoding.UTF8.GetString(EmbeddedData.GetFile("lua/shared/biorand_trainer.lua"));

        Assert.Contains($"local SHARED_STATE = \"{sharedState}\"", seedScript);
        Assert.Contains($"rawget(_G, \"{sharedState}\")", trainer);
        Assert.Contains("local RE7_FAST_FORWARD_SPEED = 32.0", trainer);
        Assert.Contains("local FAST_FORWARD_SPEED = 32.0", seedScript);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void CutsceneSkip_ControlsRuntimeAndBothArchiveFormats(bool enabled, bool forceRuntime) {
        var configuration = RandomizerTest.CreateFeatureTestConfiguration(config => {
            config["allow-dlc-items"] = false;
            config["debug-force-reframework"] = forceRuntime;
            config[ConfigKey] = enabled;
        });
        var input = new RandomizerInput { Seed = 123, Configuration = configuration };
        using var randomizer = TestGenerator.Create(input, "");
        var requiresRuntime = enabled || forceRuntime;
        Assert.Equal(requiresRuntime, randomizer.IsREFrameworkRequired());
        var output = TestArchives.Build(randomizer);

        foreach (var bytes in new[] { output.Patch, output.Fluffy }) {
            using var zip = new ZipArchive(new MemoryStream(bytes));
            var script = zip.GetEntry(ScriptPath);
            Assert.Equal(requiresRuntime, script != null);
            if (!requiresRuntime) {
                Assert.Null(zip.GetEntry("reframework/autorun/BioRand7.lua"));
                continue;
            }
            using var scriptStream = script!.Open();
            using var actual = new MemoryStream();
            scriptStream.CopyTo(actual);
            Assert.Equal(EmbeddedData.GetFile(ScriptPath), actual.ToArray());
            using var configStream = zip.GetEntry("reframework/data/BioRand7/config.json")!.Open();
            using var config = JsonDocument.Parse(configStream);
            Assert.Equal(enabled, config.RootElement.GetProperty(ConfigKey).GetBoolean());
        }
    }
}
