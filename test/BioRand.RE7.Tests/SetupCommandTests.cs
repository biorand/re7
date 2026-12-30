using System.Text.RegularExpressions;
using IntelOrca.Biohazard.REE.Package;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using BioRand.RE7.Services;

namespace BioRand.RE7.Tests;

public class SetupCommandTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Setup_DlcEnemiesRequiresAndHarvestsOnlyTheFilesTheGeneratorReads(bool missingAsset) {
        var root = Path.Combine(Path.GetTempPath(), $"biorand-setup-dlc-enemies-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try {
            var builder = new PakFileBuilder();
            var bytes = new byte[] { 5, 6, 7, 8 };
            var paths = DlcEnemies.BaselineAssetPaths;
            var payloadOnly = DlcEnemies.RequiredAssetPaths.Where(path => !DlcBaselineAssets.IsReadByGenerator(path)).ToArray();
            foreach (var path in (missingAsset ? paths.Skip(1) : paths).Concat(payloadOnly))
                builder.AddEntry(path, bytes);
            builder.Save(Path.Combine(root, "re_chunk_000.pak"), CompressionKind.Zstd);
            var destination = Path.Combine(root, "output", "baseline.pak");
            var error = new StringWriter();
            var result = new Re7RandomizerApp().Run(["setup", "-i", root, "-o", destination, "--dlc-enemies"], error);
            if (missingAsset) {
                Assert.NotEqual(0, result);
                Assert.False(File.Exists(destination));
                Assert.Contains("DLC enemy setup requires", error.ToString());
            } else {
                Assert.Equal(0, result);
                using var pak = new PakFile(destination);
                Assert.All(paths, path => Assert.Equal(bytes, pak.GetEntryData(path)));
                Assert.All(payloadOnly, path => Assert.Null(pak.GetEntryData(path)));
            }
        } finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Setup_DlcWeaponsRequiresAndHarvestsOnlyTheFilesTheGeneratorReads(bool missingAsset) {
        var root = Path.Combine(Path.GetTempPath(), $"biorand-setup-dlc-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try {
            var builder = new PakFileBuilder();
            var bytes = new byte[] { 5, 6, 7, 8 };
            var paths = DlcCampaignWeapons.BaselineAssetPaths;
            var payloadOnly = DlcCampaignWeapons.RequiredAssetPaths.Where(path => !DlcBaselineAssets.IsReadByGenerator(path)).ToArray();
            foreach (var path in (missingAsset ? paths.Skip(1) : paths).Concat(payloadOnly))
                builder.AddEntry(path, bytes);
            builder.Save(Path.Combine(root, "re_chunk_000.pak"), CompressionKind.Zstd);
            var destination = Path.Combine(root, "output", "baseline.pak");
            var result = new Re7RandomizerApp().Run(["setup", "-i", root, "-o", destination, "--dlc-weapons"]);
            if (missingAsset) {
                Assert.NotEqual(0, result);
                Assert.False(File.Exists(destination));
            } else {
                Assert.Equal(0, result);
                using var pak = new PakFile(destination);
                Assert.All(paths, path => Assert.Equal(bytes, pak.GetEntryData(path)));
                Assert.All(payloadOnly, path => Assert.Null(pak.GetEntryData(path)));
            }
        } finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData("natives/stm/ch9/character/enemy/em7700/em7700.mesh.220128762", false)]
    [InlineData("natives/stm/streaming/ch9/character/player/pl9000/pl9010/pl9010_atlas_albm.tex.35", false)]
    [InlineData("natives/stm/ch9/animation/enemy/em7700/motlist/em7700basic.motlist.524", false)]
    [InlineData("natives/stm/sound/wwise/ch9_em7700.bnk.2.stm", false)]
    [InlineData("natives/stm/ch9/prefab/weapon/wp1700_hatchet/item/wp1700_hatchet_item.pfb.17", true)]
    [InlineData("natives/stm/ch8/leveldesign/vr/ch8vrsettingdata.user.2", true)]
    [InlineData("natives/stm/ch9/animation/player/pl9000/motbank/pl9000.motbank.3", true)]
    public void DlcBaseline_KeepsOnlyFileTypesTheGeneratorReads(string path, bool kept) {
        Assert.Equal(kept, DlcBaselineAssets.IsReadByGenerator(path));
    }

    [Fact]
    public void Setup_ExtractsKnownBaselineFiles() {
        var root = Path.Combine(Path.GetTempPath(), $"biorand-setup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try {
            var builder = new PakFileBuilder();
            var bytes = new byte[] { 1, 2, 3, 4 };
            builder.AddEntry(RandomizerTestPaths.EthanInventoryPath, bytes);
            builder.Save(Path.Combine(root, "re_chunk_000.pak"), CompressionKind.Zstd);
            var destination = Path.Combine(root, "output", "baseline.pak");
            Assert.Equal(0, new Re7RandomizerApp().Run(["setup", "-i", root, "-o", destination]));
            using var pak = new PakFile(destination);
            Assert.Equal(bytes, pak.GetEntryData(RandomizerTestPaths.EthanInventoryPath));
        } finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData("--full", "-i", "game", "-o", "out")]
    [InlineData("-i", "game", "--full", "-o", "out")]
    [InlineData("-i", "game", "-o", "out", "--full")]
    [InlineData("-i", "game", "-o", "out", "--full=true")]
    [InlineData("-i", "game", "-o", "out")]
    public void Setup_FullFlagIsAcceptedAndNotPassedToTheLibrary(params string[] options) {
        string[] args = ["setup", .. options];

        Assert.Null(Re7RandomizerApp.Prepare(ref args, out var output));

        Assert.Null(output);
        Assert.Equal(["setup", "-i", "game", "-o", "out"], args);
    }

