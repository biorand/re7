using IntelOrca.Biohazard.BioRand.REE;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.TrancePainting)]
internal class TrancePaintingModifier(IReeRandomizerContext context) : Modifier {
    public override void Apply(RandomizerLogger logger) {
        if (!string.Equals(context.GetConfigOption<string>("username"), "uhTrance",
                StringComparison.InvariantCultureIgnoreCase))
            return;

        context.ApplyOverlay(context.GetSupplementFile("trance_painting.zip")!);
    }
}
