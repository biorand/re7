using BioRand.RE7.Services;
using BioRand.RE7.Commands;
using BioRand.RE7.Models;

namespace BioRand.RE7.Metadata;

internal static class DlcContent {
    public const string BaseGameOnlyConfigKey = "base-game-only";

    public static bool IsAllowed(IReeRandomizerContext context)
        => context.ExportingMod || !context.GetConfigOption(BaseGameOnlyConfigKey, true);

    public static bool IsDlcItem(string id)
        => ItemDefinitionRepository.Default.FromId(id)?.Dlc != null
           || DlcCampaignWeapons.Contains(id)
           || DlcCompatibilityRegistry.Default.TryGetEntry(id, out _)
           || ItemDrops.IsBirthdaySkill(id)
           || ItemDrops.DlcCoinDrops.Any(coin => coin.Id == id);

    public static bool IsItemAllowed(IReeRandomizerContext context, string id)
        => IsAllowed(context) || !IsDlcItem(id);

    public static bool IsRegistryEntrySelectable(
        IReeRandomizerContext context,
        string id,
        DlcCompatibilityRegistry? registry = null) {
        registry ??= DlcCompatibilityRegistry.Default;
        return !registry.TryGetEntry(id, out var entry) || IsRegistryEntrySelectable(context, entry!);
    }

    public static bool IsRegistryEntrySelectable(
        IReeRandomizerContext context,
        IDlcCompatibilityEntry entry) {
        if (!IsAllowed(context))
            return false;

        if (entry.Kind is DlcContentKind.Weapon or DlcContentKind.Item
            && !context.GetConfigOption<bool>(ItemRandomizer.AllowDlcItemsConfigKey)) {
            return false;
        }

        var allowExperimental = entry.Kind switch {
            DlcContentKind.Weapon => DlcCampaignWeapons.IsEnabled(context),
            _ => false,
        };

        return DlcCompatibilityRegistry.IsSelectableStatus(entry.SupportStatus, allowExperimental);
    }
}
