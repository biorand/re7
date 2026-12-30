using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Package;
using BioRand.RE7.Metadata;
using BioRand.RE7.Services;

namespace BioRand.RE7.Tests;

public class StalePatchGuardTests {
    private const string BasePak = "re_chunk_000.pak";
    private const string Vanilla = "natives/stm/vanilla.user.2";

    [Fact]
    public void Generate_RefusesInputWithEarlierBiorandPatchBesideIt() {
        using var dir = new TempGameDir();
        dir.WritePak(BasePak, (Vanilla, [1]));
        dir.WritePak($"{BasePak}.patch_001.pak", (StalePatchGuard.MarkerPaths[0], [3]));
        using var generator = TestGenerator.Create(
            new RandomizerInput { Seed = 1, Configuration = RandomizerTest.CreateFeatureTestConfiguration() },
            dir.PathOf(BasePak));

        var exception = Assert.Throws<RandomizerUserException>(generator.GenerateCampaigns);

        Assert.Contains($"'{BasePak}.patch_001.pak'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("earlier seed", exception.Message, StringComparison.Ordinal);
        Assert.False(generator.IsInputPakOpen);
    }

    [Fact]
    public void FindBiorandPatch_IgnoresVanillaPatchesAndOtherBasePaks() {
        using var dir = new TempGameDir();
        dir.WritePak(BasePak, (Vanilla, [1]));
        dir.WritePak($"{BasePak}.patch_001.pak", ("natives/stm/vanilla_update.user.2", [2]));
        dir.WritePak("re_chunk_001.pak.patch_001.pak", (StalePatchGuard.MarkerPaths[0], [3]));
        dir.WritePak("biorand_backup.pak", (StalePatchGuard.MarkerPaths[0], [4]));

        Assert.Null(StalePatchGuard.FindBiorandPatch(dir.PathOf(BasePak)));
    }

    [Fact]
    public void FindBiorandPatch_RecognisesAnySkillSceneUnderAnyPatchNumber() {
        using var dir = new TempGameDir();
        dir.WritePak(BasePak, (Vanilla, [1]));
        dir.WritePak($"{BasePak}.patch_001.pak", ("natives/stm/vanilla_update.user.2", [2]));
        dir.WritePak($"{BasePak}.patch_014.pak", ("natives/stm/scenes/items/resources/skl023.scn.20", [3]));

        Assert.Equal(dir.PathOf($"{BasePak}.patch_014.pak"), StalePatchGuard.FindBiorandPatch(dir.PathOf(BasePak)));
    }

    [Theory]
    [InlineData("RE_CHUNK_000.PAK.patch_001.pak")]
    [InlineData("re_chunk_000.pak.PATCH_001.PAK")]
    [InlineData("Re_Chunk_000.Pak.Patch_001.Pak")]
    public void FindBiorandPatch_MatchesPatchNamesInAnyCase(string patchName) {
        using var dir = new TempGameDir();
        dir.WritePak(BasePak, (Vanilla, [1]));
        dir.WritePak(patchName, (StalePatchGuard.MarkerPaths[0], [3]));

        using (var layered = new PatchedPakFile(dir.PathOf(BasePak)))
            Assert.Equal([3], layered.GetEntryData(StalePatchGuard.MarkerPaths[0]));
        Assert.Equal(dir.PathOf(patchName), StalePatchGuard.FindBiorandPatch(dir.PathOf(BasePak)));
    }

    [Fact]
    public void FindBiorandPatch_SkipsInputsThatAreNotPakFiles() {
        using var dir = new TempGameDir();
        dir.WritePak($"{BasePak}.patch_001.pak", (StalePatchGuard.MarkerPaths[0], [3]));

        Assert.Null(StalePatchGuard.FindBiorandPatch(""));
        Assert.Null(StalePatchGuard.FindBiorandPatch(dir.PathOf("")));
        Assert.Null(StalePatchGuard.FindBiorandPatch(dir.PathOf(BasePak)));
    }

    [Fact]
    public void MarkerPaths_AreNotGameFiles() {
        var gameFiles = EmbeddedData.PakList.Entries.ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Equal(23, StalePatchGuard.LegacyMarkerPaths.Length);
        Assert.Equal<IEnumerable<string>>(
            [StalePatchGuard.SeedMarkerPath, .. StalePatchGuard.LegacyMarkerPaths], StalePatchGuard.MarkerPaths);
        Assert.DoesNotContain(StalePatchGuard.MarkerPaths, gameFiles.Contains);
    }

    public static TheoryData<string, bool> SeedConfigurations => new() {
        { "default profile", false },
        { "default profile", true },
        { "no runtime", false },
        { "no runtime", true },
        { "empty", false },
    };

    [Theory]
    [MemberData(nameof(SeedConfigurations))]
    public void FindBiorandPatch_RecognisesTheSeedPakOfAnyConfiguration(string profile, bool withFiles) {
        var configuration = profile switch {
            "default profile" => Re7RandomizerConfigurationDefinition.Create().GetDefault(),
            "no runtime" => TestArchives.Configuration(withRuntime: false),
            _ => new RandomizerConfiguration(),
        };
        using var dir = new TempGameDir();
        dir.WritePak(BasePak, (Vanilla, [1]));
        using var generator = TestGenerator.CreateWithoutGame(configuration);
        if (withFiles)
            generator.SetFile("natives/stm/seed.scn.20", [1]);

        var seedPak = generator.BuildSeedPak();
        var assets = generator.BuildOutput().Assets;
        using var output = assets.Single(asset => asset.Key == "1-patch").Data.Unzip();
        using var fluffy = assets.Single(asset => asset.Key == "2-fluffy").Data.Unzip();
        File.WriteAllBytes(dir.PathOf($"{BasePak}.patch_001.pak"), seedPak);

        Assert.Equal(dir.PathOf($"{BasePak}.patch_001.pak"), StalePatchGuard.FindBiorandPatch(dir.PathOf(BasePak)));
        foreach (var bytes in new[] { seedPak, ReadEntry(output, $"{BasePak}.patch_001.pak") }) {
            using var pak = new PakFile(bytes);
            Assert.Equal(StalePatchGuard.SeedMarkerData, pak.GetEntryData(StalePatchGuard.SeedMarkerPath));
            Assert.DoesNotContain(StalePatchGuard.LegacyMarkerPaths, path => pak.GetEntryData(path) != null);
        }
        Assert.Equal(StalePatchGuard.SeedMarkerData, ReadEntry(fluffy, StalePatchGuard.SeedMarkerPath));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FindBiorandPatch_RecognisesABaseGameOnlySeedPak(bool baseGameOnly) {
        var configuration = RandomizerTest.CreateFeatureTestConfiguration(
            config => config[DlcContent.BaseGameOnlyConfigKey] = baseGameOnly);
        using var dir = new TempGameDir();
        dir.WritePak(BasePak, (Vanilla, [1]));
        using var generator = TestGenerator.CreateWithoutGame(configuration);
        generator.SetFile("natives/stm/seed.scn.20", [1]);

        Assert.Equal(baseGameOnly, BioRand.RE7.Services.DlcImports.GetSteps(generator).IsEmpty);
        var seedPak = generator.BuildSeedPak();
        File.WriteAllBytes(dir.PathOf($"{BasePak}.patch_001.pak"), seedPak);

        using (var pak = new PakFile(seedPak))
            Assert.DoesNotContain(StalePatchGuard.LegacyMarkerPaths, path => pak.GetEntryData(path) != null);
        Assert.Equal(dir.PathOf($"{BasePak}.patch_001.pak"), StalePatchGuard.FindBiorandPatch(dir.PathOf(BasePak)));
        using var next = TestGenerator.Create(
            new RandomizerInput { Seed = 2, Configuration = configuration }, dir.PathOf(BasePak));
        Assert.Throws<RandomizerUserException>(next.GenerateCampaigns);
    }

    [Fact]
    public void DefaultProfile_IsBaseGameOnly() {
        using var generator = TestGenerator.CreateWithoutGame(Re7RandomizerConfigurationDefinition.Create().GetDefault());

        Assert.True(generator.GetConfigOption<bool>(DlcContent.BaseGameOnlyConfigKey));
        Assert.Empty(BioRand.RE7.Services.DlcImports.GetSteps(generator));
    }

    [Fact]
    public void SeedPak_HoldsTheMarkerOnceWhenASeedFileUsesItsPath() {
        using var generator = TestGenerator.CreateWithoutGame(TestArchives.Configuration(withRuntime: false));
        generator.SetFile(StalePatchGuard.SeedMarkerPath, [9]);

        using var pak = new PakFile(generator.BuildSeedPak());
        using var fluffy = generator.BuildOutput().Assets.Single(asset => asset.Key == "2-fluffy").Data.Unzip();

        Assert.Equal(StalePatchGuard.SeedMarkerData, pak.GetEntryData(StalePatchGuard.SeedMarkerPath));
        Assert.Single(fluffy.Entries, entry => entry.FullName == StalePatchGuard.SeedMarkerPath);
    }

    private static byte[] ReadEntry(System.IO.Compression.ZipArchive zip, string name) {
        using var stream = zip.GetEntry(name)!.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private sealed class TempGameDir : IDisposable {
        private readonly string _path = Directory.CreateTempSubdirectory("biorand-re7-stale-patch-").FullName;

        public string PathOf(string fileName) => Path.Combine(_path, fileName);

        public void WritePak(string fileName, params (string Path, byte[] Data)[] entries) {
            var builder = new PakFileBuilder();
            foreach (var (path, data) in entries)
                builder.AddEntry(path, data);
            builder.Save(PathOf(fileName), CompressionKind.None);
        }

        public void Dispose() => Directory.Delete(_path, recursive: true);
    }
}
