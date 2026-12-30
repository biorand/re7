using Enums.app;
using Enums.app.Item;
using System.Text.Json.Serialization;
using BioRand.RE7.Models;

namespace BioRand.RE7.Metadata;

public sealed class ItemDefinition {
    public required string Id { get; set; }

    public string Tags { get; set; } = "";

    public string? Name { get; set; }

    public ItemCategoryType CategoryType { get; set; }

    public ItemSlotSize Size { get; set; } = ItemSlotSize.Slot1;

    public bool IsUnlockable { get; set; }

    public DlcType? Dlc { get; set; }

    public int MaxStack { get; set; }

    public WeaponID? WeaponId { get; set; }

    public bool CanStoreInItemBox { get; set; }

    public string? DeveloperComment { get; set; }

    public string? SourceUserFile { get; set; }

    public bool? Selectable { get; set; }

    [JsonIgnore] public bool IsSelectable => Selectable ?? true;

    [JsonIgnore]
    public bool IsWeapon => Id is "ToyShotgun" or "DummyAxe" ||
                            CategoryType is ItemCategoryType.Weapon or ItemCategoryType.StackWeapon;

    [JsonIgnore] public bool IsStackable => MaxStack > 1;

    [JsonIgnore]
    public bool IsStackLimitConfigurable =>
        IsSelectable &&
        !IsDlcItem &&
        !IsStoryProgressionItem &&
        !IsStackLimitExcludedWeapon &&
        !string.IsNullOrWhiteSpace(SourceUserFile) &&
        !string.IsNullOrWhiteSpace(Name) &&
        (IsStackable || IsDrugOrMaterial);

    private bool IsStackLimitExcludedWeapon =>
        Id is "ToyShotgun" or "DummyAxe" || CategoryType is ItemCategoryType.Weapon;

    private bool IsDrugOrMaterial => CategoryType is ItemCategoryType.Drug or ItemCategoryType.Material;

    [JsonIgnore] public string StackLimitConfigId => $"inventory-stack-limit-{CreateStackLimitConfigIdSuffix(Id)}";

    [JsonIgnore] public bool IsDlcItem => Dlc != null;

    public ItemID? ItemId => EnumExtensions.ParseOrNull<ItemID>(Id);

    [JsonIgnore] public bool IsStoryProgressionItem => Tags.Contains(StoryProgressionTag);

    public override string ToString() => Name ?? Id;

    public string ToDetailedString() {
        var sb = new StringBuilder();

        sb.AppendLine("=== Item Definition ===");
        sb.AppendLine($"Id:                 {Id}");
        sb.AppendLine($"Name:               {Name ?? "<null>"}");
        sb.AppendLine($"Category:           {CategoryType}");
        sb.AppendLine($"Size:               {Size}");
        sb.AppendLine($"Max Stack:          {MaxStack}");
        sb.AppendLine($"Is Unlockable:      {IsUnlockable}");
        sb.AppendLine($"Can Store In Box:   {CanStoreInItemBox}");
        sb.AppendLine($"DLC:                {Dlc?.ToString() ?? "<Base Game>"}");
        sb.AppendLine($"Weapon Id:          {WeaponId?.ToString() ?? "<none>"}");

        if (!string.IsNullOrWhiteSpace(DeveloperComment)) {
            sb.AppendLine("Developer Comment:");
            sb.AppendLine($"    {DeveloperComment}");
        }

        sb.AppendLine("=======================");
        return sb.ToString();
    }

    public const string StoryProgressionTag = "story";

    private static string CreateStackLimitConfigIdSuffix(string id) {
        var sb = new StringBuilder(id.Length);
        var previousWasSeparator = false;

        foreach (var c in id) {
            var lower = char.ToLowerInvariant(c);
            if (lower is >= 'a' and <= 'z' or >= '0' and <= '9') {
                sb.Append(lower);
                previousWasSeparator = false;
            } else if (!previousWasSeparator && sb.Length > 0) {
                sb.Append('-');
                previousWasSeparator = true;
            }
        }

        if (sb.Length > 0 && sb[^1] == '-') {
            sb.Length--;
        }

        return sb.ToString();
    }
}
