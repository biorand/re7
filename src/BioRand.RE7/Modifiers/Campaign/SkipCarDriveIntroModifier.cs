using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Rsz;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.SkipCarDriveIntro)]
internal sealed class SkipCarDriveIntroModifier(IReeRandomizerContext context) : Modifier {
    internal const string ConfigKey = "skip-car-drive-intro";
    internal const string MovieScene = "Scenes/Chapter/Chapter1/BirdeyeViewMovie.scn";
    internal const string ArrivalScene = "Scenes/Chapter/openingcar.scn";

    internal static readonly string ChapterScenePath = "scenes/chapter/chapter1.scn".SceneFile();

    private const string FolderScene = "ScenePath";

    private bool Enabled => context.GetConfigOption(ConfigKey, false);

    public override void LogState(RandomizerLogger logger)
        => logger.LogLine($"Skip car-drive intro: {Enabled}");

    public override void Apply(RandomizerLogger logger) {
        if (!Enabled)
            return;

        var folders = 0;
        var chapter = context.GetScnFile(ChapterScenePath).ToBuilder(context.TypeRepository);
        chapter.Scene = chapter.Scene.Visit(node => {
            if (node is not RszFolder folder || folder.Settings[FolderScene] is not RszResourceNode scene ||
                !string.Equals(scene.Value, MovieScene, StringComparison.OrdinalIgnoreCase)) {
                return node;
            }

            folders++;
            return folder.WithSettings(folder.Settings.SetField(FolderScene, new RszResourceNode(ArrivalScene)));
        });

        var resource = chapter.Resources.FindIndex(
            path => string.Equals(path, MovieScene, StringComparison.OrdinalIgnoreCase));
        if (folders != 1 || resource == -1) {
            throw new RandomizerUserException(
                $"Expected one car-drive movie folder and its resource in '{ChapterScenePath}', " +
                $"found {folders} folder(s) and {(resource == -1 ? "no" : "one")} resource.");
        }

        chapter.Resources[resource] = ArrivalScene;
        context.SetScnFile(ChapterScenePath, chapter.Build());
        logger.LogLine("Replaced the car-drive movie scene with the arrival scene.");
    }
}
