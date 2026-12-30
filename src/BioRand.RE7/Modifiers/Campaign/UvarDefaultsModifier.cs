using app;
using BioRand.RE7.Services;
using IntelOrca.Biohazard.BioRand.REE;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.UvarDefaults)]
internal class UvarDefaultsModifier : Modifier {
    internal const string UnlockCraftingFromStartConfigKey = "recipes-unlock-from-start";
    internal static readonly Guid UnlockedDictionaryCombine = new("419a0691-1219-4447-b927-e31ac6e35486");

    private static readonly Guid[] CombineFlags = [
        new("38208fea-638c-4d54-ac9c-8d05a31436dd"),
        new("d5c61cc1-5fc3-42bd-a247-a0673c3dc1b8"),
        new("d8e59fe1-a257-4a78-8574-d20f5ad35e1d"),
        new("66203bf4-f916-42bc-af44-05990479f5e6"),
        new("5135aae4-9684-45b3-bd37-9edfbceaf054"),
        new("c4256fad-6e47-44e7-9736-54868dfd4214"),
        new("2d37e99b-b701-4f78-b0a7-1c7c7bc3df68"),
        new("79aba106-1ebe-44ca-93f3-9ee34b118137"),
        new("eab670f7-4475-4258-b900-cbe91664c9a3"),
    ];

    private static readonly Guid[] CombineMenuFlags = [
        new("b92f584f-c686-480c-9ca5-27048348efa5"),
        new("0ab3a430-7183-4863-b8e3-5b8f4bdee557"),
    ];

    private readonly IReeRandomizerContext _context;

    public UvarDefaultsModifier(IReeRandomizerContext context) {
        _context = context;
    }

    private bool UnlocksRecipesFromStart
        => !_context.DebugRecipes.Enabled && _context.GetConfigOption<bool>(UnlockCraftingFromStartConfigKey);

    private bool DiscoversEveryRecipe => _context.DebugRecipes.Enabled || UnlocksRecipesFromStart;

    public override void LogState(RandomizerLogger logger)
        => logger.LogLine($"Recipes discovered from the start: {DiscoversEveryRecipe}");

    public override void Apply(RandomizerLogger logger) {
        var flags = _context.GetService<FlagService>();
        if (UnlocksRecipesFromStart) {
            foreach (var flag in CombineFlags.Concat(CombineMenuFlags)) {
                flags.SetFlag(flag, true);
            }
        }

        if (DiscoversEveryRecipe) {
            var rows = _context.DeserializeUserFile<DictionaryCombineData>(RecipeModifier.DictionaryCombineDataPath)
                ._Datas.Count;
            var mask = GetDiscoveryMask(rows);
            flags.SetUInt32(UnlockedDictionaryCombine, mask);
            logger.LogLine($"Discovered {rows} combine dictionary rows (mask 0x{mask:X}).");
        }
    }

    internal static uint GetDiscoveryMask(int rows) {
        if (rows is < 0 or > RecipeModifier.MaxRecipeCount) {
            throw new ArgumentOutOfRangeException(nameof(rows), rows, "The combine dictionary holds 0 to 20 rows.");
        }

        return (1u << rows) - 1;
    }
}
