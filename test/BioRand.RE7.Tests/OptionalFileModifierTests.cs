using BioRand.RE7.Modifiers;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using System.IO.Compression;
using System.Reflection;

namespace BioRand.RE7.Tests;

public class OptionalFileModifierTests {
    private const string PaintingPath = "natives/stm/props/textures/sm0107_picturegrass01d_albm.tex.35";

    private static readonly Type[] FormerPatches = [
        typeof(BiorandTitleModifier),
        typeof(InventoryManagementModifier),
        typeof(TrancePaintingModifier),
        typeof(BasementChainsawModifier),
    ];

    private static RandomizerConfiguration Off() {
        var configuration = new RandomizerConfiguration();
        configuration["main-menu-biorand-touch"] = false;
        configuration["inventory-unrestricted-management"] = false;
        configuration["keep-basement-chainsaw"] = false;
        configuration["username"] = "someone-else";
        return configuration;
    }

    private static void Apply(Type modifier, Re7RandomizerGenerator generator)
        => ((Modifier)Activator.CreateInstance(modifier, generator)!).Apply(generator, new RandomizerLogger());

    [Fact]
    public void FormerPatches_WriteNothingWhenTheirOptionIsOff() {
        using var generator = TestGenerator.CreateWithoutGame(Off());

        foreach (var modifier in FormerPatches)
            Apply(modifier, generator);

        Assert.Empty(generator.GetOutputFilesSnapshot());
        Assert.Empty(generator.GetAdditionalOutputFilesSnapshot());
    }

    [Theory]
    [InlineData(typeof(BiorandTitleModifier), "main-menu-biorand-touch", "ui_menu_mes.msg")]
    [InlineData(typeof(BasementChainsawModifier), "keep-basement-chainsaw", "c03_rightareab1ffreezer.scn")]
    public void FormerPatches_ReadTheirFileOnlyWhenTheirOptionIsOn(Type modifier, string option, string file) {
        var configuration = Off();
        configuration[option] = true;
        using var generator = TestGenerator.CreateWithoutGame(configuration);

        var exception = Assert.Throws<RandomizerUserException>(() => Apply(modifier, generator));

        Assert.Contains(file, exception.Message);
    }

    [Theory]
    [InlineData("uhTrance", true)]
    [InlineData("UHTRANCE", true)]
    [InlineData("someone-else", false)]
    [InlineData(null, false)]
    public void TrancePainting_IsWrittenForOneUserOnly(string? userName, bool expected) {
        var configuration = Off();
        if (userName == null) {
            configuration = new RandomizerConfiguration();
        } else {
            configuration["username"] = userName;
        }

        using var generator = TestGenerator.CreateWithoutGame(configuration);

        Apply(typeof(TrancePaintingModifier), generator);

        var files = generator.GetOutputFilesSnapshot();
        Assert.Equal(expected ? [PaintingPath] : [], files.Keys);
        if (expected)
            Assert.Equal(ReadEntry(EmbeddedData.GetFile("trance_painting.zip"), PaintingPath), files[PaintingPath]);
    }

    private static byte[] ReadEntry(byte[] zip, string name) {
        using var archive = new ZipArchive(new MemoryStream(zip));
        using var entry = archive.GetEntry(name)!.Open();
        using var data = new MemoryStream();
        entry.CopyTo(data);
        return data.ToArray();
    }

    [Fact]
    public void FormerPatches_RunBeforeEveryOtherModifier() {
        var pipeline = typeof(Re7Randomizer).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(Modifier).IsAssignableFrom(t))
            .OrderBy(t => t.GetCustomAttribute<OrderAttribute>()!.Order)
            .ToArray();

        Assert.Equal(FormerPatches, pipeline.Take(FormerPatches.Length));
    }

    [Fact]
    public void WeaponPatch_KeepsOnlyItsAlwaysOnStackChange() {
        Assert.DoesNotContain(typeof(Re7Randomizer).Assembly.GetTypes(), t => t.Name is
            "BiorandTitlePatch" or "InventoryManagementPatch" or "uhTranceYeetusPaintingPatch");
        Assert.True(typeof(IPatch).IsAssignableFrom(typeof(Patches.WeaponPatch)));
    }
}
