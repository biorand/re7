using System.Collections.Immutable;
using IntelOrca.Biohazard.REE.Animation;

namespace BioRand.RE7.Metadata;

internal static class DlcWeaponMotions {
    public const string ManifestName = "dlc_weapon_motion_assets.txt";
    public const string EthanBankPath = "natives/stm/animation/player/pl0000/pl0000.motbank.3";
    public const string ChrisBankPath = "natives/stm/ch8/animation/player/pl1000/pl1000.motbank.3";
    public const string JoeBankPath = "natives/stm/ch9/animation/player/pl9000/pl9000.motbank.3";

    public static ImmutableArray<string> DonorBankPaths { get; } = [ChrisBankPath, JoeBankPath];

    public static ImmutableArray<string> BankPaths { get; } = [.. System.Text.Encoding.UTF8
        .GetString(EmbeddedData.GetFile(ManifestName))
        .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)];

    public static ImmutableArray<uint> DonatedBankTypes { get; } = [5, 6, 7, 8, 260, 270, 280, 300, 310];

    public const uint ThorsHammerBankType = 121;
    public const uint MachineGunBankType = 120;

    public static ImmutableSortedDictionary<int, uint> BankTypeByWeaponId { get; } = new Dictionary<int, uint> {
        [50] = ThorsHammerBankType,
        [58] = 260,
        [59] = 270,
        [60] = 280,
        [61] = 6,
        [62] = 7,
        [63] = 10,
        [64] = 300,
        [65] = 310,
        [66] = 230,
        [67] = 8,
    }.ToImmutableSortedDictionary();

    public static ReadOnlyMemory<byte> FillMissingSlots(
        ReadOnlyMemory<byte> target, IEnumerable<uint> bankTypes, params ReadOnlyMemory<byte>[] donors) {
        var builder = new MotbankFile.Builder(new MotbankFile(target));
        var wanted = bankTypes.ToHashSet();
        var slots = builder.Items.Select(SlotOf).ToHashSet();
        foreach (var donor in donors) {
            var added = new MotbankFile(donor).Items
                .Where(item => item.BankId == 0 && wanted.Contains(item.BankType) && !slots.Contains(SlotOf(item)))
                .ToList();
            builder.Items.AddRange(added);
            slots.UnionWith(added.Select(SlotOf));
        }

        var absent = wanted.Where(bankType => !slots.Contains((0, bankType))).Order().ToArray();
        if (absent.Length != 0)
            throw new InvalidDataException($"No motion bank has slot(s) {string.Join(", ", absent)}.");

        return builder.Build().Data;
    }

    public static ReadOnlyMemory<byte> AddThorsHammerSlot(ReadOnlyMemory<byte> target, ReadOnlyMemory<byte> chris) {
        var builder = new MotbankFile.Builder(new MotbankFile(target));
        if (builder.Items.Any(item => item.BankId == 0 && item.BankType == ThorsHammerBankType))
            return target;

        var lists = new[] { chris, target }
            .Select(bank => new MotbankFile(bank).Items.Where(item => item.BankId == 0 && item.BankType == MachineGunBankType).ToList())
            .ToArray();
        if (lists.Any(list => list.Count == 0))
            throw new InvalidDataException($"A motion bank has no slot {MachineGunBankType}.");

        builder.Items.AddRange(lists.SelectMany(list => list).Select(item => new MotbankFile.MotlistItem {
            BankId = item.BankId,
            BankType = ThorsHammerBankType,
            Path = item.Path,
        }));
        return builder.Build().Data;
    }

    public static IEnumerable<uint> BankTypesOf(ReadOnlyMemory<byte> bank)
        => new MotbankFile(bank).Items.Where(item => item.BankId == 0).Select(item => item.BankType).Distinct();

    private static (long BankId, uint BankType) SlotOf(MotbankFile.MotlistItem item) => (item.BankId, item.BankType);
}
