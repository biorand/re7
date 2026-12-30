using BioRand.RE7.Modifiers;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Rsz;

namespace BioRand.RE7.Tests;

public class InventorySizeTests {
    [Theory]
    [InlineData("12", 0)]
    [InlineData("16", 1)]
    [InlineData("20", 2)]
    [InlineData(null, 0)]
    [InlineData("24", 0)]
    public void GetLevel_MapsSlotsToTheGameLevel(string? slots, int level)
        => Assert.Equal(level, InventorySizeModifier.GetLevel(slots));

    [Theory]
    [InlineData(InventorySizeModifier.EthanConfigKey, "16")]
    [InlineData(InventorySizeModifier.EthanConfigKey, "20")]
    [InlineData(InventorySizeModifier.MiaConfigKey, "16")]
    [InlineData(InventorySizeModifier.MiaConfigKey, "20")]
    public void LargerInventory_NeedsNoRuntime(string option, string slots) {
        var configuration = RandomizerTest.CreateFeatureTestConfiguration(config => {
            config["allow-dlc-items"] = false;
            config["debug-force-reframework"] = false;
        });
        var input = new RandomizerInput { Seed = 123, Configuration = configuration };
        using var randomizer = TestGenerator.Create(input, "");
        Assert.False(randomizer.IsREFrameworkRequired());

        configuration[option] = slots;

        Assert.False(randomizer.IsREFrameworkRequired());
    }

    [Fact]
    public void VanillaSize_ReadsAndWritesNoFile() {
        var configuration = new RandomizerConfiguration();
        configuration[InventorySizeModifier.EthanConfigKey] = "12";
        configuration[InventorySizeModifier.MiaConfigKey] = "12";
        using var generator = TestGenerator.CreateWithoutGame(configuration);

        ((Modifier)new InventorySizeModifier(generator)).Apply(generator, new RandomizerLogger());

        Assert.Empty(generator.GetOutputFilesSnapshot());
    }

    [Theory]
    [InlineData(0, 0u)]
    [InlineData(1, 1u)]
    [InlineData(8, 0xFFu)]
    [InlineData(17, 0x1FFFFu)]
    [InlineData(20, 0xFFFFFu)]
    public void DiscoveryMask_HasOneBitPerDictionaryRow(int rows, uint mask)
        => Assert.Equal(mask, UvarDefaultsModifier.GetDiscoveryMask(rows));

    [Theory]
    [InlineData(-1)]
    [InlineData(21)]
    public void DiscoveryMask_RejectsRowsTheMenuCannotShow(int rows)
        => Assert.Throws<ArgumentOutOfRangeException>(() => UvarDefaultsModifier.GetDiscoveryMask(rows));
}

[Trait("Category", "RequiresPak")]
public class InventorySizeBehaviorTests(DefaultRandomizerRunFixture defaults) : IClassFixture<DefaultRandomizerRunFixture> {
    private const int VanillaVideotapeLevel = 1;

    [Theory]
    [InlineData("16", "20", 1, 2)]
    [InlineData("20", "16", 2, 1)]
    public void LargerInventory_IsWrittenToThePlayersAndTheSizeActions(
        string ethanSlots, string miaSlots, int ethanLevel, int miaLevel) {
        using var result = RandomizerTest.RunState(config => {
            config[InventorySizeModifier.EthanConfigKey] = ethanSlots;
            config[InventorySizeModifier.MiaConfigKey] = miaSlots;
        });

        foreach (var path in InventorySizeModifier.EthanPlayerScenePaths) {
            Assert.Equal([0], PlayerLevels(result.ReadBeforeScene(path), "Pl00"));
            Assert.Equal([ethanLevel], PlayerLevels(result.ReadAfterScene(path), "Pl00"));
        }

        foreach (var path in InventorySizeModifier.MiaPlayerScenePaths) {
            Assert.Equal([0], PlayerLevels(result.ReadBeforeScene(path), "Pl2"));
            Assert.Equal([miaLevel], PlayerLevels(result.ReadAfterScene(path), "Pl2"));
        }

        foreach (var path in InventorySizeModifier.MiaSetLevelScenePaths) {
            var before = SetActionLevels(result.ReadBeforeScene(path));
            Assert.NotEmpty(before);
            Assert.All(before, level => Assert.Equal(VanillaVideotapeLevel, level));
            Assert.All(
                SetActionLevels(result.ReadAfterScene(path)),
                level => Assert.Equal(Math.Max(VanillaVideotapeLevel, miaLevel), level));
        }

        Assert.False(result.Randomizer.GetConfigOption<bool>("debug-force-reframework"));
    }

    [Fact]
    public void VanillaSize_KeepsThePlayersAndTheSizeActions() {
        var result = defaults.Result;

        foreach (var path in InventorySizeModifier.EthanPlayerScenePaths)
            Assert.Equal([0], PlayerLevels(result.ReadAfterScene(path), "Pl00"));
        foreach (var path in InventorySizeModifier.MiaPlayerScenePaths)
            Assert.Equal([0], PlayerLevels(result.ReadAfterScene(path), "Pl2"));
        foreach (var path in InventorySizeModifier.MiaSetLevelScenePaths)
            Assert.All(SetActionLevels(result.ReadAfterScene(path)), level => Assert.Equal(VanillaVideotapeLevel, level));
    }

    private static List<int> PlayerLevels(RszScene scene, string namePrefix) {
        var levels = new List<int>();
        scene.Visit(node => {
            if (node is RszGameObject player && player.Name.StartsWith(namePrefix, StringComparison.Ordinal)) {
                levels.AddRange(player.Components
                    .Where(component => component.Type.Name == "app.Inventory")
                    .Select(component => component.Get<int>("_ExtendLv")));
            }

            return node;
        });
        return levels;
    }

    private static List<int> SetActionLevels(RszScene scene) {
        var levels = new List<int>();
        scene.Visit(node => {
            if (node is RszObjectNode action &&
                action.Type.Name == "app.fsm.SetInventoryExtend" &&
                action.Get<bool>("isSetExtendLv")) {
                levels.Add(action.Get<int>("_SetExtendLv"));
            }

            return node;
        });
        return levels;
    }
}
