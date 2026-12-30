using System.IO.Compression;
using System.Numerics;
using System.Text;
using BioRand.RE7.Extensions;
using BioRand.RE7.Modifiers;
using BioRand.RE7.Services;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.REE.Package;
using IntelOrca.Biohazard.REE.Rsz;
using BioRand.RE7;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public class BirdCageModifierTests {
    private static readonly string[] BirdCageScenePaths = [
        RandomizerTestPaths.BirdCageScenePath,
        "leveldesign/itemset/chapter3/mainhouse_hall/hard.scn".SceneFile(),
        "environment/scene/chapter4/c04_cottage.scn".SceneFile(),
        "leveldesign/itemset/chapter4/shipoutside/hard.scn".SceneFile(),
    ];

    [Fact]
    public void BirdCageModifier_MagnumOption_ChangesOnlyMagnumBirdCageRewards() {
        var fixture = new InMemoryModifierFixture().AddDefaultBirdCageScenes();

        using var result = fixture.Run<BirdCageModifier>(config => { config["random-bird-cage-magnum"] = true; });

        var before = RandomizerTestHelpers
            .GetBirdCageStates(result.ReadBeforeScene(RandomizerTestPaths.BirdCageScenePath))
            .Where(x => x.ItemId == "Magnum")
            .ToArray();
        var after = RandomizerTestHelpers
            .GetBirdCageStates(result.ReadAfterScene(RandomizerTestPaths.BirdCageScenePath))
            .Where(x => before.Select(b => b.ContainerGuid).Contains(x.ContainerGuid))
            .ToArray();

        Assert.True(result.WasFileModified(RandomizerTestPaths.BirdCageScenePath));
        Assert.NotEmpty(before);
        Assert.All(after, entry => {
            var original = before.Single(x => x.ContainerGuid == entry.ContainerGuid);
            Assert.NotEqual(original.ItemId, entry.ItemId);
        });
        foreach (var otherScene in BirdCageScenePaths.Skip(1)) {
            Assert.False(result.WasFileModified(otherScene));
        }
    }

    [Fact]
    public void BirdCageModifier_BothOptions_DoesNotDuplicateChangedRewards() {
        var fixture = new InMemoryModifierFixture().AddDefaultBirdCageScenes();

        using var result = fixture.Run<BirdCageModifier>(config => {
            config["random-bird-cage-magnum"] = true;
            config["random-bird-cage-drugs-coins"] = true;
        });

        var changed = GetChangedBirdCageStates(result);

        Assert.NotEmpty(changed);
        Assert.Equal(
            changed.Count,
            changed.Select(state => state.ItemId).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void BirdCageModifier_SkipsMadhouseScorpionKeyBirdCage() {
        var mainHallHardScene = BirdCageScenePaths[1];
        var fixture = new InMemoryModifierFixture().AddDefaultBirdCageScenes();

        using var result = fixture.Run<BirdCageModifier>(config => {
            config["random-bird-cage-magnum"] = true;
            config["random-bird-cage-drugs-coins"] = true;
        });

        var scorpionBefore = RandomizerTestHelpers.GetBirdCageStates(result.ReadBeforeScene(mainHallHardScene))
            .Single(state => state.ContainerGuid == InMemoryModifierFixture.MadhouseScorpionKeyBirdCageGuid);
        var scorpionAfter = RandomizerTestHelpers.GetBirdCageStates(result.ReadAfterScene(mainHallHardScene))
            .Single(state => state.ContainerGuid == InMemoryModifierFixture.MadhouseScorpionKeyBirdCageGuid);

        Assert.Equal(scorpionBefore, scorpionAfter);
    }

    [Fact]
    public void BirdCageModifier_SkipsAlreadyPlacedWeaponRewardsWhenAlternativesExist() {
        var fixture = new InMemoryModifierFixture().AddDefaultBirdCageScenes();

        using var result = fixture.Run<BirdCageModifier>(
            config => { config["random-bird-cage-drugs-coins"] = true; },
            prepareRandomizer: randomizer => {
                randomizer.GetService<ItemRandomizer>().MarkItemPlaced("MachineGun");
                randomizer.GetService<DynamicData>().SetData(
                    DynamicDataName.BirdCages,
                    Encoding.UTF8.GetBytes("""
                                           Enabled,ItemId,MinAmount,MaxAmount,CoinsMin,CoinsMax,InputItemIds
                                           true,MachineGun,1,1,7,7,Coin CoinOld
                                           true,MiaKnife,1,1,3,3,Coin CoinOld
                                           true,Herb,3,6,2,2,Coin CoinOld
                                           true,RemedyM,2,4,2,2,Coin CoinOld
                                           true,RemedyL,1,3,3,3,Coin CoinOld
                                           true,Gunpowder,3,6,2,2,Coin CoinOld
                                           true,ChemicalS,2,4,2,2,Coin CoinOld
                                           true,ShotgunBullet,8,12,3,3,Coin CoinOld
                                           true,HandgunBullet,15,25,2,2,Coin CoinOld
                                           true,HandgunBulletL,10,15,2,2,Coin CoinOld
                                           true,MagnumBullet,4,6,7,7,Coin CoinOld
                                           """));
            });

        var changed = GetChangedBirdCageStates(result);

        Assert.NotEmpty(changed);
        Assert.DoesNotContain(changed, state => state.ItemId == "MachineGun");
    }

    [Fact]
    public void BirdCageModifier_UsesConfiguredCoinRange() {
        var fixture = new InMemoryModifierFixture().AddDefaultBirdCageScenes();

        using var result = fixture.Run<BirdCageModifier>(
            config => { config["random-bird-cage-magnum"] = true; },
            prepareRandomizer: randomizer => {
                randomizer.GetService<DynamicData>().SetData(
                    DynamicDataName.BirdCages,
                    Encoding.UTF8.GetBytes("""
                                           Enabled,ItemId,MinAmount,MaxAmount,CoinsMin,CoinsMax,InputItemIds
                                           true,Herb,1,1,4,6,Coin CoinOld
                                           """));
            });

        var changed = GetChangedBirdCageStates(result);

        Assert.NotEmpty(changed);
        Assert.All(changed, state => {
            Assert.Equal("Herb", state.ItemId);
            Assert.InRange(state.CoinCount, 4, 6);
        });
    }

    [Fact]
    public void BirdCageModifier_BirthdaySkillRewards_UseOverlayVisuals() {
        var scenePath = BirdCageScenePaths[1];
        var fixture = new InMemoryModifierFixture().AddDefaultBirdCageScenes();

        using var result = fixture.Run<BirdCageModifier>(
            config => { config["random-bird-cage-drugs-coins"] = true; },
            prepareRandomizer: randomizer => {
                randomizer.GetService<DynamicData>().SetData(
                    DynamicDataName.BirdCages,
                    Encoding.UTF8.GetBytes("""
                                           Enabled,ItemId,MinAmount,MaxAmount,CoinsMin,CoinsMax,InputItemIds
                                           true,skl002,1,1,3,3,Coin CoinOld
                                           """));
            });

        var beforeScene = result.ReadBeforeScene(scenePath);
        var afterScene = result.ReadAfterScene(scenePath);
        var before = RandomizerTestHelpers.GetBirdCageStates(beforeScene)
            .ToDictionary(state => state.ContainerGuid);
        var changed = RandomizerTestHelpers.GetBirdCageStates(afterScene)
            .Where(state =>
                before.TryGetValue(state.ContainerGuid, out var beforeState) &&
                beforeState.ItemId != state.ItemId)
            .ToArray();
        Assert.True(BirthdaySkillVisuals.TryGetResources("skl002", out var visuals));

        Assert.NotEmpty(changed);
        Assert.All(changed, state => {
            Assert.Equal("skl002", state.ItemId);
            var mesh = GetBirdCageItemMesh(afterScene, state.ContainerGuid);
            var beforeTransform = GetBirdCageItemHolder(beforeScene, state.ContainerGuid)
                .FindComponent<GeneratedViaTransform>();
            var afterTransform = GetBirdCageItemHolder(afterScene, state.ContainerGuid)
                .FindComponent<GeneratedViaTransform>();

            Assert.Equal(visuals.Mesh, ((RszResourceNode)mesh["Mesh"]).Value);
            Assert.Equal(visuals.Material, ((RszResourceNode)mesh["Material"]).Value);
            Assert.NotNull(beforeTransform);
            Assert.NotNull(afterTransform);
            AssertQuaternionEquals(
                BirthdaySkillVisuals.CorrectRotation(beforeTransform!.Rotation),
                afterTransform!.Rotation);
        });
        Assert.Contains("natives/stm/props/sm9959_skillpatch02/sm9959_skillpatch02.mesh.220128762",
            result.AdditionalAssetFiles.Keys);
        Assert.Contains("natives/stm/props/sm9959_skillpatch02/skl002/skl002.mdf2.21",
            result.AdditionalAssetFiles.Keys);
        Assert.DoesNotContain(result.ChangedFiles.Keys, IsBirthdaySkillOverlayAsset);
        Assert.Equal(
            GetUsedSkillOverlayPaths(),
            result.AdditionalAssetFiles.Keys.Order(StringComparer.OrdinalIgnoreCase).ToArray());
    }

    [Fact]
    public void BirdCageModifier_BirthdaySkillRewards_IncludeAssetsInBothInstallationArchives() {
        var fixture = new InMemoryModifierFixture().AddDefaultBirdCageScenes();
        using var result = fixture.Run<BirdCageModifier>(
            config => { config["random-bird-cage-drugs-coins"] = true; },
            seed: 4342338,
            prepareRandomizer: randomizer => {
                randomizer.GetService<DynamicData>().SetData(
                    DynamicDataName.BirdCages,
                    Encoding.UTF8.GetBytes("""
                                           Enabled,ItemId,MinAmount,MaxAmount,CoinsMin,CoinsMax,InputItemIds
                                           true,skl002,1,1,3,3,Coin CoinOld
                                           """));
            });

        var output = result.BuildOutput();
        var overlayPath = "natives/stm/props/sm9959_skillpatch02/skl002/skl002.mdf2.21";
        var unusedOverlayPath = "natives/stm/props/sm9960_skillpatch03/skl003/skl003.mdf2.21";

        Assert.DoesNotContain(output.Assets, asset => asset.Key == "3-assets");

        using var patchZip = output.Assets.Single(asset => asset.Key == "1-patch").Data.Unzip();
        using var fluffyZip = output.Assets.Single(asset => asset.Key == "2-fluffy").Data.Unzip();
        using var patchPak = new PakFile(Assert.IsType<ZipArchiveEntry>(
            patchZip.GetEntry("re_chunk_000.pak.patch_001.pak")).GetBytes());
        var additionalPakEntry = patchZip.Entries.Single(entry => entry.Name == "re_chunk_000.pak.patch_002.pak");
        using var additionalPak = new PakFile(additionalPakEntry.GetBytes());

        Assert.Null(patchPak.GetEntryData(overlayPath));
        Assert.NotNull(additionalPak.GetEntryData(overlayPath));
        Assert.Null(additionalPak.GetEntryData(unusedOverlayPath));

        foreach (var path in GetUsedSkillOverlayPaths()) {
            var entry = fluffyZip.GetEntry(path);
            Assert.NotNull(entry);
            Assert.Equal(additionalPak.GetEntryData(path), entry.GetBytes());
        }
    }

    [Fact]
    public void BirdCageModifier_BirthdaySkillRewards_BundleAssetsWhenPreservingItemModels() {
        var fixture = new InMemoryModifierFixture().AddDefaultBirdCageScenes();
        using var result = fixture.Run<BirdCageModifier>(
            config => {
                config["random-bird-cage-drugs-coins"] = true;
                config["preserve-item-models"] = true;
            },
            seed: 4342338,
            prepareRandomizer: randomizer => {
                randomizer.GetService<DynamicData>().SetData(
                    DynamicDataName.BirdCages,
                    Encoding.UTF8.GetBytes("""
                                           Enabled,ItemId,MinAmount,MaxAmount,CoinsMin,CoinsMax,InputItemIds
                                           true,skl002,1,1,3,3,Coin CoinOld
                                           """));
            });

        var output = result.BuildOutput();
        Assert.DoesNotContain(output.Assets, asset => asset.Key == "3-assets");
        using var patchZip = output.Assets.Single(asset => asset.Key == "1-patch").Data.Unzip();
        using var assetsPak = new PakFile(Assert.IsType<ZipArchiveEntry>(
            patchZip.GetEntry("re_chunk_000.pak.patch_002.pak")).GetBytes());
        Assert.NotNull(assetsPak.GetEntryData("natives/stm/props/sm9959_skillpatch02/skl002/skl002.mdf2.21"));
    }

    private static List<BirdCageState> GetChangedBirdCageStates(InMemoryModifierRunResult result) {
        var changed = new List<BirdCageState>();
        foreach (var scenePath in BirdCageScenePaths) {
            var before = RandomizerTestHelpers.GetBirdCageStates(result.ReadBeforeScene(scenePath))
                .ToDictionary(state => state.ContainerGuid);
            var after = RandomizerTestHelpers.GetBirdCageStates(result.ReadAfterScene(scenePath));

            changed.AddRange(after.Where(state =>
                before.TryGetValue(state.ContainerGuid, out var beforeState) &&
                (beforeState.ItemId != state.ItemId ||
                 beforeState.ItemCount != state.ItemCount ||
                 beforeState.CoinCount != state.CoinCount)));
        }

        return changed;
    }

    private static RszObjectNode GetBirdCageItemMesh(RszScene scene, Guid containerGuid) {
        var itemHolder = GetBirdCageItemHolder(scene, containerGuid);
        var mesh = itemHolder.FindComponent("via.render.Mesh");
        Assert.NotNull(mesh);
        return mesh!;
    }

    private static RszGameObject GetBirdCageItemHolder(RszScene scene, Guid containerGuid) {
        var container = scene.FindGameObject(containerGuid);
        Assert.NotNull(container);
        return container!.Children.Single(child => child.FindComponent<app.Item>() != null);
    }

    private static bool IsBirthdaySkillOverlayAsset(string path)
        => path.StartsWith("natives/stm/props/sm995", StringComparison.OrdinalIgnoreCase) ||
           path.Equals("natives/stm/ui/ui0100/tex/ui0105_iam.tex.35", StringComparison.OrdinalIgnoreCase);

    private static string[] GetUsedSkillOverlayPaths() {
        using var zip = new ZipArchive(
            new MemoryStream(EmbeddedData.GetFile("silver_birthday_patches.zip")),
            ZipArchiveMode.Read);
        return zip.Entries
            .Where(entry => entry.Length != 0)
            .Select(entry => entry.FullName.Replace('\\', '/'))
            .Where(path => !path.Contains("/props/") || path.Contains("/skl002/") || path.EndsWith("/sm9959_skillpatch02.mesh.220128762"))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static void AssertQuaternionEquals(Quaternion expected, Quaternion actual) {
        if (Quaternion.Dot(expected, actual) < 0) {
            actual = new Quaternion(-actual.X, -actual.Y, -actual.Z, -actual.W);
        }

        Assert.InRange(MathF.Abs(actual.X - expected.X), 0, 0.0001f);
        Assert.InRange(MathF.Abs(actual.Y - expected.Y), 0, 0.0001f);
        Assert.InRange(MathF.Abs(actual.Z - expected.Z), 0, 0.0001f);
        Assert.InRange(MathF.Abs(actual.W - expected.W), 0, 0.0001f);
    }
}
