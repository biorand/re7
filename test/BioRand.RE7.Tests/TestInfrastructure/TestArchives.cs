using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Package;

namespace BioRand.RE7.Tests.TestInfrastructure;

internal sealed class TestArchives {
    public byte[] Patch { get; }
    public byte[] Fluffy { get; }

    private TestArchives(RandomizerOutput output) {
        Patch = output.Assets.Single(asset => asset.Key == "1-patch").Data;
        Fluffy = output.Assets.Single(asset => asset.Key == "2-fluffy").Data;
    }

    public static TestArchives Build(Re7RandomizerGenerator generator,
        PakFileBuilder? seed = null, PakFileBuilder? sharedAssets = null) {
        foreach (var entry in seed?.Entries ?? []) {
            generator.SetFile(entry.Key, (byte[])entry.Value);
        }

        foreach (var entry in sharedAssets?.Entries ?? []) {
            generator.SetAdditionalOutputAssetFile(entry.Key, (byte[])entry.Value);
        }

        return new TestArchives(generator.BuildOutput());
    }

    public static RandomizerConfiguration Configuration(bool withRuntime,
        Action<RandomizerConfiguration>? configure = null)
        => RandomizerTest.CreateFeatureTestConfiguration(config => {
            config["allow-dlc-items"] = false;
            config["debug-force-reframework"] = withRuntime;
            configure?.Invoke(config);
        });
}
