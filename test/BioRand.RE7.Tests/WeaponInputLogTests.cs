using BioRand.RE7.Modifiers;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Rsz;
using System.Buffers.Binary;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Services;

namespace BioRand.RE7.Tests;

public class WeaponInputLogTests {
    private static readonly WeaponDefinition[] Guns = [
        .. WeaponDefinitionRepository.Default.WeaponDefinitions.Where(definition => !string.IsNullOrEmpty(definition.UserParamsPath)),
    ];

    private static readonly WeaponDefinition[] DlcGuns = [.. Guns.Where(IsDlcCampaignWeapon)];
    private static readonly WeaponDefinition[] BaseGuns = [.. Guns.Where(gun => !IsDlcCampaignWeapon(gun))];

    [Fact]
    public void InputLog_ListsEveryDlcGunTheImportWrote() {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(dlcWeapons: true));
        WriteParameters(generator, Guns, maxLoadNum: 7);

        var log = LogState(generator);

        Assert.True(DlcGuns.Length >= 2, "The DLC campaign weapons include several guns.");
        Assert.All(DlcGuns, gun => Assert.Contains($"[{gun.UserParamsPath}] {gun.Name}: 7 max. bullets", log, StringComparison.Ordinal));
        Assert.All(Guns, gun => Assert.Contains($"[{gun.UserParamsPath}]", log, StringComparison.Ordinal));
    }

    [Fact]
    public void InputLog_FailsRatherThanSkipADlcGunWithoutParameters() {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(dlcWeapons: true));
        WriteParameters(generator, BaseGuns, maxLoadNum: 7);

        Assert.ThrowsAny<Exception>(() => LogState(generator));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void InputLog_HasNoDlcGunWhenTheSeedDoesNotImportThem(bool baseGameOnly, bool dlcWeapons) {
        using var generator = TestGenerator.CreateWithoutGame(Configuration(dlcWeapons, baseGameOnly));
        WriteParameters(generator, BaseGuns, maxLoadNum: 7);

        var log = LogState(generator);

        Assert.Contains(" max. bullets", log, StringComparison.Ordinal);
        Assert.All(DlcGuns, gun => Assert.DoesNotContain(gun.UserParamsPath!, log, StringComparison.Ordinal));
    }

    private static bool IsDlcCampaignWeapon(WeaponDefinition definition)
        => DlcCampaignWeapons.Contains(definition.WeaponId.ToString());

    private static string LogState(Re7RandomizerGenerator generator) {
        var logger = new RandomizerLogger();
        new WeaponModifier(generator).LogState(logger);
        return logger.Output;
    }

    private static RandomizerConfiguration Configuration(bool dlcWeapons, bool baseGameOnly = false)
        => RandomizerTest.CreateFeatureTestConfiguration(config => {
            config[DlcContent.BaseGameOnlyConfigKey] = baseGameOnly;
            config["allow-dlc-items"] = dlcWeapons;
            config[DlcCampaignWeapons.ConfigKey] = dlcWeapons;
        });

    private static void WriteParameters(Re7RandomizerGenerator generator, IEnumerable<WeaponDefinition> guns, int maxLoadNum) {
        foreach (var gun in guns) {
            generator.SetFile(gun.UserParamsPath!, EmptyUserFile("app.WeaponGunParameter"));
            generator.ModifyUserFile<app.WeaponGunParameter>(gun.UserParamsPath!, parameters => {
                parameters.MaxLoadNum = maxLoadNum;
                return parameters;
            });
        }
    }

    private static byte[] EmptyUserFile(string typeName) {
        const int headerSize = 0x30;
        var repository = EmbeddedData.RszTypeRepository;
        var rsz = new RszFile.Builder(repository, 16) { Objects = [repository.Create(typeName)] }.Build();
        var bytes = new byte[headerSize + rsz.Data.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 0x525355);
        foreach (var offset in new[] { 0x10, 0x18, 0x20 })
            BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(offset), headerSize);
        rsz.Data.CopyTo(bytes.AsMemory(headerSize));
        return bytes;
    }
}
