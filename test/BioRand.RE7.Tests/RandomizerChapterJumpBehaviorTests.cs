using BioRand.RE7.Modifiers;
using Enums.app.GameManager;

namespace BioRand.RE7.Tests;

[Trait("Category", "RequiresPak")]
public class RandomizerChapterJumpBehaviorTests {
    [Fact]
    public void ChapterJumpData_StartChapterMainHouse_ChangesGuestHouseJumpToChapter3() {
        using var result = RandomizerTest.RunState(config => {
            config[ChapterJumpDataModifier.StartChapterConfigKey] = "Main House";
        });

        var before = RandomizerTestHelpers.GetChapterJump(
            result.ReadBeforeScene(RandomizerTestPaths.ChapterJumpScenePath), RandomizerTestPaths.GuestHouseJumpGuid);
        var after = RandomizerTestHelpers.GetChapterJump(
            result.ReadAfterScene(RandomizerTestPaths.ChapterJumpScenePath), RandomizerTestPaths.GuestHouseJumpGuid);

        Assert.True(result.WasFileModified(RandomizerTestPaths.ChapterJumpScenePath));
        Assert.Equal(ChapterNo.Chapter1, before.JumpChapter);
        Assert.Equal(ChapterNo.Chapter3, after.JumpChapter);
    }
}
