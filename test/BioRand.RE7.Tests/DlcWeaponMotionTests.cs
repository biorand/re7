using BioRand.RE7.Modifiers;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Animation;
using System.Text.RegularExpressions;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Services;

namespace BioRand.RE7.Tests;

public sealed class DlcWeaponMotionTests {
    private static readonly (long BankId, uint BankType, string Path)[] EthanLists = [
        (0, 0, "Animation/Player/pl0000/motlist/pl0000_Hands.motlist"),
        (0, 1, "Animation/Player/pl0000/motlist/pl0000_LArmDamage.motlist"),
        (0, 10, "Animation/Player/pl0000/motlist/pl0000_Ax.motlist"),
        (0, 20, "Animation/Player/pl0000/motlist/pl0000_CircularSaw.motlist"),
        (0, 30, "Animation/Player/pl0000/motlist/pl0000_Knife.motlist"),
        (0, 50, "Animation/Player/pl0000/motlist/pl0000_ChainSaw.motlist"),
        (0, 100, "Animation/Player/pl0000/motlist/pl0000_Handgun.motlist"),
        (0, 101, "Animation/Player/pl0000/motlist/pl0000_Handgun_Albert.motlist"),
        (0, 101, "Animation/Player/pl0000/motlist/pl0000_Handgun.motlist"),
        (0, 102, "Animation/Player/pl0000/motlist/pl0000_HyperBlaster.motlist"),
        (0, 102, "Animation/Player/pl0000/motlist/pl0000_Handgun.motlist"),
        (0, 103, "Animation/Player/pl0000/motlist/pl0000_BlueBlaster.motlist"),
        (0, 103, "Animation/Player/pl0000/motlist/pl0000_Handgun.motlist"),
        (0, 104, "Animation/Player/pl0000/motlist/pl0000_RedBlaster.motlist"),
        (0, 104, "Animation/Player/pl0000/motlist/pl0000_Handgun.motlist"),
        (0, 110, "Animation/Player/pl0000/motlist/pl0000_ShotGun.motlist"),
        (0, 120, "Animation/Player/pl0000/motlist/pl0000_MachineGun.motlist"),
        (0, 130, "Animation/Player/pl0000/motlist/pl0000_Magnum.motlist"),
        (0, 130, "Animation/Player/pl0000/motlist/pl0000_Handgun.motlist"),
        (0, 140, "Animation/Player/pl0000/motlist/pl0000_Cannon.motlist"),
        (0, 150, "Animation/Player/pl0000/motlist/pl0000_Burner.motlist"),
        (0, 160, "Animation/Player/pl0000/motlist/pl0000_ShotGunP.motlist"),
        (0, 200, "Animation/Player/pl0000/motlist/pl0000_Item.motlist"),
        (0, 230, "Animation/Player/pl0000/motlist/pl0000_LiquidBomb.motlist"),
        (0, 230, "Animation/Player/pl0000/motlist/pl0000_Item.motlist"),
        (0, 240, "Animation/Player/pl0000/motlist/pl0000_TimeBomb.motlist"),
        (0, 240, "Animation/Player/pl0000/motlist/pl0000_Item.motlist"),
        (1, 0, "Animation/Player/pl0000/motlist/pl0000_CamAdd.motlist"),
        (2, 0, "Animation/Player/pl0000/motlist/pl0000_AddBlend.motlist"),
    ];