    [Fact]
    public void Setup_DlcBaselineHoldsNoAssetsThatSeedsOnlyReference() {
        string[] paths = [.. DlcCampaignWeapons.BaselineAssetPaths, .. DlcEnemies.BaselineAssetPaths];

        Assert.NotEmpty(DlcEnemies.BaselineAssetPaths);
        Assert.Contains(DlcWeaponMotions.ChrisBankPath, paths);
        Assert.DoesNotContain(paths, path => Regex.IsMatch(path, @"\.(tex|mesh|mdf2|mmtr|motlist|bnk|efx)\.\d+"));
    }

    [Fact]
    public void Setup_KeepsAPathNamedLikeTheFullFlag() {
        string[] args = ["setup", "-i", "--full", "-o", "out", "--full"];

        Assert.Null(Re7RandomizerApp.Prepare(ref args, out _));

        Assert.Equal(["setup", "-i", "--full", "-o", "out"], args);
    }

    [Fact]
    public void Generate_KeepsItsArgumentsWhenOneIsNamedLikeTheFullFlag() {
        var input = Directory.CreateTempSubdirectory("biorand-re7-input-").FullName;
        try {
            string[] args = ["generate", "-s", "1", "-i", input, "-o", Path.Combine(input, "out"), "--full"];

            Assert.Null(Re7RandomizerApp.Prepare(ref args, out _));

            Assert.Equal("--full", args[^1]);
        } finally { Directory.Delete(input, true); }
    }

    [Fact]
    public void Setup_ExtractsTheFullFileSet() {
        string[] expected = [
            @"natives/.*\.gui\.\d+",
            @"natives/.*\.motfsm2\.\d+",
            @"natives/.*\.msg\.\d+",
            @"natives/.*\.pfb\.\d+",
            @"natives/.*\.scn\.\d+",
            @"natives/.*\.user\.\d+",
            @"natives/.*\.uvar\.\d+",
            @"natives/.*\.rcol\.\d+",
            @"natives/stm/animation/weapon/.*\.motlist\.\d+",
            @"natives/stm/animation/weapon/.*\.motbank\.\d+",
        ];

        Assert.Equal(expected, new Re7Randomizer().PakExtractFileNamePatterns.ToArray());
    }

    [Fact]
    public void Setup_FullExtractsTheSameBaselineAsSetup() {
        var root = Path.Combine(Path.GetTempPath(), $"biorand-setup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try {
            var builder = new PakFileBuilder();
            builder.AddEntry(RandomizerTestPaths.EthanInventoryPath, [1, 2, 3, 4]);
            builder.AddEntry(RandomizerTestPaths.ResourceItemSettingsPath, [5, 6]);
            builder.Save(Path.Combine(root, "re_chunk_000.pak"), CompressionKind.Zstd);
            var plain = Path.Combine(root, "plain");
            var full = Path.Combine(root, "full");

            Assert.Equal(0, new Re7RandomizerApp().Run(["setup", "-i", root, "-o", plain]));
            Assert.Equal(0, new Re7RandomizerApp().Run(["setup", "--full", "-i", root, "-o", full]));

            var plainFiles = ReadTree(plain);
            Assert.Equal(2, plainFiles.Count);
            Assert.Equal(plainFiles, ReadTree(full));
        } finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData("baseline.pak")]
    [InlineData("baseline")]
    [InlineData("--full", "baseline.pak")]
    [InlineData("--full", "baseline")]
    public void Setup_ClosesTheGamePak(params string[] options) {
        var root = Path.Combine(Path.GetTempPath(), $"biorand-setup-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try {
            var gamePak = Path.Combine(root, "re_chunk_000.pak");
            var builder = new PakFileBuilder();
            builder.AddEntry(RandomizerTestPaths.EthanInventoryPath, [1, 2, 3, 4]);
            builder.Save(gamePak, CompressionKind.Zstd);
            string[] args = ["setup", .. options[..^1], "-i", root, "-o", Path.Combine(root, "output", options[^1])];

            Assert.Equal(0, new Re7RandomizerApp().Run(args));

            Assert.Null(Record.Exception(() => OpenWithoutSharing(gamePak)));
        } finally { Directory.Delete(root, true); }
    }

    private static void OpenWithoutSharing(string path) {
        using var exclusive = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
    }

    private static SortedDictionary<string, string> ReadTree(string directory) {
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)) {
            files[Path.GetRelativePath(directory, file).Replace('\\', '/')] = Convert.ToHexString(File.ReadAllBytes(file));
        }

        return files;
    }
}
