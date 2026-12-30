using BioRand.RE7.Modifiers;
using BioRand.RE7.Services;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text;
using BioRand.RE7.Metadata;

namespace BioRand.RE7.Tests;

public class GoldenCrowbarTests {
    private const string ImportStep = "Golden Crowbar";

    private static readonly byte[] CageTable = Encoding.UTF8.GetBytes(
        "Enabled,ItemId,MinAmount,MaxAmount,CoinsMin,CoinsMax,InputItemIds\n" +
        "true,GoldenBar,1,1,3,3,Coin CoinOld\n" +
        "true,goldenbar,1,1,3,3,Coin CoinOld\n" +
        "true,Magnum,1,1,9,9,Coin CoinOld\n" +
        "false,Burner,1,1,3,3,Coin CoinOld\n");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CagePool_HoldsTheGoldenCrowbarOnlyWhenTheSeedImportsIt(bool baseGameOnly) {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(baseGameOnly));

        var imported = DlcImports.GetSteps(generator).Any(step => step.Name == ImportStep);
        var pool = BirdCageModifier.ReadPool(generator, CageTable).Select(row => row.ItemId);

        Assert.Equal(!baseGameOnly, imported);
        Assert.Equal(imported, DlcImports.ImportsGoldenCrowbar(generator));
        Assert.Equal(imported ? ["GoldenBar", "goldenbar", "Magnum"] : ["Magnum"], pool);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CagePool_FromTheEmbeddedTableFollowsTheImport(bool baseGameOnly) {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(baseGameOnly));
        var csv = generator.GetService<DynamicData>().GetData(DynamicDataName.BirdCages)!;

        Assert.Contains("GoldenBar", Encoding.UTF8.GetString(csv), StringComparison.Ordinal);
        var pool = BirdCageModifier.ReadPool(generator, csv);
        Assert.Equal(!baseGameOnly, pool.Any(row => row.ItemId.Equals("GoldenBar", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void OnlyTheImportNamesTheBannedFootageVol2OnlyFiles() {
        Assert.Equal(3, GoldenCrowbarInventoryImport.DlcDependencies.Length);
        var files = GoldenCrowbarInventoryImport.DlcDependencies
            .Select(path => Normalize(path)["natives/stm/".Length..path.LastIndexOf('.')])
            .ToArray();
        var literals = UserStrings(typeof(Re7Randomizer).Assembly.Location).Select(Normalize).ToArray();

        Assert.All(files, file => Assert.Single(literals, literal => literal.Contains(file, StringComparison.Ordinal)));
        Assert.Single(typeof(Re7Randomizer).Assembly.GetTypes(), type =>
            type.Name.Contains("GoldenCrowbar", StringComparison.OrdinalIgnoreCase)
            || type.Name.Contains("GoldenBar", StringComparison.OrdinalIgnoreCase));
    }

    private static RandomizerConfiguration Configuration(bool baseGameOnly)
        => RandomizerTest.CreateFeatureTestConfiguration(config => config[DlcContent.BaseGameOnlyConfigKey] = baseGameOnly);

    private static string Normalize(string path) => path.Replace('\\', '/').ToLowerInvariant();

    private static List<string> UserStrings(string assemblyPath) {
        using var stream = File.OpenRead(assemblyPath);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        var result = new List<string>();
        for (var handle = MetadataTokens.UserStringHandle(1); !handle.IsNil; handle = metadata.GetNextHandle(handle)) {
            result.Add(metadata.GetUserString(handle));
        }

        return result;
    }
}
