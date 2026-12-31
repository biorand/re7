using BioRand.RE7.Services;
using Enums.app.Item;
using System.Collections.Immutable;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Metadata;

public sealed record DlcCampaignItemSource(
    string ItemId,
    string Name,
    DlcType Dlc,
    int SourceChapter,
    ItemCategoryType CategoryType,
    ItemSlotSize SlotSize,
    int MaxStack,
    bool CanStoreInItemBox,
    string SourceSettingsFile,
    string SourceMessageFile,
    string SourceResourceScene,
    string BehaviorFamily,
    string WorldPickupStrategy,
    DlcSupportStatus SupportStatus) {
    public string ResourceRoot { get; init; } = "BioRand/DlcItems";
    public string CampaignPrefab => $"{ResourceRoot}/{ItemId}/Item.pfb";
    public string CampaignDropPrefab => $"{ResourceRoot}/{ItemId}/Get.pfb";
    public string CampaignDetailPrefab => $"{ResourceRoot}/{ItemId}/Detail.pfb";
    public string ResourceScene => $"{ResourceRoot}/{ItemId}/Resource.scn";
}

public static class DlcCampaignItems {
    public const string Ch9FirstAidMedId = "NumaItem013";

    public static ImmutableArray<DlcCampaignItemSource> Sources { get; } = [
        new(
            ItemId: Ch9FirstAidMedId,
            Name: "First Aid Med (End of Zoe)",
            Dlc: DlcType.EndOfZoe,
            SourceChapter: 9,
            CategoryType: ItemCategoryType.Drug,
            SlotSize: ItemSlotSize.Slot1,
            MaxStack: 3,
            CanStoreInItemBox: true,
            SourceSettingsFile: "ch9/prefab/item/keyitemsettings_09.user".UserFile(),
            SourceMessageFile: "message/ch9_item_mes.msg".MessageFile(),
            SourceResourceScene: "ch9/scenes/items/resource/numaitem013.scn".SceneFile(),
            BehaviorFamily: "CampaignRemedyAdapter",
            WorldPickupStrategy: "CampaignRemedyMTemplate",
            SupportStatus: DlcSupportStatus.Certified),
    ];

    public static bool Contains(string id)
        => Sources.Any(item => string.Equals(item.ItemId, id, StringComparison.OrdinalIgnoreCase));

    internal static bool IsItemSelectable(IReeRandomizerContext context, string id) {
        if (!DlcContent.IsAllowed(context) || !context.GetConfigOption<bool>(ItemRandomizer.AllowDlcItemsConfigKey))
            return false;

        return DlcCompatibilityRegistry.Default.IsItemSelectable(id, allowExperimental: false);
    }

    internal static ImmutableArray<DlcCampaignItemSource> GetSelectableSources(IReeRandomizerContext context)
        => [.. Sources.Where(source => IsItemSelectable(context, source.ItemId))];

    internal static bool HasSelectableItems(IReeRandomizerContext context)
        => GetSelectableSources(context).Length > 0;

    internal static IEnumerable<ItemDefinition> CreateItemDefinitions() => Sources.Select(source => new ItemDefinition {
        Id = source.ItemId,
        Name = source.Name,
        CategoryType = source.CategoryType,
        Size = source.SlotSize,
        Dlc = source.Dlc,
        MaxStack = source.MaxStack,
        CanStoreInItemBox = source.CanStoreInItemBox,
        SourceUserFile = "resourceitemsettings.user.2",
    });

    internal static IEnumerable<DlcItemCompatibilityEntry> CreateCompatibilityEntries() => Sources.Select(source => new DlcItemCompatibilityEntry(
        Id: source.ItemId,
        Name: source.Name,
        Dlc: source.Dlc,
        SourceChapter: source.SourceChapter,
        SupportStatus: source.SupportStatus,
        Category: source.CategoryType.ToString(),
        MaxStack: source.MaxStack,
        SourceSettingsFile: source.SourceSettingsFile,
        InventoryPrefab: source.CampaignPrefab,
        WorldPickupStrategy: source.WorldPickupStrategy,
        MessageSources: [source.SourceMessageFile],
        AssetManifest: [
            source.SourceSettingsFile,
            source.SourceMessageFile,
            "natives/stm/prefab/props_dynamic/sm1852_ch9antisepticsolutionmedium/item/sm1852_ch9antisepticsolutionmedium_item.pfb.17",
        ],
        BehaviorFamily: source.BehaviorFamily,
        RequiredServices: ["app.WeaponItem", "app.WeaponRemedyAppend"],
        Dependencies: [],
        SupportedPlayersAndChapters: ["Ethan:C01-C04", "Mia:C04"]));
}
