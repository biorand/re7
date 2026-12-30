using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Services;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.DlcWeaponMotion)]
internal class DlcWeaponMotionModifier(IReeRandomizerContext context) : Modifier {
    private bool Enabled => DlcCampaignWeapons.HasSelectableWeapons(context);

    public override void LogState(RandomizerLogger logger) {
        if (!Enabled || context.TryGetFile(DlcWeaponMotions.EthanBankPath) is not { } bank)
            return;

        var present = DlcWeaponMotions.DonatedBankTypes.Append(DlcWeaponMotions.ThorsHammerBankType)
            .Intersect(DlcWeaponMotions.BankTypesOf(bank)).ToArray();
        logger.LogLine($"DLC weapon motion slots: {(present.Length == 0 ? "none" : string.Join(", ", present))}");
    }

    public override void Apply(RandomizerLogger logger) {
        if (!Enabled)
            return;

        var target = ReadBank(DlcWeaponMotions.EthanBankPath);
        var donors = DlcWeaponMotions.DonorBankPaths.Select(ReadBank).ToArray();
        var filled = DlcWeaponMotions.AddThorsHammerSlot(
            DlcWeaponMotions.FillMissingSlots(target, DlcWeaponMotions.DonatedBankTypes, donors),
            ReadBank(DlcWeaponMotions.ChrisBankPath));
        context.SetFile(DlcWeaponMotions.EthanBankPath, filled.ToArray());
        logger.LogLine($"Filled the missing slots of {DlcWeaponMotions.EthanBankPath}");
    }

    private ReadOnlyMemory<byte> ReadBank(string path)
        => context.TryGetFile(path) ?? throw new RandomizerUserException(
            $"DLC campaign weapons require an updated baseline built with setup --dlc-weapons from an installation containing Not a Hero and End of Zoe. Missing: {path}");
}
