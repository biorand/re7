using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Rsz;
using System.Collections.Immutable;
using BioRand.RE7;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal sealed class DlcCampaignItemImport(IReeRandomizerContext context) {
    internal static readonly string CampaignSettingsPath = "prefab/item/resourceitemsettings.user".UserFile();
    internal static readonly string CampaignMessagesPath = "message/ui_item_mes.msg".MessageFile();
    internal static readonly string ItemResourcesScenePath = "scenes/items/itemresources.scn".SceneFile();

    private static readonly string CampaignRemedyItemPrefabPath =
        PrefabPath("Prefab/Item/sm1852_AntisepticSolutionMedium/Item/sm1852_AntisepticSolutionMedium_Item.pfb");
    private static readonly string CampaignRemedyDropPrefabPath =
        PrefabPath("Prefab/Item/sm1852_AntisepticSolutionMedium/Get/sm1852_AntisepticSolutionMedium_Get.pfb");
    private static readonly string CampaignRemedyDetailPrefabPath =
        PrefabPath("Prefab/Props_Dynamic/sm1852_AntisepticSolutionMedium/Inventory/sm1852_AntisepticSolutionMedium_Inventory.pfb");
    private static readonly string CampaignRemedyResourceScenePath =
        "scenes/items/resources/remedym.scn".SceneFile();

    public void Apply() {
        var selectable = DlcCampaignItems.GetSelectableSources(context);
        if (selectable.IsEmpty)
            return;

        var campaignSettings = context.DeserializeUserFile<app.ItemSettings>(CampaignSettingsPath);
        var importedSettings = new List<app.ItemData>(selectable.Length);
        var messages = context.GetMsgFile(CampaignMessagesPath).ToBuilder();

        foreach (var item in selectable) {
            var sourceData = ReadSourceItemData(item);
            var recoveryValue = ReadSourceRecoveryValue(item, sourceData);

            WriteCampaignRemedyItemPrefab(item, recoveryValue);
            WriteCampaignRemedyDropPrefab(item);
            WriteCampaignRemedyDetailPrefab(item);
            WriteItemResourceScene(item);

            importedSettings.Add(CreateCampaignItemData(item, sourceData));

            var sourceMessages = context.GetMsgFile(item.SourceMessageFile);
            BirthdaySkillInventoryImport.CopyMessageIfMissing(messages, sourceMessages, sourceData.NameMsg);
            BirthdaySkillInventoryImport.CopyMessageIfMissing(messages, sourceMessages, sourceData.ManualMsg);
        }

        var importedIds = importedSettings.Select(x => x.ItemDataID).ToHashSet(StringComparer.Ordinal);
        campaignSettings._Settings = [
            .. campaignSettings._Settings.Where(x => !importedIds.Contains(x.ItemDataID)),
            .. importedSettings,
        ];
        context.SerializeUserFile(CampaignSettingsPath, campaignSettings);
        context.SetMsgFile(CampaignMessagesPath, messages.Build());
        RegisterItemResources(selectable);
    }

    private app.ItemData ReadSourceItemData(DlcCampaignItemSource item) {
        if (!context.Exists(item.SourceSettingsFile))
            throw new RandomizerUserException($"Missing DLC item settings '{item.SourceSettingsFile}' for '{item.ItemId}'.");

        var sourceSettings = context.DeserializeUserFile<app.ItemSettings>(item.SourceSettingsFile);
        return sourceSettings._Settings.SingleOrDefault(x => x.ItemDataID == item.ItemId)
            ?? throw new RandomizerUserException($"Missing DLC item '{item.ItemId}' in '{item.SourceSettingsFile}'.");
    }

    private float ReadSourceRecoveryValue(DlcCampaignItemSource item, app.ItemData sourceData) {
        var sourcePrefabRef = sourceData.ItemPrefab.Path?.ToString();
        if (string.IsNullOrWhiteSpace(sourcePrefabRef))
            throw new RandomizerUserException($"DLC item '{item.ItemId}' has no source ItemPrefab.");

        var sourcePrefabPath = PrefabPath(sourcePrefabRef);
        if (!context.Exists(sourcePrefabPath))
            throw new RandomizerUserException($"Missing DLC item prefab '{sourcePrefabPath}' for '{item.ItemId}'.");

        var sourceScene = context.GetPfbFile(sourcePrefabPath).ReadScene(context.TypeRepository);
        var remedy = sourceScene.GetGameObjects()
            .SelectMany(go => go.Components)
            .FirstOrDefault(c => c.Type.Name is "app.WeaponRemedyAppend" or "app.CH9WeaponRemedyAppend" or "app.CH8WeaponRemedyAppend")
            ?? throw new RandomizerUserException($"DLC item '{item.ItemId}' prefab has no remedy append component.");

        var recoveryValue = remedy.Get<float>("RecoveryValue");
        if (!float.IsFinite(recoveryValue) || recoveryValue <= 0f)
            throw new RandomizerUserException($"DLC item '{item.ItemId}' has invalid RecoveryValue '{recoveryValue}'.");

        return recoveryValue;
    }

    private void WriteCampaignRemedyItemPrefab(DlcCampaignItemSource item, float recoveryValue) {
        var prefab = context.GetPfbFile(CampaignRemedyItemPrefabPath).ToBuilder(context.TypeRepository);
        prefab.Scene = prefab.Scene
            .VisitGameObjects(go => go.Name == "sm1852_AntisepticSolutionMedium_Item"
                ? go.WithName($"{item.ItemId}_Item")
                : go)
            .VisitComponents((_, component) => component.Type.Name switch {
                "app.Item" => component
                    .Set("SaveGUID", $"DlcItem:{item.ItemId}:Item".GetGuidHash())
                    .Set("ItemDataID", item.ItemId)
                    .Set("ItemStackNum", 1),
                "app.WeaponRemedyAppend" => component
                    .Set("Enabled", true)
                    .Set("RecoveryValue", recoveryValue),
                _ => component,
            });
        context.SetPfbFile(PrefabPath(item.CampaignPrefab), prefab.RebuildResources().Build());
    }

    private void WriteCampaignRemedyDropPrefab(DlcCampaignItemSource item) {
        var prefab = context.GetPfbFile(CampaignRemedyDropPrefabPath).ToBuilder(context.TypeRepository);
        prefab.Scene = prefab.Scene
            .VisitGameObjects(go => go.Name == "sm1852_AntisepticSolutionMedium_Get"
                ? go.WithName($"{item.ItemId}_Get")
                : go)
            .VisitComponents((_, component) => component.Type.Name switch {
                "app.Item" => component
                    .Set("SaveGUID", $"DlcItem:{item.ItemId}:GetItem".GetGuidHash())
                    .Set("ItemDataID", item.ItemId)
                    .Set("ItemStackNum", 1),
                "app.InteractDetailSearch" => component
                    .Set("SaveGUID", $"DlcItem:{item.ItemId}:GetInteract".GetGuidHash()),
                _ => component,
            });
        context.SetPfbFile(PrefabPath(item.CampaignDropPrefab), prefab.RebuildResources().Build());
    }

    private void WriteCampaignRemedyDetailPrefab(DlcCampaignItemSource item) {
        var prefab = context.GetPfbFile(CampaignRemedyDetailPrefabPath).ToBuilder(context.TypeRepository);
        prefab.Scene = prefab.Scene
            .VisitGameObjects(go => go.Name == "sm1852_AntisepticSolutionMedium_Inventory"
                ? go.WithName($"{item.ItemId}_Inventory")
                : go)
            .VisitComponents((_, component) => component.Type.Name switch {
                "app.Item" => component
                    .Set("SaveGUID", $"DlcItem:{item.ItemId}:DetailItem".GetGuidHash())
                    .Set("ItemDataID", item.ItemId)
                    .Set("ItemStackNum", 1),
                "app.InteractDetailSearch" => component
                    .Set("SaveGUID", $"DlcItem:{item.ItemId}:DetailInteract".GetGuidHash()),
                _ => component,
            });
        context.SetPfbFile(PrefabPath(item.CampaignDetailPrefab), prefab.RebuildResources().Build());
    }

    private void WriteItemResourceScene(DlcCampaignItemSource item) {
        var resource = context.GetScnFile(CampaignRemedyResourceScenePath).ToBuilder(context.TypeRepository);
        resource.Scene = resource.Scene.VisitComponents((_, component) => component.Type.Name != "app.ItemResource"
            ? component
            : component
                .Set("_ItemDataId", item.ItemId)
                .Set("_ResourcePrefab.Standby", true)
                .Set("_ResourcePrefab.Path", new RszResourceNode(item.CampaignDetailPrefab)));
        context.SetScnFile(item.ResourceScene.SceneFile(), resource.RebuildResources().Build());
    }

    private void RegisterItemResources(ImmutableArray<DlcCampaignItemSource> items) {
        context.ModifyScnFile(ItemResourcesScenePath, scene => {
            var template = scene.Children.OfType<RszFolder>().First(f => f.Name == "PowerUpCoin01A");
            var ids = items.Select(x => x.ItemId).ToHashSet(StringComparer.Ordinal);
            return scene.WithChildren([
                .. scene.Children.Where(c => c is not RszFolder f || !ids.Contains(f.Name)),
                .. items.Select(item => new RszFolder(template.Settings
                    .Set("Name", item.ItemId)
                    .Set("ScenePath", item.ResourceScene), [])),
            ]);
        });
    }

    private static app.ItemData CreateCampaignItemData(DlcCampaignItemSource item, app.ItemData source) => new() {
        _Comment = source._Comment,
        ItemDataID = item.ItemId,
        NameMsg = source.NameMsg,
        ManualMsg = source.ManualMsg,
        Category = item.CategoryType,
        SortCategory = source.SortCategory,
        SortPriority = source.SortPriority,
        SlotSize = item.SlotSize,
        MaxStackNum = item.MaxStack,
        CanStoreItembox = item.CanStoreInItemBox,
        ItemPrefab = new via.Prefab {
            Standby = true,
            Path = item.CampaignPrefab,
        },
        WeaponSetting = new app.ItemData.WeaponData {
            ReticleType = source.WeaponSetting.ReticleType,
            WeaponInfoType = source.WeaponSetting.WeaponInfoType,
        },
        UISetting = new app.ItemData.UIData {
            IconFrameNo = source.UISetting.IconFrameNo,
            RoomID = source.UISetting.RoomID,
            MapIconFrameNo = source.UISetting.MapIconFrameNo,
        },
        DropItemSetting = new app.ItemData.DropItemData {
            DropItemPrefab = new via.Prefab {
                Standby = true,
                Path = item.CampaignDropPrefab,
            },
        },
    };

    internal static string PrefabPath(string reference)
        => $"{reference.Of()}.{FileVersions.PfbFileVersion}".ToLowerInvariant();
}