    private static readonly (long BankId, uint BankType, string Path)[] ChrisLists = [
        (0, 0, "CH8/Animation/Player/pl1000/motlist/pl1000_Hands.motlist"),
        (0, 30, "CH8/Animation/Player/pl1000/motlist/pl1000_KnifeA.motlist"),
        (0, 100, "CH8/Animation/Player/pl1000/motlist/pl1000_HandgunA.motlist"),
        (0, 120, "CH8/Animation/Player/pl1000/motlist/pl1000_ShotgunA.motlist"),
        (0, 200, "CH8/Animation/Player/pl1000/motlist/pl1000_Item.motlist"),
        (1, 0, "CH8/Animation/Player/pl1000/motlist/pl1000_CamAdd.motlist"),
        (2, 0, "CH8/Animation/Player/pl1000/motlist/pl1000_AddBlend.motlist"),
        (0, 260, "CH8/Animation/Player/pl1000/motlist/pl1000_Grenadebomb.motlist"),
        (0, 260, "CH8/Animation/Player/pl1000/motlist/pl1000_Grenade.motlist"),
        (0, 270, "CH8/Animation/Player/pl1000/motlist/pl1000_Thermatebomb.motlist"),
        (0, 270, "CH8/Animation/Player/pl1000/motlist/pl1000_Grenade.motlist"),
        (0, 280, "CH8/Animation/Player/pl1000/motlist/pl1000_Stangrenadebomb.motlist"),
        (0, 280, "CH8/Animation/Player/pl1000/motlist/pl1000_Grenade.motlist"),
        (0, 105, "CH8/Animation/Player/pl1000/motlist/pl1000_VrHandgunA.motlist"),
        (0, 125, "CH8/Animation/Player/pl1000/motlist/pl1000_VrShotgunA.motlist"),
        (0, 35, "CH8/Animation/Player/pl1000/motlist/pl1000_VrKnifeA.motlist"),
        (0, 265, "CH8/Animation/Player/pl1000/motlist/pl1000_VrGrenadebomb.motlist"),
        (0, 265, "CH8/Animation/Player/pl1000/motlist/pl1000_VrGrenade.motlist"),
        (0, 275, "CH8/Animation/Player/pl1000/motlist/pl1000_VrThermatebomb.motlist"),
        (0, 275, "CH8/Animation/Player/pl1000/motlist/pl1000_VrGrenade.motlist"),
        (0, 285, "CH8/Animation/Player/pl1000/motlist/pl1000_VrStangrenadebomb.motlist"),
        (0, 285, "CH8/Animation/Player/pl1000/motlist/pl1000_VrGrenade.motlist"),
    ];

    private static readonly (long BankId, uint BankType, string Path)[] JoeLists = [
        (0, 0, "CH9/Animation/Player/pl9000/motlist/pl9000_Hands.motlist"),
        (0, 0, "CH9/Animation/Player/pl9000/motlist/pl9000_Hands_CarryZoe.motlist"),
        (0, 5, "CH9/Animation/Player/pl9000/motlist/pl9000_Knuckle.motlist"),
        (0, 6, "CH9/Animation/Player/pl9000/motlist/pl9000_GauntletR.motlist"),
        (0, 6, "CH9/Animation/Player/pl9000/motlist/pl9000_Knuckle.motlist"),
        (0, 7, "CH9/Animation/Player/pl9000/motlist/pl9000_Gauntlet.motlist"),
        (0, 7, "CH9/Animation/Player/pl9000/motlist/pl9000_Knuckle.motlist"),
        (0, 8, "CH9/Animation/Player/pl9000/motlist/pl9000_GauntletW.motlist"),
        (0, 8, "CH9/Animation/Player/pl9000/motlist/pl9000_Knuckle.motlist"),
        (0, 10, "CH9/Animation/Player/pl9000/motlist/pl9000_Hatchet.motlist"),
        (0, 110, "CH9/Animation/Player/pl9000/motlist/pl9000_ShotGun.motlist"),
        (0, 230, "CH9/Animation/Player/pl9000/motlist/pl9000_LiquidBomb.motlist"),
        (0, 230, "CH9/Animation/Player/pl9000/motlist/pl9000_Item.motlist"),
        (0, 300, "CH9/Animation/Player/pl9000/motlist/pl9000_NailKnife.motlist"),
        (0, 310, "CH9/Animation/Player/pl9000/motlist/pl9000_BangStick.motlist"),
        (1, 0, "CH9/Animation/Player/pl9000/motlist/pl9000_CamAdd.motlist"),
        (2, 0, "CH9/Animation/Player/pl9000/motlist/pl9000_AddBlend.motlist"),
    ];

