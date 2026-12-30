using BioRand.RE7.Modifiers;
using IntelOrca.Biohazard.BioRand;
using System.Collections.Immutable;

namespace BioRand.RE7;

internal static class FastTestPreset {
    public const string Flag = "--fast-test";

    public static readonly ImmutableArray<string> Options = [
        SkipIntroMoviesModifier.ConfigKey,
        Re7RandomizerGenerator.SkipTitlePromptConfigKey,
        SkipCarDriveIntroModifier.ConfigKey,
        Re7RandomizerGenerator.SkipCutscenesConfigKey,
    ];

    public static void Apply(RandomizerConfiguration configuration) {
        foreach (var option in Options) {
            configuration[option] = true;
        }
    }
}
