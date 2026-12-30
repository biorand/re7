using BioRand.RE7.Modifiers;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal class StaticItemRandomizationService {
    private const string RandomizerKey = "modifier/static-items";

    public Rng Rng { get; }
    public RandomItemSettings RandomItemSettings { get; }

    public StaticItemRandomizationService(IReeRandomizerContext context) {
        Rng = context.GetRng(RandomizerKey);
        RandomItemSettings = new RandomItemSettings(){
            MinAmmoQuantity = context.GetConfigOption(ItemDropTableModifier.AmmoMinConfigKey, 0.1),
            MaxAmmoQuantity = context.GetConfigOption(ItemDropTableModifier.AmmoMaxConfigKey, 1.0),
            ItemRatioKeyFunc = id => context.GetConfigOption<double>($"item-drop-ratio-{ItemDrops.GetConfigId(id)}")
        };
    }
}