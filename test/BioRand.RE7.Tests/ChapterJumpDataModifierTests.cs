using BioRand.RE7.Modifiers;
using BioRand.RE7.Tests.TestInfrastructure;
using Enums.app.GameManager;
using IntelOrca.Biohazard.BioRand;

namespace BioRand.RE7.Tests;

public class ChapterJumpDataModifierTests {
    [Fact]
    public void ChapterJumpData_StartChapterNormal_DoesNotModifyScene() {
        var fixture = new InMemoryModifierFixture().AddChapterJumpScene();

        using var result = fixture.Run<ChapterJumpDataModifier>(config => { config["start-chapter"] = "Normal"; });

        var after = RandomizerTestHelpers.GetChapterJump(
            result.ReadAfterScene(RandomizerTestPaths.ChapterJumpScenePath), RandomizerTestPaths.GuestHouseJumpGuid);

        Assert.False(result.WasFileModified(RandomizerTestPaths.ChapterJumpScenePath));
        Assert.Equal(ChapterNo.Chapter1, after.JumpChapter);
    }

    [Fact]
    public void ChapterJumpData_StartChapterMainHouse_ChangesGuestHouseJumpToChapter3() {
        var fixture = new InMemoryModifierFixture().AddChapterJumpScene();

        using var result = fixture.Run<ChapterJumpDataModifier>(config => { config["start-chapter"] = "Main House"; });

        var before = RandomizerTestHelpers.GetChapterJump(
            result.ReadBeforeScene(RandomizerTestPaths.ChapterJumpScenePath), RandomizerTestPaths.GuestHouseJumpGuid);
        var after = RandomizerTestHelpers.GetChapterJump(
            result.ReadAfterScene(RandomizerTestPaths.ChapterJumpScenePath), RandomizerTestPaths.GuestHouseJumpGuid);

        Assert.True(result.WasFileModified(RandomizerTestPaths.ChapterJumpScenePath));
        Assert.Equal(ChapterNo.Chapter1, before.JumpChapter);
        Assert.Equal(ChapterNo.Chapter3, after.JumpChapter);
    }

    [Fact]
    public void ChapterJumpData_StartChapterWreckedShip_ChangesGuestHouseJumpToChapter4() {
        var fixture = new InMemoryModifierFixture().AddChapterJumpScene();

        using var result = fixture.Run<ChapterJumpDataModifier>(config => { config["start-chapter"] = "Wrecked Ship"; });

        var before = RandomizerTestHelpers.GetChapterJump(
            result.ReadBeforeScene(RandomizerTestPaths.ChapterJumpScenePath), RandomizerTestPaths.GuestHouseJumpGuid);
        var after = RandomizerTestHelpers.GetChapterJump(
            result.ReadAfterScene(RandomizerTestPaths.ChapterJumpScenePath), RandomizerTestPaths.GuestHouseJumpGuid);

        Assert.True(result.WasFileModified(RandomizerTestPaths.ChapterJumpScenePath));
        Assert.Equal(ChapterNo.Chapter1, before.JumpChapter);
        Assert.Equal(ChapterNo.Chapter4, after.JumpChapter);
    }

    [Theory]
    [InlineData("Normal", false)]
    [InlineData("Normal", true)]
    [InlineData("Main House", false)]
    public void ChapterShuffle_RejectsUnsafeLegacyProfiles(string start, bool footage) {
        var fixture = new InMemoryModifierFixture().AddChapterJumpScene();

        var error = Assert.Throws<RandomizerUserException>(() => {
            using var result = fixture.Run<ChapterJumpDataModifier>(config => {
                config["start-chapter"] = start;
                config["shuffle-chapters"] = true;
                config["shuffle-chapters-with-ff"] = footage;
            });
        });
        Assert.Contains("VHS returns", error.Message);
    }

    [Fact]
    public void ChapterJumpData_LogState_LogsJumpPositionAndChapter() {
        var fixture = new InMemoryModifierFixture().AddChapterJumpScene();

        using var result = fixture.Run<ChapterJumpDataModifier>(includeLogState: true);

        Assert.Contains("ChapterJumpData_c01", result.ProcessLog);
        Assert.False(result.WasFileModified(RandomizerTestPaths.ChapterJumpScenePath));
    }
}
