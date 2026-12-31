using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;

namespace BioRand.RE7.Tests;

public class FastTestPresetTests {
    [Fact]
    public void Preset_NamesEverySkipSwitch() {
        var skipSwitches = Re7RandomizerConfigurationDefinition.Create().AllItems
            .Where(item => item.Id!.StartsWith("skip-", StringComparison.Ordinal))
            .ToArray();

        Assert.All(skipSwitches, item => Assert.Equal("switch", item.Type));
        Assert.Equal(skipSwitches.Select(item => item.Id), FastTestPreset.Options);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Generator_TurnsEverySkipOnOnlyForAFastTestSeed(bool fastTest) {
        var configuration = Re7RandomizerConfigurationDefinition.Create().GetDefault();
        foreach (var option in FastTestPreset.Options) {
            configuration[option] = false;
        }

        var input = new RandomizerInput { Seed = 1, Configuration = configuration };
        var options = new RandomizerOptions { GameInputPath = "no-game-files" };
        var randomizer = new Re7Randomizer { FastTest = fastTest };
        using var generator = (Re7RandomizerGenerator)await randomizer.CreateGeneratorAsync(
            input, options, new DummyRandomizerProgress());

        Assert.All(FastTestPreset.Options,
            option => Assert.Equal(fastTest, input.Configuration.GetValueOrDefault<bool>(option)));
        if (fastTest) {
            Assert.True(generator.IsREFrameworkRequired());
        }
    }

    [Fact]
    public async Task Generator_AppliesThePresetOverTheDefaultProfile() {
        var input = new RandomizerInput { Seed = 1 };
        var options = new RandomizerOptions { GameInputPath = "no-game-files" };
        using var generator = (Re7RandomizerGenerator)await new Re7Randomizer { FastTest = true }.CreateGeneratorAsync(
            input, options, new DummyRandomizerProgress());

        Assert.All(FastTestPreset.Options, option => Assert.True(input.Configuration.GetValueOrDefault<bool>(option)));
    }

    [Fact]
    public void Flag_IsTakenFromGenerateAndNotPassedToTheLibrary() {
        string[] args = ["generate", "-s", "1", FastTestPreset.Flag, "-o", "out"];

        Assert.True(Re7RandomizerApp.TakeFastTest(ref args));

        Assert.Equal(["generate", "-s", "1", "-o", "out"], args);
        Assert.False(Re7RandomizerApp.TakeFastTest(ref args));
    }

    [Fact]
    public void Flag_BelongsToGenerateOnly() {
        string[] args = ["setup", FastTestPreset.Flag];

        Assert.False(Re7RandomizerApp.TakeFastTest(ref args));

        Assert.Equal(["setup", FastTestPreset.Flag], args);
    }
}
