using Enums.app;
using IntelOrca.Biohazard.BioRand;
using System.Collections.Immutable;
using System.Globalization;
using BioRand.RE7.Graph;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal sealed class WalkthroughService {
    internal const string AssetKey = "4-key-hints";
    internal const string AssetTitle = "Key Item Spoiler Maps";

    public WalkthroughService(IReeRandomizerContext _) { }

    internal WalkthroughService() { }

    private readonly object _lock = new();
    private readonly List<KeyItemHint> _keyItemHints = [];
    private readonly Dictionary<MainCampaignCharacter, ImmutableArray<WalkthroughInventoryItem>> _startingInventories = [];
    private readonly Dictionary<WeaponPlacementKey, WalkthroughWeaponPlacement> _weaponPlacements = [];
    private readonly Dictionary<WeaponID, WalkthroughWeaponStatRoll> _weaponStatRolls = [];
    private readonly List<WalkthroughBossHealth> _bossHealths = [];

    public bool HasContent {
        get {
            lock (_lock) {
                return _keyItemHints.Count != 0
                    || _startingInventories.Count != 0
                    || _weaponPlacements.Count != 0
                    || _weaponStatRolls.Count != 0
                    || _bossHealths.Count != 0;
            }
        }
    }

    public void RecordKeyItemHints(IEnumerable<KeyItemHint> hints) {
        lock (_lock) {
            _keyItemHints.Clear();
            _keyItemHints.AddRange(hints);
        }
    }

    public void RecordStartingInventory(
        MainCampaignCharacter character,
        IEnumerable<(string ItemId, string Name, int Count)> items) {
        var grouped = new List<WalkthroughInventoryItem>();
        var indexById = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var (itemId, name, count) in items) {
            if (string.IsNullOrWhiteSpace(itemId) || count <= 0)
                continue;

            var displayName = string.IsNullOrWhiteSpace(name) ? itemId : name;
            if (indexById.TryGetValue(itemId, out var existingIndex)) {
                var existing = grouped[existingIndex];
                grouped[existingIndex] = existing with { Count = existing.Count + count };
            } else {
                indexById[itemId] = grouped.Count;
                grouped.Add(new WalkthroughInventoryItem(itemId, displayName, count));
            }
        }

        lock (_lock) {
            _startingInventories[character] = [.. grouped];
        }
    }

    public void RecordWeaponPlacement(
        string sceneFile,
        Guid guid,
        int chapter,
        string weaponId,
        string weaponName,
        string source,
        string detail,
        float x,
        float y,
        float z) {
        var location = ResolveLocation(sceneFile, guid);
        var resolvedChapter = chapter > 0
            ? chapter
            : AreaDefinitionRepository.Default.GetChapter(sceneFile) ?? 0;

        var entry = new WalkthroughWeaponPlacement(
            resolvedChapter,
            weaponId,
            string.IsNullOrWhiteSpace(weaponName) ? weaponId : weaponName,
            source,
            location,
            sceneFile,
            guid,
            x,
            y,
            z,
            detail.Trim());

        lock (_lock) {
            _weaponPlacements[new WeaponPlacementKey(sceneFile, guid)] = entry;
        }
    }

    public void RemoveWeaponPlacement(string sceneFile, Guid guid) {
        lock (_lock) {
            _weaponPlacements.Remove(new WeaponPlacementKey(sceneFile, guid));
        }
    }

    public void RecordWeaponStatRoll(
        WeaponID weaponId,
        string weaponName,
        string summary,
        IEnumerable<WalkthroughStatEntry> stats) {
        var statList = stats.ToImmutableArray();
        if (statList.IsEmpty)
            return;

        lock (_lock) {
            _weaponStatRolls[weaponId] = new WalkthroughWeaponStatRoll(
                weaponId.ToString(),
                string.IsNullOrWhiteSpace(weaponName) ? weaponId.ToString() : weaponName,
                summary,
                statList);
        }
    }

    public void RecordBossHealth(string bossId, string bossName, string partLabel, float baseHealth, float health) {
        lock (_lock) {
            var existingIndex = _bossHealths.FindIndex(entry =>
                string.Equals(entry.BossId, bossId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(entry.PartLabel, partLabel, StringComparison.OrdinalIgnoreCase));
            var entry = new WalkthroughBossHealth(bossId, bossName, partLabel, baseHealth, health);
            if (existingIndex >= 0) {
                _bossHealths[existingIndex] = entry;
            } else {
                _bossHealths.Add(entry);
            }
        }
    }

    internal WalkthroughContent CreateContent(int seed) {
        lock (_lock) {
            var startingInventories = Enum.GetValues<MainCampaignCharacter>()
                .Where(character => _startingInventories.TryGetValue(character, out var items) && !items.IsEmpty)
                .Select(character => new WalkthroughCharacterInventory(
                    FormatCharacterName(character),
                    _startingInventories[character]))
                .ToImmutableArray();

            var weaponPlacements = _weaponPlacements.Values
                .OrderBy(placement => placement.Chapter == 0 ? int.MaxValue : placement.Chapter)
                .ThenBy(placement => placement.Location, StringComparer.OrdinalIgnoreCase)
                .ThenBy(placement => placement.WeaponName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(placement => placement.SceneFile, StringComparer.OrdinalIgnoreCase)
                .ThenBy(placement => placement.Guid)
                .ToImmutableArray();

            var weaponStatRolls = _weaponStatRolls.Values
                .OrderBy(roll => roll.WeaponName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(roll => roll.WeaponId, StringComparer.OrdinalIgnoreCase)
                .ToImmutableArray();

            var bossHealths = _bossHealths
                .GroupBy(entry => entry.BossId, StringComparer.OrdinalIgnoreCase)
                .OrderBy(group => BossDisplayOrder(group.Key))
                .ThenBy(group => group.First().BossName, StringComparer.OrdinalIgnoreCase)
                .Select(group => new WalkthroughBossHealthGroup(
                    group.First().BossName,
                    [.. group]))
                .ToImmutableArray();

            return new WalkthroughContent(
                seed,
                [.. _keyItemHints],
                startingInventories,
                weaponPlacements,
                weaponStatRolls,
                bossHealths);
        }
    }

    public string RenderHtml(int seed)
        => KeyItemHintsGenerator.RenderHtml(CreateContent(seed));

    public RandomizerOutputAsset CreateAsset(int seed)
        => new(
            AssetKey,
            AssetTitle,
            "Floor-plan key item maps and seed walkthrough (starting inventory, weapons, weapon stats, and boss health).",
            $"biorand-re7-{seed.ToString(CultureInfo.InvariantCulture)}-key-items.html",
            Encoding.UTF8.GetBytes(RenderHtml(seed)));

    private static string ResolveLocation(string sceneFile, Guid guid) {
        if (guid != Guid.Empty && KeyItemMapRepository.TryGetLocation(guid, out var mapLocation)) {
            return mapLocation.RoomName;
        }

        if (AreaDefinitionRepository.Default.GetDescription(sceneFile) is { } description) {
            return description;
        }

        return sceneFile;
    }

    private static string FormatCharacterName(MainCampaignCharacter character) => character switch {
        MainCampaignCharacter.Ethan => "Ethan",
        MainCampaignCharacter.ClancyVHS => "Clancy (VHS)",
        MainCampaignCharacter.Mia => "Mia",
        MainCampaignCharacter.MiaVHS => "Mia (VHS)",
        _ => character.ToString(),
    };

    private static int BossDisplayOrder(string bossId) => bossId switch {
        "MiaChainsaw" => 1,
        "JackShears" => 2,
        "MargeMutated" => 3,
        "JackMutated" => 4,
        _ => 100,
    };

    private readonly record struct WeaponPlacementKey(string SceneFile, Guid Guid) : IEquatable<WeaponPlacementKey> {
        public bool Equals(WeaponPlacementKey other)
            => Guid == other.Guid && string.Equals(SceneFile, other.SceneFile, StringComparison.OrdinalIgnoreCase);

        public override int GetHashCode()
            => HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(SceneFile), Guid);
    }
}

internal sealed record WalkthroughContent(
    int Seed,
    ImmutableArray<KeyItemHint> KeyItemHints,
    ImmutableArray<WalkthroughCharacterInventory> StartingInventories,
    ImmutableArray<WalkthroughWeaponPlacement> WeaponPlacements,
    ImmutableArray<WalkthroughWeaponStatRoll> WeaponStatRolls,
    ImmutableArray<WalkthroughBossHealthGroup> BossHealths);

internal sealed record WalkthroughCharacterInventory(
    string Character,
    ImmutableArray<WalkthroughInventoryItem> Items);

internal sealed record WalkthroughInventoryItem(
    string ItemId,
    string Name,
    int Count);

internal sealed record WalkthroughWeaponPlacement(
    int Chapter,
    string WeaponId,
    string WeaponName,
    string Source,
    string Location,
    string SceneFile,
    Guid Guid,
    float X,
    float Y,
    float Z,
    string Detail);

internal sealed record WalkthroughWeaponStatRoll(
    string WeaponId,
    string WeaponName,
    string Summary,
    ImmutableArray<WalkthroughStatEntry> Stats);

internal sealed record WalkthroughStatEntry(
    string Label,
    string Value);

internal sealed record WalkthroughBossHealthGroup(
    string BossName,
    ImmutableArray<WalkthroughBossHealth> Parts);

internal sealed record WalkthroughBossHealth(
    string BossId,
    string BossName,
    string PartLabel,
    float BaseHealth,
    float Health);