    private static readonly uint[] ChrisVrBankTypes = [35, 105, 125, 265, 275, 285];

    [Fact]
    public void FillMissingSlots_KeepsTheTargetsListsAndTakesEachMissingSlotFromTheFirstDonorThatHasIt() {
        var ethan = Bank((0, 0, "pl0000_Hands"), (0, 10, "pl0000_Ax"), (0, 230, "pl0000_LiquidBomb"));
        var chris = Bank((0, 0, "pl1000_Hands"), (0, 260, "pl1000_Grenadebomb"), (0, 260, "pl1000_Grenade"));
        var joe = Bank((0, 0, "pl9000_Hands"), (0, 10, "pl9000_Hatchet"), (0, 260, "pl9000_Other"), (0, 300, "pl9000_NailKnife"));

        var merged = new MotbankFile(DlcWeaponMotions.FillMissingSlots(ethan, [260, 300], chris, joe));

        Assert.Equal(3, merged.Version);
        Assert.Equal(
            ["pl0000_Hands@0", "pl0000_Ax@10", "pl0000_LiquidBomb@230", "pl1000_Grenadebomb@260", "pl1000_Grenade@260", "pl9000_NailKnife@300"],
            merged.Items.Select(i => $"{i.Path}@{i.BankType}"));
    }

    [Fact]
    public void FillMissingSlots_NeverAddsToASlotTheTargetHas() {
        var ethan = Bank((0, 10, "pl0000_Ax"));
        var joe = Bank((0, 10, "pl9000_Hatchet"));

        var merged = new MotbankFile(DlcWeaponMotions.FillMissingSlots(ethan, [10], joe));

        Assert.Equal(["pl0000_Ax"], merged.Items.Select(i => i.Path));
    }

    [Fact]
    public void FillMissingSlots_SkipsSlotsNobodyAskedFor_AndOtherBankIds() {
        var ethan = Bank((0, 0, "pl0000_Hands"));
        var chris = Bank((0, 265, "pl1000_VrGrenadebomb"), (1, 260, "pl1000_CamAdd"), (0, 260, "pl1000_Grenadebomb"));

        var merged = new MotbankFile(DlcWeaponMotions.FillMissingSlots(ethan, [260], chris));

        Assert.Equal(["pl0000_Hands", "pl1000_Grenadebomb"], merged.Items.Select(i => i.Path));
    }

    [Fact]
    public void FillMissingSlots_ThrowsWhenNoBankHasAWantedSlot() {
        var ethan = Bank((0, 0, "pl0000_Hands"));
        var joe = Bank((0, 300, "pl9000_NailKnife"));

        var error = Assert.Throws<InvalidDataException>(() => DlcWeaponMotions.FillMissingSlots(ethan, [300, 310, 5], joe));

        Assert.Contains("5, 310", error.Message);
        Assert.DoesNotContain("300", error.Message);
    }

    [Fact]
    public void EthanBank_KeepsEveryOwnListInPlace_AndGainsOnlyTheDlcWeaponSlots() {
        var filled = Slots(Fill());

        Assert.Equal(EthanLists, filled.Take(EthanLists.Length));
        var added = filled.Skip(EthanLists.Length).Where(list => list.BankType != DlcWeaponMotions.ThorsHammerBankType).ToArray();
        Assert.Equal(
            ChrisLists.Concat(JoeLists).Where(list => list.BankId == 0 && DlcWeaponMotions.DonatedBankTypes.Contains(list.BankType)),
            added);
        Assert.Equal(DlcWeaponMotions.DonatedBankTypes.Order(), added.Select(list => list.BankType).Distinct().Order());
        Assert.DoesNotContain(added, list => EthanLists.Any(own => own.BankId == list.BankId && own.BankType == list.BankType));
    }

