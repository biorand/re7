using BioRand.RE7.Commands;
using Enums.app;
using Enums.app.Item;
using IntelOrca.Biohazard.REE.Package;
using IntelOrca.Biohazard.REE.Rsz;
using Spectre.Console.Cli;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using BioRand.RE7.Services;

namespace BioRand.RE7.Tests;

public sealed class DataGenTests {
    [Fact]
    public void RszCodeGenerator_GeneratesDeterministicCsharpForKnownType() {
        var first = RszCodeGenerator.Generate("app.ItemSettings");
        var second = RszCodeGenerator.Generate("app.ItemSettings");

        Assert.Equal(first, second);
        Assert.Contains("namespace app {", first, StringComparison.Ordinal);
        Assert.Contains("public class ItemSettings {", first, StringComparison.Ordinal);
        Assert.Contains("public class ItemData {", first, StringComparison.Ordinal);
    }

    [Fact]
    public void RszCodeGenerator_ThrowsForUnknownType() {
        var ex = Assert.Throws<ArgumentException>(() => RszCodeGenerator.Generate("app.DoesNotExistType"));
        Assert.Contains("DoesNotExistType", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RszCodeGenerator_RegenerateGeneratedTypes_IsDeterministicAndCoversDeclaredAppTypes() {
        var path = Path.Combine(
            RepoHygieneTests.FindRepoRoot(),
            "src",
            "BioRand.RE7",
            RszCodeGenerator.GeneratedTypesFileName);
        var source = File.ReadAllText(path);

        var declared = RszCodeGenerator.ExtractDeclaredTypeNames(source);
        Assert.Contains("app.ItemSettings", declared);
        Assert.Contains("app.WeaponGun", declared);

        var first = RszCodeGenerator.RegenerateGeneratedTypes(source);
        var second = RszCodeGenerator.RegenerateGeneratedTypes(source);

        Assert.Equal(first, second);
        Assert.Contains("public class ItemSettings {", first, StringComparison.Ordinal);
        Assert.Contains("public class WeaponGun : Weapon {", first, StringComparison.Ordinal);
    }

    [Fact]
    public void UpdateDataCommand_RejectsMissingInputAndUnknownTarget() {
        var error = new StringWriter();
        var missingInput = Assert.Throws<CommandRuntimeException>(
            () => new Re7RandomizerApp().Run([UpdateDataCommand.Name], error));
        Assert.Contains("Input path", missingInput.Message, StringComparison.Ordinal);

        var unknownTarget = Assert.Throws<CommandRuntimeException>(
            () => new Re7RandomizerApp().Run([UpdateDataCommand.Name, "-t", "not-a-target"], error));
        Assert.Contains("Unknown target", unknownTarget.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RszToCsCommand_WritesFileAndRejectsUnknownType() {
        var tempDir = Path.Combine(Path.GetTempPath(), $"biorand-re7-rsztocs-{Guid.NewGuid():N}");
        var outputFile = Path.Combine(tempDir, "ItemSettings.cs");
        try {
            var exitCode = new Re7RandomizerApp().Run(
                [RszToCsCommand.Name, "app.ItemSettings", "-o", outputFile],
                new StringWriter(),
                new StringWriter());
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(outputFile));
            Assert.Contains("public class ItemSettings {", File.ReadAllText(outputFile), StringComparison.Ordinal);

            var badCode = new Re7RandomizerApp().Run(
                [RszToCsCommand.Name, "app.DoesNotExistType"],
                new StringWriter(),
                new StringWriter());
            Assert.Equal(1, badCode);
        }
        finally {
            if (Directory.Exists(tempDir)) {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Repositories_HandleNonSelectableDlcEntriesWithoutBreakingCampaignOverrides() {
        var baseItems = EmbeddedData.GetFile(ItemDefinitionGenerator.FileName)
            .DeserializeJson<List<ItemDefinition>>();
        baseItems.Add(new ItemDefinition {
            Id = DlcCampaignItems.Ch9FirstAidMedId,
            Name = "First Aid Med",
            CategoryType = ItemCategoryType.Drug,
            Dlc = DlcType.EndOfZoe,
            MaxStack = 3,
            CanStoreInItemBox = true,
            SourceUserFile = "keyitemsettings_09.user.2",
            Selectable = false,
        });
        baseItems.Add(new ItemDefinition {
            Id = "Ch8DiscoveredOnlyTestItem",
            Name = "First Aid Med",
            CategoryType = ItemCategoryType.Drug,
            Dlc = DlcType.NotAHero,
            MaxStack = 3,
            CanStoreInItemBox = true,
            SourceUserFile = "resourceitemsettings_chapter8.user.2",
            Selectable = false,
        });

        var itemRepo = ItemDefinitionRepository.FromItems(baseItems);
        var numaMed = itemRepo.FromId(DlcCampaignItems.Ch9FirstAidMedId);
        Assert.NotNull(numaMed);
        Assert.True(numaMed.IsSelectable);
        Assert.Equal("First Aid Med (End of Zoe)", numaMed.Name);

        var discoveredItem = itemRepo.FromId("Ch8DiscoveredOnlyTestItem");
        Assert.NotNull(discoveredItem);
        Assert.False(discoveredItem.IsSelectable);
        Assert.False(discoveredItem.IsStackLimitConfigurable);
        Assert.DoesNotContain(itemRepo.GetAll(ItemCategoryType.Drug), x => x.Id == "Ch8DiscoveredOnlyTestItem");

        var baseWeapons = EmbeddedData.GetFile(WeaponDefinitionGenerator.FileName)
            .DeserializeJson<List<WeaponDefinition>>();
        baseWeapons.Add(new WeaponDefinition {
            WeaponId = WeaponID.CKnife,
            Id = "wp1390",
            Name = "Tactical Knife",
            IsGun = false,
            IsInventoryWeapon = true,
            UserType = Enums.app.CharacterDefine.Type.Player,
            Selectable = false,
        });

        var weaponRepo = WeaponDefinitionRepository.FromWeapons(baseWeapons);
        var cKnife = weaponRepo.FromWeaponId(WeaponID.CKnife);
        Assert.True(cKnife.IsSelectable);
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void ItemDefinitionGenerator_IsDeterministicAndMatchesCommittedBaseline() {
        using var pak = new PakFile(RandomizerTest.InputPakPath);
        var first = ItemDefinitionGenerator.GenerateJson(pak, includeDlc: false);
        var second = ItemDefinitionGenerator.GenerateJson(pak, includeDlc: false);
        Assert.Equal(first, second);

        var generated = first.DeserializeJson<List<ItemDefinition>>();
        var roundTrip = ItemDefinitionGenerator.GenerateJson(pak, includeDlc: false, generated);
        Assert.Equal(first, roundTrip);

        var committed = EmbeddedData.GetFile(ItemDefinitionGenerator.FileName)
            .DeserializeJson<List<ItemDefinition>>();
        Assert.Equal(committed.Count, generated.Count);
        Assert.Equal(committed.Select(x => x.Id), generated.Select(x => x.Id));

        for (var i = 0; i < committed.Count; i++) {
            var expected = committed[i];
            var actual = generated[i];
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.Tags, actual.Tags);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.CategoryType, actual.CategoryType);
            Assert.Equal(expected.Size, actual.Size);
            Assert.Equal(expected.MaxStack, actual.MaxStack);
            Assert.Equal(expected.Dlc, actual.Dlc);
            Assert.Equal(expected.WeaponId, actual.WeaponId);
            Assert.Equal(expected.CanStoreInItemBox, actual.CanStoreInItemBox);
            Assert.Equal(expected.DeveloperComment, actual.DeveloperComment);
            Assert.Equal(expected.IsUnlockable, actual.IsUnlockable);
            Assert.Equal(expected.SourceUserFile, actual.SourceUserFile);
            Assert.Null(actual.Selectable);
        }
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void ItemDefinitionGenerator_IncludeDlc_EmitsNonSelectableCh8AndCh9Entries() {
        using var pak = new PakFile(RandomizerTest.InputPakPath);
        var first = ItemDefinitionGenerator.GenerateJson(pak, includeDlc: true);
        var second = ItemDefinitionGenerator.GenerateJson(pak, includeDlc: true);
        Assert.Equal(first, second);

        var items = first.DeserializeJson<List<ItemDefinition>>();
        var nonSelectable = items.Where(x => x.Selectable == false).ToArray();
        Assert.NotEmpty(nonSelectable);
        Assert.Contains(nonSelectable, x => x.Dlc == DlcType.NotAHero);
        Assert.Contains(nonSelectable, x => x.Dlc == DlcType.EndOfZoe);
        Assert.Contains(nonSelectable, x => x.Id == DlcCampaignItems.Ch9FirstAidMedId);

        var repo = ItemDefinitionRepository.FromItems(items);
        Assert.True(repo.FromId(DlcCampaignItems.Ch9FirstAidMedId)!.IsSelectable);
        Assert.All(
            nonSelectable.Where(x => !DlcCampaignItems.Contains(x.Id) && !DlcCampaignWeapons.Contains(x.Id)),
            x => Assert.False(repo.FromId(x.Id)!.IsSelectable));
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void WeaponDefinitionGenerator_IsDeterministicAndCoversCommittedWeapons() {
        using var pak = new PakFile(RandomizerTest.InputPakPath);
        var first = WeaponDefinitionGenerator.GenerateJson(pak, includeDlc: false);
        var second = WeaponDefinitionGenerator.GenerateJson(pak, includeDlc: false);
        Assert.Equal(first, second);

        var generated = first.DeserializeJson<List<WeaponDefinition>>();
        var committed = EmbeddedData.GetFile(WeaponDefinitionGenerator.FileName)
            .DeserializeJson<List<WeaponDefinition>>();
        Assert.Equal(
            committed.Select(x => x.WeaponId).OrderBy(x => x),
            generated.Select(x => x.WeaponId).OrderBy(x => x));
        Assert.All(generated, w => Assert.Null(w.Selectable));
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void WeaponDefinitionGenerator_IncludeDlc_EmitsNonSelectableCh8AndCh9Weapons() {
        using var pak = new PakFile(RandomizerTest.InputPakPath);
        var first = WeaponDefinitionGenerator.GenerateJson(pak, includeDlc: true);
        var second = WeaponDefinitionGenerator.GenerateJson(pak, includeDlc: true);
        Assert.Equal(first, second);

        var weapons = first.DeserializeJson<List<WeaponDefinition>>();
        var nonSelectable = weapons.Where(x => x.Selectable == false).ToArray();
        Assert.NotEmpty(nonSelectable);
        Assert.Contains(nonSelectable, x => x.WeaponId == WeaponID.CKnife);
        Assert.Contains(nonSelectable, x => x.WeaponId == WeaponID.Handgun_Albert_C);
        Assert.Contains(nonSelectable, x => x.WeaponId == WeaponID.CH9_WP001);

        var repo = WeaponDefinitionRepository.FromWeapons(weapons);
        Assert.True(repo.FromWeaponId(WeaponID.CKnife).IsSelectable);
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void TemplateSceneGenerator_IsDeterministicRoundTripStableAndPreservesNonItemTemplates() {
        using var pak = new PakFile(RandomizerTest.InputPakPath);
        var committed = EmbeddedData.GetFile(TemplateSceneGenerator.FileName);

        var first = TemplateSceneGenerator.Generate(pak, includeDlc: false, committed);
        var second = TemplateSceneGenerator.Generate(pak, includeDlc: false, committed);
        Assert.Equal(first, second);

        var roundTrip = TemplateSceneGenerator.Generate(pak, includeDlc: false, first);
        Assert.Equal(first, roundTrip);

        var scene = new ScnFile(FileVersions.SceneFileVersion, first)
            .ReadScene(EmbeddedData.RszTypeRepository);
        Assert.NotNull(scene.FindGameObject("ItemTemplate_Handgun_M19"));
        Assert.NotNull(scene.FindGameObject("ItemTemplate_RemedyM"));
        Assert.NotNull(scene.FindGameObject("EnemyGenerator"));
        Assert.NotNull(scene.FindGameObject("FsmGenerator"));
    }

    [Fact]
    [Trait("Category", "RequiresPak")]
    public void TemplateSceneGenerator_IncludeDlc_EmitsNonSelectableDlcItemTemplatesFolder() {
        using var pak = new PakFile(RandomizerTest.InputPakPath);
        var committed = EmbeddedData.GetFile(TemplateSceneGenerator.FileName);

        var first = TemplateSceneGenerator.Generate(pak, includeDlc: true, committed);
        var second = TemplateSceneGenerator.Generate(pak, includeDlc: true, committed);
        Assert.Equal(first, second);

        var scene = new ScnFile(FileVersions.SceneFileVersion, first)
            .ReadScene(EmbeddedData.RszTypeRepository);
        var dlcFolder = scene.Children
            .OfType<RszFolder>()
            .FirstOrDefault(f => f.Name == TemplateSceneGenerator.DlcItemTemplatesFolderName);
        Assert.NotNull(dlcFolder);
        Assert.Equal("NonSelectable", dlcFolder.Settings.Get<string>("Tag"));
    }
}
