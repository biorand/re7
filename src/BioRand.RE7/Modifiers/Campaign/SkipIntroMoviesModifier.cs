using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Rsz;
using System.Collections.Immutable;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.SkipIntroMovies)]
internal sealed class SkipIntroMoviesModifier(IReeRandomizerContext context) : Modifier {
    internal const string ConfigKey = "skip-intro-movies";

    internal static readonly string BootFlowScenePath = "scenes/bootflow/bootflow.scn".SceneFile();
    internal static readonly string MainMenuScenePath = "scenes/mainmenu/mainmenu.scn".SceneFile();

    internal static readonly ImmutableArray<string> SplashPrefabPaths = [
        .. new[] { "titleflow00", "titleflow00_pc", "titleflow01", "titleflow01_pc", "titleflow02", "titleflow02_pc" }
            .Select(name => $"natives/stm/ui/ui4000/gui/{name}.pfb.{FileVersions.PfbFileVersion}"),
    ];

    private const string VideoControlType = "app.VideoControl";
    private const string LogoSoundType = "app.WwiseReLogo";
    private const string SplashSlideType = "via.gui.SystemImageSlide";
    private const string SplashSlideList = "FadeTextureList";

    private bool Enabled => context.GetConfigOption(ConfigKey, false);

    public override void LogState(RandomizerLogger logger)
        => logger.LogLine($"Skip intro movies: {Enabled}");

    public override void Apply(RandomizerLogger logger) {
        if (!Enabled)
            return;

        DisableMovie(BootFlowScenePath, expectedLogoSounds: 1);
        DisableMovie(MainMenuScenePath, expectedLogoSounds: 0);
        foreach (var path in SplashPrefabPaths)
            RemoveSplashImages(path);

        logger.LogLine("Disabled the boot logo movie, the title movie and the splash images.");
    }

    private void DisableMovie(string path, int expectedLogoSounds) {
        var videoControls = 0;
        var logoSounds = 0;
        var file = context.GetScnFile(path).ToBuilder(context.TypeRepository);
        file.Scene = file.Scene.Visit(node => {
            if (node is not RszObjectNode component)
                return node;

            if (component.Type.Name == VideoControlType) {
                videoControls++;
                return component
                    .Set("Enabled", false)
                    .Set("VideoType", 0)
                    .SetField("WwiseContainerObj", Guid.Empty);
            }

            if (component.Type.Name == LogoSoundType) {
                logoSounds++;
                return component.Set("Enabled", false);
            }

            return node;
        });

        if (videoControls != 1 || logoSounds != expectedLogoSounds) {
            throw new RandomizerUserException(
                $"Expected one movie and {expectedLogoSounds} logo sound(s) in '{path}', " +
                $"found {videoControls} and {logoSounds}.");
        }

        context.SetScnFile(path, file.Build());
    }

    private void RemoveSplashImages(string path) {
        var slides = 0;
        var prefab = context.GetPfbFile(path).ToBuilder(context.TypeRepository);
        prefab.Scene = prefab.Scene.Visit(node => {
            if (node is not RszObjectNode component || component.Type.Name != SplashSlideType)
                return node;

            slides++;
            var images = (RszArrayNode)component[SplashSlideList];
            return component.SetField(SplashSlideList, new RszArrayNode(images.Type, []));
        });

        if (slides != 1)
            throw new RandomizerUserException($"Expected one splash slide show in '{path}', found {slides}.");

        context.SetPfbFile(path, prefab.RebuildResources().Build());
    }
}
