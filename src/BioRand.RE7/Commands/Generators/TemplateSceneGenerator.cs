using IntelOrca.Biohazard.REE.Package;
using IntelOrca.Biohazard.REE.Rsz;
using System.Collections.Immutable;
using System.Text.Json;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Commands;

internal static class TemplateSceneGenerator {
    public const string FileName = "template.scn.20";
    public const string ItemTemplatesFolderName = "ItemTemplates";
    public const string DlcItemTemplatesFolderName = "DlcItemTemplates";

    public static byte[] Generate(
        IPakFile pak,
        bool includeDlc = false,
        byte[]? existingTemplateBytes = null,
        RszTypeRepository? rszRepository = null) {
        rszRepository ??= EmbeddedData.RszTypeRepository;
        var areas = JsonSerializer.Deserialize<List<AreaDefinition>>(
            EmbeddedData.GetFile("areas.json"),
            DataGenJson.Options)!;

        var baseItemTemplates = new Dictionary<string, RszGameObject>(StringComparer.Ordinal);
        var dlcItemTemplates = new Dictionary<string, RszGameObject>(StringComparer.Ordinal);

        foreach (var area in areas) {
            var isCh8OrCh9 = area.Chapter is 8 or 9;
            if (isCh8OrCh9 && !includeDlc)
                continue;

            var sceneData = pak.GetEntryData(area.Path);
            if (sceneData == null)
                continue;

            var scene = new ScnFile(FileVersions.SceneFileVersion, sceneData).ReadScene(rszRepository);
            scene.VisitGameObjects(gameObject => {
                var item = gameObject.FindComponent<app.Item>();
                if (item == null || string.IsNullOrEmpty(item.ItemDataID))
                    return;

                if (isCh8OrCh9) {
                    dlcItemTemplates.TryAdd(item.ItemDataID, gameObject);
                } else {
                    baseItemTemplates.TryAdd(item.ItemDataID, gameObject);
                }
            });
        }

        ScnFile.Builder resultBuilder;
        if (existingTemplateBytes != null) {
            resultBuilder = new ScnFile(FileVersions.SceneFileVersion, existingTemplateBytes).ToBuilder(rszRepository);
            var preservedChildren = resultBuilder.Scene.Children
                .Where(node => node is not RszFolder folder ||
                               (folder.Name != ItemTemplatesFolderName && folder.Name != DlcItemTemplatesFolderName))
                .ToImmutableArray();
            resultBuilder.Scene = resultBuilder.Scene.WithChildren(preservedChildren);
        } else {
            var seedAreaPath = areas.First(area => pak.GetEntryData(area.Path) != null).Path;
            resultBuilder = new ScnFile(FileVersions.SceneFileVersion, pak.GetEntryData(seedAreaPath)!).ToBuilder(rszRepository);
            resultBuilder.Scene = resultBuilder.Scene.WithChildren([]);
        }

        var itemTemplatesFolder = CreateFolder(rszRepository, ItemTemplatesFolderName);
        foreach (var (id, go) in baseItemTemplates.OrderBy(t => t.Key, StringComparer.Ordinal)) {
            itemTemplatesFolder = itemTemplatesFolder.Add(NormalizeTemplate(go, $"ItemTemplate_{id}", go.Name, active: true));
        }

        resultBuilder.Scene = resultBuilder.Scene.Add(itemTemplatesFolder);

        if (includeDlc) {
            var dlcFolder = CreateFolder(rszRepository, DlcItemTemplatesFolderName, "NonSelectable");
            foreach (var (id, go) in dlcItemTemplates
                         .Where(t => !baseItemTemplates.ContainsKey(t.Key))
                         .OrderBy(t => t.Key, StringComparer.Ordinal)) {
                dlcFolder = dlcFolder.Add(NormalizeTemplate(go, $"DlcItemTemplate_{id}", go.Name, active: false));
            }

            resultBuilder.Scene = resultBuilder.Scene.Add(dlcFolder);
        }

        return resultBuilder.AddMissingResources().Build().Data.ToArray();
    }

    private static RszFolder CreateFolder(RszTypeRepository rszRepository, string name, string tag = "") =>
        new(rszRepository
                .Create("via.Folder")
                .Set("Name", name)
                .Set("Tag", tag)
                .Set("Update", true)
                .Set("Draw", true)
                .Set("Standby", true),
            []);

    private static RszGameObject NormalizeTemplate(RszGameObject gameObject, string name, string tag, bool active)
        => gameObject
            .PreparePickupInteractionsForPlacement()
            .PrepareWeaponPickupInteractionGameObjects()
            .WithSettings(gameObject.Settings
                .Set("Name", name)
                .Set("Tag", tag)
                .Set("Update", active)
                .Set("Draw", active));
}
