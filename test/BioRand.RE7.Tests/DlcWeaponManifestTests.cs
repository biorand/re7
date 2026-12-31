using BioRand.RE7.Commands;
using IntelOrca.Biohazard.REE.Package;
using System.Text;
using BioRand.RE7.Metadata;
using BioRand.RE7.Services;

namespace BioRand.RE7.Tests;

public sealed class DlcWeaponManifestTests {
    [Fact]
    [Trait("Category", "RequiresPak")]
    public void EmbeddedManifests_ContainEveryResolvedDlcWeaponDependency() {
        using var pak = new PakFile(RandomizerTest.InputPakPath);
        var result = DlcWeaponManifestGenerator.Collect(pak);

        Assert.True(
            result.UnresolvedReferences.IsEmpty,
            "Unresolved DLC weapon references:" + Environment.NewLine + string.Join(Environment.NewLine, result.UnresolvedReferences));

        foreach (var name in DlcWeaponManifestGenerator.ManifestNames) {
            var embedded = Encoding.UTF8.GetString(EmbeddedData.GetFile(name))
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(embedded.Order(StringComparer.Ordinal), embedded);
            Assert.Equal(embedded.Length, embedded.Distinct(StringComparer.OrdinalIgnoreCase).Count());

            var embeddedSet = embedded.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var missing = result.Manifests[name].Where(path => !embeddedSet.Contains(path)).ToArray();
            Assert.True(
                missing.Length == 0,
                $"{name} is missing {missing.Length} resolved dependency(s):" + Environment.NewLine + string.Join(Environment.NewLine, missing));
        }

        var requiredSet = DlcCampaignWeapons.RequiredAssetPaths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missingFromUnion = result.AllAssets.Where(path => !requiredSet.Contains(path)).ToArray();
        Assert.True(
            missingFromUnion.Length == 0,
            $"DlcCampaignWeapons.RequiredAssetPaths is missing {missingFromUnion.Length} resolved dependency(s):"
            + Environment.NewLine + string.Join(Environment.NewLine, missingFromUnion));
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void Generator_IsDeterministicAcrossRuns() {
        using var pak = new PakFile(RandomizerTest.InputPakPath);
        var first = DlcWeaponManifestGenerator.Collect(pak);
        var second = DlcWeaponManifestGenerator.Collect(pak);

        Assert.Equal<string>(first.UnresolvedReferences, second.UnresolvedReferences);
        Assert.Equal<string>(first.UnreadableAssets, second.UnreadableAssets);
        Assert.Equal<string>(first.AllAssets, second.AllAssets);
        foreach (var name in DlcWeaponManifestGenerator.ManifestNames) {
            Assert.Equal<string>(first.Manifests[name], second.Manifests[name]);
        }
    }

    [Fact]
    public void ExtractUtf16Paths_FindsSoundBankAndMaterialReferences() {
        var payload = new List<byte>();
        payload.AddRange([0x01, 0x02, 0x00, 0x00]);
        payload.AddRange(Encoding.Unicode.GetBytes("@Sound/Wwise/chp8_wp1330.bnk"));
        payload.AddRange([0x00, 0x00]);
        payload.AddRange(Encoding.Unicode.GetBytes("CH8/Weapon/wp1330_ChrisShotgun/wp1330_ChrisShotgun01A_ALBM.tex"));
        payload.AddRange([0x00, 0x00]);

        var paths = DlcWeaponManifestGenerator.ExtractUtf16Paths([.. payload]);

        Assert.Contains("@Sound/Wwise/chp8_wp1330.bnk", paths);
        Assert.Contains("CH8/Weapon/wp1330_ChrisShotgun/wp1330_ChrisShotgun01A_ALBM.tex", paths);
    }

    [Fact]
    public void PakPathResolver_ResolvesUnversionedSoundBanksAndStreamingCounterparts() {
        var pakList = new PakList([
            "natives/stm/sound/wwise/chp8_wp1330.bnk.2.stm",
            "natives/stm/ch8/weapon/wp1330_chrisshotgun/wp1330_albm.tex.35",
            "natives/stm/streaming/ch8/weapon/wp1330_chrisshotgun/wp1330_albm.tex.35",
        ]);
        var resolver = new DlcWeaponManifestGenerator.PakPathResolver(pakList);

        Assert.Equal(
            "natives/stm/sound/wwise/chp8_wp1330.bnk.2.stm",
            resolver.Resolve("@Sound/Wwise/chp8_wp1330.bnk"));
        Assert.Equal(
            "natives/stm/ch8/weapon/wp1330_chrisshotgun/wp1330_albm.tex.35",
            resolver.Resolve(@"CH8\Weapon\wp1330_ChrisShotgun\wp1330_albm.tex"));
        Assert.Equal(
            "natives/stm/streaming/ch8/weapon/wp1330_chrisshotgun/wp1330_albm.tex.35",
            resolver.ResolveStreamingCounterpart("natives/stm/ch8/weapon/wp1330_chrisshotgun/wp1330_albm.tex.35"));
        Assert.Null(resolver.Resolve("CH8/Does/Not/Exist.mesh"));
    }

    [Fact]
    public void UpdateDlcWeaponManifestsCommand_RejectsMissingInput() {
        var error = new StringWriter();
        var exception = Assert.Throws<Spectre.Console.Cli.CommandRuntimeException>(
            () => new Re7RandomizerApp().Run([UpdateDlcWeaponManifestsCommand.Name], error));

        Assert.Contains("Input path", exception.Message);
    }
}
