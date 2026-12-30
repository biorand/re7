using BioRand.RE7.Metadata;
using BioRand.RE7.Services;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Package;
using System.IO.Compression;

namespace BioRand.RE7.Tests;

[Trait("Category", "RequiresPak")]
public class RandomizerBirdCageBehaviorTests {
    private static readonly string[] BirdCageScenePaths = [
        "natives/stm/environment/scene/chapter3/c03_trailerhouse.scn.20",
        "natives/stm/leveldesign/itemset/chapter3/mainhouse_hall/hard.scn.20",
        "natives/stm/environment/scene/chapter4/c04_cottage.scn.20",
        "natives/stm/leveldesign/itemset/chapter4/shipoutside/hard.scn.20",
    ];

    [Fact]
    public void BirdCageModifier_BothOptions_DoesNotDuplicateChangedRewards() {
        using var result = RandomizerTest.RunState(config => {
            config["random-bird-cage-magnum"] = true;
            config["random-bird-cage-drugs-coins"] = true;
        });

        var changed = BirdCageScenePaths
            .SelectMany(path => {
                var before = RandomizerTestHelpers.GetBirdCageStates(result.ReadBeforeScene(path))
                    .ToDictionary(s => s.ContainerGuid);
                return RandomizerTestHelpers.GetBirdCageStates(result.ReadAfterScene(path))
                    .Where(s => before.TryGetValue(s.ContainerGuid, out var b) &&
                                (b.ItemId != s.ItemId || b.ItemCount != s.ItemCount || b.CoinCount != s.CoinCount));
            })
            .ToList();

        Assert.NotEmpty(changed);
        Assert.Equal(changed.Count, changed.Select(s => s.ItemId).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void BirdCageModifier_BirthdaySkillRewards_IncludeAssetsInBothInstallationArchives() {
        var configuration = RandomizerTest.CreateFeatureTestConfiguration(config => {
            config["random-bird-cage-drugs-coins"] = true;
        });
        var input = new RandomizerInput {
            Seed = 4342338,
            UserName = "behavior-tests",
            ProfileName = "Behavior Tests",
            ProfileAuthor = "xUnit",
            ProfileDescription = "Randomizer behavior test profile.",
            Configuration = configuration
        };
        using var randomizer = TestGenerator.Create(input, RandomizerTest.InputPakPath);
        randomizer.GetService<DynamicData>().SetData(
            DynamicDataName.BirdCages,
            System.Text.Encoding.UTF8.GetBytes("""
                Enabled,ItemId,MinAmount,MaxAmount,CoinsMin,CoinsMax,InputItemIds,Comment
                TRUE,skl002,1,1,3,5,Baroque PowerUpCoin RemedyL,Test Birthday skill reward
                """));

        var output = randomizer.Randomize();
        var overlayPath = "natives/stm/props/sm9959_skillpatch02/skl002/skl002.mdf2.21";
        var unusedOverlayPath = "natives/stm/props/sm9960_skillpatch03/skl003/skl003.mdf2.21";

        Assert.DoesNotContain(output.Assets, asset => asset.Key == "3-assets");

        using var patchZip = output.Assets.Single(asset => asset.Key == "1-patch").Data.Unzip();
        using var fluffyZip = output.Assets.Single(asset => asset.Key == "2-fluffy").Data.Unzip();
        using var patchPak = new PakFile(Assert.IsType<ZipArchiveEntry>(
            patchZip.GetEntry("re_chunk_000.pak.patch_001.pak")).GetBytes());
        using var additionalPak = new PakFile(patchZip.Entries
            .Single(entry => entry.Name == "re_chunk_000.pak.patch_002.pak").GetBytes());

        Assert.Null(patchPak.GetEntryData(overlayPath));
        Assert.NotNull(additionalPak.GetEntryData(overlayPath));
        Assert.Null(additionalPak.GetEntryData(unusedOverlayPath));
        Assert.Equal(additionalPak.GetEntryData(overlayPath), fluffyZip.GetEntry(overlayPath)!.GetBytes());
    }
}
