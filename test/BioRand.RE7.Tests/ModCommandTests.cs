using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Package;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Services;

namespace BioRand.RE7.Tests;

public class ModCommandTests {
    private const string LabName = "DLC Weapon Lab";

    [Fact]
    public void Mod_WithoutANameListsTheExportedMods() {
        Assert.Contains(Re7Randomizer.ExportedMods, mod => mod.Name == LabName && mod.FileName == "dlc-weapon-lab");
        Assert.Equal(2, new Re7RandomizerApp().Run(["mod"]));
    }

    [Fact]
    public void Mod_UnknownNameFails() {
        Assert.Equal(1, new Re7RandomizerApp().Run(["mod", "-m", "no such mod", "-i", "unused", "-o", "unused"]));
    }

    [Fact]
    public void ExportMod_AppliesThePatchToAGameInstallation() {
        var root = Path.Combine(Path.GetTempPath(), $"biorand-mod-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try {
            var builder = new PakFileBuilder();
            var present = DlcCampaignWeapons.RequiredAssetPaths[0];
            builder.AddEntry(present, [1, 2, 3]);
            builder.Save(Path.Combine(root, "re_chunk_000.pak"), CompressionKind.Zstd);

            var error = Assert.Throws<RandomizerUserException>(() => Re7Randomizer.ExportMod(root, LabName));
            Assert.Contains("DLC Weapon Lab requires installed Not a Hero and End of Zoe assets", error.Message);
            Assert.DoesNotContain(present, error.Message);
        } finally { Directory.Delete(root, true); }
    }
}