    [Fact]
    public void ThorsHammerSlot_PutsChrisShotgunListBeforeEthansMachineGunList() {
        var filled = Slots(Fill());

        Assert.Equal(
            [
                (0L, DlcWeaponMotions.ThorsHammerBankType, "CH8/Animation/Player/pl1000/motlist/pl1000_ShotgunA.motlist"),
                (0L, DlcWeaponMotions.ThorsHammerBankType, "Animation/Player/pl0000/motlist/pl0000_MachineGun.motlist"),
            ],
            filled.Skip(filled.Count - 2));
        Assert.Equal(
            "Animation/Player/pl0000/motlist/pl0000_MachineGun.motlist",
            Assert.Single(filled, list => list.BankType == DlcWeaponMotions.MachineGunBankType).Path);
    }

    [Fact]
    public void ThorsHammerSlot_ThrowsWhenABankHasNoMachineGunSlot() {
        var ethan = Bank((0, 120, "pl0000_MachineGun"));
        var chris = Bank((0, 100, "pl1000_HandgunA"));

        Assert.Throws<InvalidDataException>(() => DlcWeaponMotions.AddThorsHammerSlot(ethan, chris));
        Assert.Throws<InvalidDataException>(() => DlcWeaponMotions.AddThorsHammerSlot(chris, ethan));
    }

