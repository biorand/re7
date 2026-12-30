using BioRand.RE7.Models;
using Enums.app;
using System.Collections.Immutable;

namespace BioRand.RE7.Metadata;

public sealed class WeaponDefinitionRepository {
    private static WeaponDefinitionRepository? _default;
    private static readonly object _defaultLock = new();
    public ImmutableList<WeaponDefinition> WeaponDefinitions { get; private set; } = [];
    public ImmutableDictionary<WeaponID, WeaponDefinition> IdToWeaponMap { get; private set; } = [];

    private readonly List<WeaponID> _restrictedWeapons =[
        WeaponID.GimmickKnife, WeaponID.GoldenBar, WeaponID.Lantern_C,
        WeaponID.Lighter_Z
    ];

    private const string WeaponDefinitionFileName = "weapon_definitions.json";

    public static WeaponDefinitionRepository Default {
        get {
            if (_default == null) {
                lock (_defaultLock) {
                    if (_default == null) {
                        _default = FromWeapons(EmbeddedData.GetFile(WeaponDefinitionFileName)
                            .DeserializeJson<List<WeaponDefinition>>());
                    }
                }
            }

            return _default;
        }
    }

    internal static WeaponDefinitionRepository FromWeapons(IEnumerable<WeaponDefinition> weapons) {
        var repository = new WeaponDefinitionRepository();
        repository.Initialize(weapons);
        return repository;
    }

    private void Initialize(IEnumerable<WeaponDefinition> baseWeapons) {
        var dlcOverrides = DlcCampaignWeapons.CreateWeaponDefinitions()
            .ToDictionary(x => x.WeaponId);
        WeaponDefinitions = baseWeapons
            .Where(x => !dlcOverrides.ContainsKey(x.WeaponId))
            .Concat(dlcOverrides.Values)
            .ToImmutableList();
        IdToWeaponMap = WeaponDefinitions.ToImmutableDictionary(x => x.WeaponId, x => x);
    }

    public WeaponDefinition FromWeaponId(string id)
        => IdToWeaponMap[Enum.Parse<WeaponID>(id)];

    public WeaponDefinition FromWeaponId(WeaponID id)
        => IdToWeaponMap[id];

    public void Restrict(WeaponID wp) {
        _restrictedWeapons.Add(wp);
    }

    public List<ItemID> GetAmmoTypes(WeaponID wp) {
        IdToWeaponMap.TryGetValue(wp, out WeaponDefinition? wpDefinition);
        return wpDefinition?.BulletItemIDs ?? new();
    }

    public bool IsRestricted(WeaponID wp) =>
        _restrictedWeapons.Contains(wp);

    public List<WeaponDefinition> Guns
        => WeaponDefinitions
            .Where(wp => wp.IsSelectable)
            .Where(wp => wp.IsGun)
            .Where(wp => wp.UserType == Enums.app.CharacterDefine.Type.Player)
            .Where(wp => ItemDefinitionRepository.Default.FromWeaponId(wp.WeaponId) != null)
            .ToList();

    public List<WeaponDefinition> MeleeWeapons
        => WeaponDefinitions
            .Where(wp => wp.IsSelectable)
            .Where(wp => !wp.IsGun)
            .Where(wp => wp.UserType == Enums.app.CharacterDefine.Type.Player)
            .Where(wp => ItemDefinitionRepository.Default.FromWeaponId(wp.WeaponId) != null)
            .ToList();

    public List<WeaponDefinition> PlayerWeapons
        => WeaponDefinitions
            .Where(wp => wp.IsSelectable)
            .Where(wp => wp.UserType == Enums.app.CharacterDefine.Type.Player)
            .ToList();

    public List<WeaponDefinition> EnemyWeapons
        => WeaponDefinitions
            .Where(wp => wp.IsSelectable)
            .Where(wp => wp.UserType == Enums.app.CharacterDefine.Type.Enemy)
            .ToList();
}
