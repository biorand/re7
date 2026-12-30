using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Rsz;

namespace BioRand.RE7.Scenes;

internal static class SceneExtensions {
    public static SceneScope Scenes(this Re7RandomizerGenerator randomizer) => randomizer.SceneScope;

    public static SceneScope Scenes(this IReeRandomizerContext context) =>
        (context as Re7RandomizerGenerator)?.SceneScope
        ?? throw new InvalidOperationException("The RE7 randomizer needs a Re7RandomizerGenerator context.");

    public static void EditScene(this IReeRandomizerContext context, string path, Action<SceneSession> edit) {
        var scenes = context.Scenes();
        if (!scenes.Exists(path))
            throw new RandomizerUserException($"Unable to find file '{path}'.");
        var session = scenes.Open(path);
        edit(session);
    }

    public static void EditScene(this IReeRandomizerContext context, string path, Func<RszScene, RszScene> edit) {
        if (context is Re7RandomizerGenerator randomizer) {
            var scenes = randomizer.SceneScope;
            if (!scenes.Exists(path))
                throw new RandomizerUserException($"Unable to find file '{path}'.");
            scenes.Open(path).Edit(edit);
            return;
        }
        var builder = context.GetScnFile(path).ToBuilder(context.TypeRepository);
        builder.Scene = edit(builder.Scene);
        context.SetScnFile(path, builder.RebuildResources().Build());
    }

    public static void EditScene(this SceneScope scenes, string path, Action<SceneSession> edit) {
        var session = scenes.Open(path);
        edit(session);
        session.Commit();
    }
}