    [Fact]
    public void EthanBank_DoesNotTakeChrisVrSlots() {
        var filled = Slots(Fill());

        Assert.DoesNotContain(filled, list => ChrisVrBankTypes.Contains(list.BankType));
        Assert.DoesNotContain(filled, list => list.Path.Contains("Vr", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(10u, "Animation/Player/pl0000/motlist/pl0000_Ax.motlist")]
    [InlineData(110u, "Animation/Player/pl0000/motlist/pl0000_ShotGun.motlist")]
    [InlineData(230u, "Animation/Player/pl0000/motlist/pl0000_LiquidBomb.motlist")]
    public void EthanBank_KeepsItsOwnListWhereJoeHasTheSameSlot(uint bankType, string path) {
        var filled = Slots(Fill());

        Assert.Equal(path, filled.First(list => list.BankId == 0 && list.BankType == bankType).Path);
        Assert.DoesNotContain(filled, list => list.BankType == bankType && list.Path.StartsWith("CH9/", StringComparison.Ordinal));
    }

    [Fact]
    public void Fill_IsDeterministic_AndFillingTwiceChangesNothing() {
        var first = Fill();
        var second = Fill();
        var again = DlcWeaponMotions.AddThorsHammerSlot(
            DlcWeaponMotions.FillMissingSlots(first, DlcWeaponMotions.DonatedBankTypes, Bank(ChrisLists), Bank(JoeLists)),
            Bank(ChrisLists));

        Assert.Equal(first.ToArray(), second.ToArray());
        Assert.Equal(first.ToArray(), again.ToArray());
    }

    [Fact]
    public void EveryDonatedList_ShipsWithTheSeed() {
        var donated = Slots(Fill()).Skip(EthanLists.Length).Select(list => list.Path)
            .Where(path => !path.StartsWith("Animation/", StringComparison.Ordinal)).Distinct().ToArray();

        Assert.Equal(11, donated.Length);
        Assert.All(donated, path => Assert.Contains(
            $"natives/stm/{path.ToLowerInvariant()}.524", DlcCampaignWeapons.RequiredAssetPaths));
    }

    [Fact]
    public void BankTypes_CoverEveryCampaignWeaponEthanHasNoBankFor() {
        var withoutBank = DlcCampaignWeapons.Sources
            .Where(w => w.Adapter is not (DlcWeaponAdapter.Knife or DlcWeaponAdapter.Gun))
            .Select(w => w.WeaponId)
            .Append(50)
            .Order();

        Assert.Equal(withoutBank, DlcWeaponMotions.BankTypeByWeaponId.Keys);
        var ethanSlots = EthanLists.Where(list => list.BankId == 0).Select(list => list.BankType).ToHashSet();
        Assert.All(DlcWeaponMotions.BankTypeByWeaponId.Values, bankType => Assert.True(
            ethanSlots.Contains(bankType) || DlcWeaponMotions.DonatedBankTypes.Contains(bankType)
                || bankType == DlcWeaponMotions.ThorsHammerBankType,
            $"Bank type {bankType} is in neither Ethan's bank nor the donated slots."));
        Assert.All(
            DlcWeaponMotions.DonatedBankTypes.Where(bankType => bankType != 5),
            bankType => Assert.Contains(bankType, DlcWeaponMotions.BankTypeByWeaponId.Values));
    }

    [Fact]
    public void LuaBankTypes_MatchTheGenerator() {
        var module = File.ReadAllText(Path.Combine(
            RepoHygieneTests.FindRepoRoot(), "src", "BioRand.RE7", "data", "reframework", "autorun", "BioRand7", "dlc_weapon_player.lua"));
        var table = Regex.Match(module, @"local BANK_TYPES = \{(.*?)\n\}", RegexOptions.Singleline);
        Assert.True(table.Success, "dlc_weapon_player.lua has no BANK_TYPES table.");

        var lua = Regex.Matches(table.Groups[1].Value, @"\[(\d+)\] = \{ bank = (\d+),")
            .ToDictionary(match => int.Parse(match.Groups[1].Value), match => uint.Parse(match.Groups[2].Value));

        Assert.Equal(DlcWeaponMotions.BankTypeByWeaponId.OrderBy(x => x.Key), lua.OrderBy(x => x.Key));
    }

    [Fact]
    public void Manifest_NamesTheThreePlayerBanks_AndSetupExtractsThemOnlyForDlcWeapons() {
        string[] banks = [DlcWeaponMotions.EthanBankPath, DlcWeaponMotions.ChrisBankPath, DlcWeaponMotions.JoeBankPath];

        Assert.Equal(banks, DlcWeaponMotions.BankPaths);
        Assert.All(banks, path => Assert.Contains(path, DlcCampaignWeapons.BaselineAssetPaths));
        Assert.All(DlcCampaignWeapons.RequiredAssetPaths.Where(DlcBaselineAssets.IsReadByGenerator),
            path => Assert.Contains(path, DlcCampaignWeapons.BaselineAssetPaths));
        Assert.All(banks, path => Assert.DoesNotContain(path, DlcCampaignWeapons.RequiredAssetPaths));

        var withWeapons = new Re7Randomizer { SetupAssetPaths = DlcCampaignWeapons.BaselineAssetPaths };
        var plain = new Re7Randomizer();
        Assert.All(banks, path => {
            Assert.Contains(withWeapons.PakExtractFileNamePatterns, pattern => Regex.IsMatch(path, pattern));
            Assert.DoesNotContain(plain.PakExtractFileNamePatterns, pattern => Regex.IsMatch(path, pattern));
            Assert.Contains(path, withWeapons.PakList.Entries);
        });
    }

    [Fact]
    public void Modifier_WritesNothingWhenDlcCampaignWeaponsAreOff() {
        using var generator = CreateGenerator(enabled: false);
        AddBanks(generator);

        Apply(generator);

        Assert.Empty(generator.GetOutputFilesSnapshot());
    }

    [Fact]
    public void Modifier_WritesOnlyEthansBank_AndLeavesTheDonorsAlone() {
        using var generator = CreateGenerator(enabled: true);
        AddBanks(generator);

        Apply(generator);

        var written = Assert.Single(generator.GetOutputFilesSnapshot());
        Assert.Equal(DlcWeaponMotions.EthanBankPath, written.Key);
        Assert.Equal(Fill().ToArray(), written.Value);
        Assert.Equal(Bank(ChrisLists).ToArray(), generator.TryGetFile(DlcWeaponMotions.ChrisBankPath));
        Assert.Equal(Bank(JoeLists).ToArray(), generator.TryGetFile(DlcWeaponMotions.JoeBankPath));
    }

    [Fact]
    public void Modifier_LogsTheDlcSlotsEthanHasBeforeAndAfter() {
        using var generator = CreateGenerator(enabled: true);
        AddBanks(generator);
        var modifier = new DlcWeaponMotionModifier(generator);
        var before = new RandomizerLogger();
        var after = new RandomizerLogger();

        modifier.LogState(before);
        modifier.Apply(generator, new RandomizerLogger());
        modifier.LogState(after);

        Assert.Contains("DLC weapon motion slots: none", before.Output);
        Assert.Contains("DLC weapon motion slots: 5, 6, 7, 8, 260, 270, 280, 300, 310, 121", after.Output);
    }

    [Fact]
    public void Modifier_LogsNothingWhenDlcCampaignWeaponsAreOff() {
        using var generator = CreateGenerator(enabled: false);
        var logger = new RandomizerLogger();

        new DlcWeaponMotionModifier(generator).LogState(logger);

        Assert.DoesNotContain("motion", logger.Output);
    }

    [Theory]
    [InlineData(DlcWeaponMotions.EthanBankPath)]
    [InlineData(DlcWeaponMotions.ChrisBankPath)]
    [InlineData(DlcWeaponMotions.JoeBankPath)]
    public void Modifier_ThrowsWhenTheBaselineLacksABank(string missing) {
        using var generator = CreateGenerator(enabled: true);
        AddBanks(generator, missing);

        var error = Assert.Throws<RandomizerUserException>(() => Apply(generator));

        Assert.Contains(DlcBaselineAssets.SetupRequirement, error.Message);
        Assert.Contains(missing, error.Message);
        Assert.Empty(generator.GetOutputFilesSnapshot());
    }

    private static ReadOnlyMemory<byte> Fill()
        => DlcWeaponMotions.AddThorsHammerSlot(
            DlcWeaponMotions.FillMissingSlots(Bank(EthanLists), DlcWeaponMotions.DonatedBankTypes, Bank(ChrisLists), Bank(JoeLists)),
            Bank(ChrisLists));

    private static void Apply(Re7RandomizerGenerator generator)
        => new DlcWeaponMotionModifier(generator).Apply(generator, new RandomizerLogger());

    private static Re7RandomizerGenerator CreateGenerator(bool enabled)
        => TestGenerator.CreateWithoutGame(RandomizerTest.CreateFeatureTestConfiguration(
            configuration => configuration[DlcCampaignWeapons.ConfigKey] = enabled));

    private static void AddBanks(Re7RandomizerGenerator generator, string? except = null) {
        var banks = new Dictionary<string, (long, uint, string)[]> {
            [DlcWeaponMotions.EthanBankPath] = EthanLists,
            [DlcWeaponMotions.ChrisBankPath] = ChrisLists,
            [DlcWeaponMotions.JoeBankPath] = JoeLists,
        };
        foreach (var (path, lists) in banks.Where(bank => bank.Key != except))
            generator.SetAdditionalOutputAssetFile(path, Bank(lists).ToArray());
    }

    private static List<(long BankId, uint BankType, string Path)> Slots(ReadOnlyMemory<byte> data)
        => [.. new MotbankFile(data).Items.Select(i => (i.BankId, i.BankType, i.Path))];

    private static ReadOnlyMemory<byte> Bank(params (long BankId, uint BankType, string Path)[] lists) {
        var builder = new MotbankFile.Builder { Version = 3 };
        builder.Items.AddRange(lists.Select(list => new MotbankFile.MotlistItem {
            BankId = list.BankId,
            BankType = list.BankType,
            Path = list.Path,
        }));
        return builder.Build().Data;
    }
}
