using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Package;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public class SeedPakContentTests {
    private const string BasePak = "re_chunk_000.pak";
    private const string MainGameFile = "natives/stm/prefab/character/em4000/parameter/directive/em4000battledirective_00.user.2";
    private const string OtherMainGameFile = "natives/stm/prefab/character/em4000/parameter/directive/em4000battledirective_01.user.2";
    private const string DlcFile = "natives/stm/prefab/skill/skl004/skl004.pfb.17";
    private const string NewFile = "natives/stm/biorand/new.user.2";

    private static readonly byte[] Vanilla = "vanilla bytes"u8.ToArray();
    private static readonly byte[] Changed = "changed bytes"u8.ToArray();

    [Fact]
    public void MainGamePak_HoldsBaseGameFilesAndNoDlcOrNewFiles() {
        Assert.True(MainGamePak.Contains(MainGameFile));
        Assert.True(MainGamePak.Contains(MainGameFile.ToUpperInvariant()));
        Assert.False(MainGamePak.Contains(DlcFile));
        Assert.False(MainGamePak.Contains(NewFile));
        Assert.False(MainGamePak.Contains(StalePatchGuard.SeedMarkerPath));
    }

    [Fact]
    public void Seed_LeavesOutMainGameFilesItDidNotChange() {
        using var game = new TempGame((MainGameFile, Vanilla), (OtherMainGameFile, Vanilla));
        using var generator = game.CreateGenerator();
        generator.SetFile(MainGameFile, [.. Vanilla]);
        generator.SetFile(OtherMainGameFile, Changed);

        var seedPak = generator.BuildSeedPak();
        var archives = TestArchives.Build(generator);

        using var pak = new PakFile(seedPak);
        Assert.Null(pak.GetEntryData(MainGameFile));
        Assert.Equal(Changed, pak.GetEntryData(OtherMainGameFile));
        Assert.Equal(StalePatchGuard.SeedMarkerData, pak.GetEntryData(StalePatchGuard.SeedMarkerPath));
        using var fluffy = archives.Fluffy.Unzip();
        Assert.Null(fluffy.GetEntry(MainGameFile));
        Assert.NotNull(fluffy.GetEntry(OtherMainGameFile));
    }

    [Fact]
    public void Seed_KeepsUnchangedFilesTheMainGamePakDoesNotHold() {
        using var game = new TempGame((DlcFile, Vanilla));
        using var generator = game.CreateGenerator();
        generator.SetFile(DlcFile, [.. Vanilla]);
        generator.SetFile(NewFile, Vanilla);

        using var pak = new PakFile(generator.BuildSeedPak());

        Assert.Equal(Vanilla, pak.GetEntryData(DlcFile));
        Assert.Equal(Vanilla, pak.GetEntryData(NewFile));
    }

    [Fact]
    public void Seed_KeepsAMainGameFileTheInputDoesNotHold() {
        using var game = new TempGame((OtherMainGameFile, Vanilla));
        using var generator = game.CreateGenerator();
        generator.SetFile(MainGameFile, Vanilla);

        using var pak = new PakFile(generator.BuildSeedPak());

        Assert.Equal(Vanilla, pak.GetEntryData(MainGameFile));
    }

    [Fact]
    public void SharedAssetPak_DoesNotOverrideAMainGameFileTheSeedLeftUnchanged() {
        using var game = new TempGame((MainGameFile, Vanilla));
        using var generator = game.CreateGenerator();
        generator.SetFile(MainGameFile, [.. Vanilla]);
        generator.SetAdditionalOutputAssetFile(MainGameFile, Changed);
        generator.SetAdditionalOutputAssetFile(NewFile, Changed);

        using var patch = TestArchives.Build(generator).Patch.Unzip();

        using var seedPak = new PakFile(patch.GetEntry($"{BasePak}.patch_001.pak")!.GetBytes());
        using var assetPak = new PakFile(patch.GetEntry($"{BasePak}.patch_002.pak")!.GetBytes());
        Assert.Null(seedPak.GetEntryData(MainGameFile));
        Assert.Null(assetPak.GetEntryData(MainGameFile));
        Assert.Equal(Changed, assetPak.GetEntryData(NewFile));
    }

    private sealed class TempGame : IDisposable {
        private readonly string _path = Directory.CreateTempSubdirectory("biorand-re7-seed-pak-").FullName;

        public TempGame(params (string Path, byte[] Data)[] files) {
            var builder = new PakFileBuilder();
            foreach (var (path, data) in files) {
                builder.AddEntry(path, data);
            }

            builder.Save(Path.Combine(_path, BasePak), CompressionKind.None);
        }

        public Re7RandomizerGenerator CreateGenerator() => TestGenerator.Create(
            new RandomizerInput { Seed = 1, Configuration = TestArchives.Configuration(withRuntime: false) },
            Path.Combine(_path, BasePak));

        public void Dispose() => Directory.Delete(_path, recursive: true);
    }
}
