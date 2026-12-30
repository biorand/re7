namespace BioRand.RE7.Patches;

internal class JacksWelcomeToBioRandSevenSonAtticPunchPatch(IReeRandomizerContext context) : IPatch {
    public void Apply()
        => context.ApplyOverlay(context.GetSupplementFile("biorand_jack_attic_punch.zip")!);
}
