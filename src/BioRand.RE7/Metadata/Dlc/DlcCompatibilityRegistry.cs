using System.Collections.Immutable;
using BioRand.RE7.Commands;
using BioRand.RE7.Models;
using BioRand.RE7.Services;

namespace BioRand.RE7.Metadata;

public enum DlcSupportStatus {
    Discovered = 0,

    StaticReady = 1,

    Experimental = 2,

    Certified = 3,
}

public enum DlcContentKind {
    Weapon,
    Item,
    Enemy,
}

public interface IDlcCompatibilityEntry {
    string Id { get; }
    string Name { get; }
    DlcContentKind Kind { get; }
    DlcType Dlc { get; }
    int SourceChapter { get; }
    DlcSupportStatus SupportStatus { get; }
}

public sealed record DlcWeaponCompatibilityEntry(
    string Id,
    string Name,
    DlcType Dlc,
    int SourceChapter,
    int WeaponId,
    string ComponentType,
    DlcWeaponAdapter Adapter,
    string SourceSettingsFile,
    string SourceResourceScene,
    string InventoryPrefab,
    bool IsStackWeapon,
    DlcSupportStatus SupportStatus
) : IDlcCompatibilityEntry {
    public DlcContentKind Kind => DlcContentKind.Weapon;

    public static DlcWeaponCompatibilityEntry FromWeaponSource(DlcWeaponSource source) => new(
        Id: source.ItemId,
        Name: source.Name,
        Dlc: source.Chapter == 8 ? DlcType.NotAHero : DlcType.EndOfZoe,
        SourceChapter: source.Chapter,
        WeaponId: source.WeaponId,
        ComponentType: source.ComponentType,
        Adapter: source.Adapter,
        SourceSettingsFile: DlcWeaponCatalog.SettingsPath(source.Chapter),
        SourceResourceScene: source.SourceResourceScene,
        InventoryPrefab: source.CampaignPrefab,
        IsStackWeapon: source.IsStackWeapon,
        SupportStatus: source.SupportStatus);
}

public sealed record DlcItemCompatibilityEntry(
    string Id,
    string Name,
    DlcType Dlc,
    int SourceChapter,
    DlcSupportStatus SupportStatus,
    string Category = "",
    int MaxStack = 1,
    string SourceSettingsFile = "",
    string InventoryPrefab = "",
    string WorldPickupStrategy = "",
    ImmutableArray<string> MessageSources = default,
    ImmutableArray<string> AssetManifest = default,
    string BehaviorFamily = "",
    ImmutableArray<string> RequiredServices = default,
    ImmutableArray<string> Dependencies = default,
    ImmutableArray<string> SupportedPlayersAndChapters = default
) : IDlcCompatibilityEntry {
    public DlcContentKind Kind => DlcContentKind.Item;
}

public sealed record DlcEnemyCompatibilityEntry(
    string Id,
    string Name,
    DlcType Dlc,
    int SourceChapter,
    DlcSupportStatus SupportStatus,
    string Category = "",
    string UnitAlias = "",
    string PrefabAlias = "",
    string ComponentFamilyAlias = "",
    string GeneratorType = "",
    string PoolType = "",
    string SpawnInfoType = "",
    string OptionType = "",
    string CampaignRequestActionType = "",
    string SourceTemplateScene = "",
    string SourceSpawnInfoScene = "",
    ImmutableArray<string> SupportFolderAllowlist = default,
    ImmutableArray<string> DependencyManifest = default,
    string RuntimeAdapterId = "",
    ImmutableArray<string> PlacementRestrictions = default
) : IDlcCompatibilityEntry {
    public DlcContentKind Kind => DlcContentKind.Enemy;
}

public sealed class DlcCompatibilityRegistry {
    public static DlcCompatibilityRegistry Default { get; } = new(
        weapons: DlcWeaponCatalog.Weapons.Select(DlcWeaponCompatibilityEntry.FromWeaponSource),
        items: DlcCampaignItems.CreateCompatibilityEntries(),
        enemies: DlcEnemies.CreateCompatibilityEntries());

    private readonly ImmutableDictionary<string, IDlcCompatibilityEntry> _entriesById;
    private readonly ImmutableDictionary<string, DlcWeaponCompatibilityEntry> _weaponsById;
    private readonly ImmutableDictionary<string, DlcItemCompatibilityEntry> _itemsById;
    private readonly ImmutableDictionary<string, DlcEnemyCompatibilityEntry> _enemiesById;

