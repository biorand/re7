using IntelOrca.Biohazard.BioRand;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal sealed class DlcEnemyAssetImport(IReeRandomizerContext context) {
    public void Apply() {
        var missing = DlcEnemies.BaselineAssetPaths.Where(path => context.TryGetFile(path) == null).ToArray();
        if (missing.Length != 0) {
            throw new RandomizerUserException(
                $"DLC campaign enemies require {DlcBaselineAssets.SetupRequirement}. Missing {missing.Length} resource(s), first: {missing[0]}");
        }
    }
}
