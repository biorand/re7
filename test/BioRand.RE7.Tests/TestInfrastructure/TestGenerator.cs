using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;

namespace BioRand.RE7.Tests.TestInfrastructure;

internal static class TestGenerator {
    public const int DefaultSeed = 0x42424242;

    public static Re7RandomizerGenerator Create(RandomizerConfiguration configuration, int seed = DefaultSeed)
        => Create(new RandomizerInput { Seed = seed, Configuration = configuration }, RandomizerTest.InputPakPath);

    public static Re7RandomizerGenerator CreateWithoutGame(RandomizerConfiguration configuration, int seed = DefaultSeed)
        => Create(new RandomizerInput { Seed = seed, Configuration = configuration }, "");

    public static Re7RandomizerGenerator Create(RandomizerInput input, string gameInputPath) {
        var options = new RandomizerOptions { GameInputPath = gameInputPath };
        return new Re7RandomizerGenerator(new Re7Randomizer(), input, options, new DummyRandomizerProgress());
    }

    public static RandomizerOutput Randomize(this Re7RandomizerGenerator generator)
        => generator.GenerateAsync().GetAwaiter().GetResult();
}