    public ImmutableArray<DlcWeaponCompatibilityEntry> Weapons { get; }
    public ImmutableArray<DlcItemCompatibilityEntry> Items { get; }
    public ImmutableArray<DlcEnemyCompatibilityEntry> Enemies { get; }
    public ImmutableArray<IDlcCompatibilityEntry> AllEntries { get; }

    public DlcCompatibilityRegistry(
        IEnumerable<DlcWeaponCompatibilityEntry>? weapons = null,
        IEnumerable<DlcItemCompatibilityEntry>? items = null,
        IEnumerable<DlcEnemyCompatibilityEntry>? enemies = null) {
        Weapons = weapons?.ToImmutableArray() ?? [];
        Items = items?.ToImmutableArray() ?? [];
        Enemies = enemies?.ToImmutableArray() ?? [];
        AllEntries = [.. Weapons.Cast<IDlcCompatibilityEntry>().Concat(Items).Concat(Enemies)];

        _weaponsById = BuildIndex(Weapons);
        _itemsById = BuildIndex(Items);
        _enemiesById = BuildIndex(Enemies);
        _entriesById = BuildIndex(AllEntries);
    }

    public static bool IsSelectableStatus(DlcSupportStatus status, bool allowExperimental = false)
        => status == DlcSupportStatus.Certified
           || (allowExperimental && status == DlcSupportStatus.Experimental);

    public bool TryGetEntry(string id, out IDlcCompatibilityEntry? entry)
        => _entriesById.TryGetValue(id, out entry);

    public bool TryGetItem(string id, out DlcItemCompatibilityEntry? entry)
        => _itemsById.TryGetValue(id, out entry);

    public bool TryGetEnemy(string id, out DlcEnemyCompatibilityEntry? entry)
        => _enemiesById.TryGetValue(id, out entry);

    public DlcSupportStatus? GetSupportStatus(string id)
        => _entriesById.TryGetValue(id, out var entry) ? entry.SupportStatus : null;

    public bool IsSelectable(string id, bool allowExperimental = false)
        => _entriesById.TryGetValue(id, out var entry)
           && IsSelectableStatus(entry.SupportStatus, allowExperimental);

    public bool IsWeaponSelectable(string id, bool allowExperimental = false)
        => _weaponsById.TryGetValue(id, out var entry)
           && IsSelectableStatus(entry.SupportStatus, allowExperimental);

    public bool IsItemSelectable(string id, bool allowExperimental = false)
        => _itemsById.TryGetValue(id, out var entry)
           && IsSelectableStatus(entry.SupportStatus, allowExperimental);

    public ImmutableArray<DlcWeaponCompatibilityEntry> GetSelectableWeapons(bool allowExperimental = false)
        => [.. Weapons.Where(w => IsSelectableStatus(w.SupportStatus, allowExperimental))];

    public ImmutableArray<DlcItemCompatibilityEntry> GetSelectableItems(bool allowExperimental = false)
        => [.. Items.Where(i => IsSelectableStatus(i.SupportStatus, allowExperimental))];

    public ImmutableArray<DlcEnemyCompatibilityEntry> GetSelectableEnemies(bool allowExperimental = false)
        => [.. Enemies.Where(e => IsSelectableStatus(e.SupportStatus, allowExperimental))];

    public ImmutableArray<IDlcCompatibilityEntry> GetSelectableEntries(bool allowExperimental = false)
        => [.. AllEntries.Where(e => IsSelectableStatus(e.SupportStatus, allowExperimental))];

    public ImmutableArray<IDlcCompatibilityEntry> GetEntriesByStatus(DlcSupportStatus status)
        => [.. AllEntries.Where(e => e.SupportStatus == status)];

    private static ImmutableDictionary<string, T> BuildIndex<T>(ImmutableArray<T> entries)
        where T : IDlcCompatibilityEntry {
        var builder = ImmutableDictionary.CreateBuilder<string, T>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries) {
            if (string.IsNullOrWhiteSpace(entry.Id))
                throw new ArgumentException("DLC compatibility registry entry ID must not be empty.", nameof(entries));
            if (!builder.TryAdd(entry.Id, entry))
                throw new ArgumentException($"Duplicate DLC compatibility registry entry ID: '{entry.Id}'.", nameof(entries));
        }

        return builder.ToImmutable();
    }
}
