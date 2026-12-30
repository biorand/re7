using IntelOrca.Biohazard.BioRand;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;

namespace BioRand.RE7.Services;

internal sealed class DlcCampaignWeaponImport(IReeRandomizerContext context) {
    public void Apply() {
        var missing = DlcCampaignWeapons.BaselineAssetPaths.Where(path => context.TryGetFile(path) == null).ToArray();
        if (missing.Length != 0)
            throw new RandomizerUserException($"DLC campaign weapons require an updated baseline built with setup --dlc-weapons from an installation containing Not a Hero and End of Zoe. Missing {missing.Length} resource(s), first: {missing[0]}");
        var selectable = DlcCampaignWeapons.GetSelectableSources(context);
        if (selectable.IsEmpty) return;
        new DlcWeaponImporter(context).Apply(selectable, isolateParameters: true);
        DlcCampaignWeapons.ApplyDefaultBalance(context);
    }
}
