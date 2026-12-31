using app;
using Enums.app;
using Enums.app.Item;
using IntelOrca.Biohazard.REE.Messages;
using IntelOrca.Biohazard.REE.Package;
using IntelOrca.Biohazard.REE.Rsz;
using System.Text.RegularExpressions;
using BioRand.RE7;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using BioRand.RE7.Services;

namespace BioRand.RE7.Commands;

internal static partial class WeaponDefinitionGenerator {
    public const string FileName = "weapon_definitions.json";

    private const string BaseWeaponPrefix = "natives/stm/prefab/weapon/";
    private const string Ch8WeaponPrefix = "natives/stm/ch8/prefab/weapon/";
    private const string Ch9WeaponPrefix = "natives/stm/ch9/prefab/weapon/";
    private const string BaseItemSettingsPath = "natives/stm/prefab/item/resourceitemsettings.user.2";
    private const string Ch8ItemSettingsPath = "natives/stm/ch8/prefab/item/resourceitemsettings_chapter8.user.2";
    private const string Ch9ItemSettingsPath = "natives/stm/ch9/prefab/item/resourceitemsettings_chapter9.user.2";
    private const string BaseMessagePath = "natives/stm/message/ui_item_mes.msg.17";
    private const string Ch8MessagePath = "natives/stm/ch8/message/ch8_item_mes.msg.17";
    private const string Ch9MessagePath = "natives/stm/message/ch9_item_mes.msg.17";

    private static readonly HashSet<string> WeaponExclusions = new(StringComparer.OrdinalIgnoreCase) {
        "wp2170",
        "wp1370",
    };

    private static readonly HashSet<WeaponID> ExcludedWeaponIds = [
        WeaponID.Hand,
        WeaponID.Candle,
        WeaponID.Glasses,
        WeaponID.LiquidBomb,
        WeaponID.HandLight,
        WeaponID.ChainCutter,
        WeaponID.Lantern,
        WeaponID.LanternBar,
        WeaponID.GlassPiece,
        WeaponID.Lantern_C,
        WeaponID.Lighter_Z,
    ];

    [GeneratedRegex("natives/stm/(?:ch[89]/)?prefab/weapon.*_item\\.pfb.*", RegexOptions.IgnoreCase)]
    private static partial Regex ItemPrefabRegex();

    [GeneratedRegex(@"wp\d*", RegexOptions.IgnoreCase)]
    private static partial Regex WeaponModelIdRegex();

    public static List<WeaponDefinition> Generate(
        IPakFile pak,
        bool includeDlc = false,
        PakList? pakList = null,
        RszTypeRepository? rszRepository = null) {
        pakList ??= EmbeddedData.PakList;
        rszRepository ??= EmbeddedData.RszTypeRepository;

        var pakPaths = pakList.Entries
            .Where(path => pak.GetEntryData(path) != null)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();

        var nameLookup = BuildNameLookup(pak, rszRepository, includeDlc);
        var definitions = new List<WeaponDefinition>();

        CollectWeaponsFromPrefix(pak, rszRepository, pakPaths, nameLookup, BaseWeaponPrefix, selectable: null, definitions);

        if (includeDlc) {
            CollectWeaponsFromPrefix(pak, rszRepository, pakPaths, nameLookup, Ch8WeaponPrefix, selectable: false, definitions);
            CollectWeaponsFromPrefix(pak, rszRepository, pakPaths, nameLookup, Ch9WeaponPrefix, selectable: false, definitions);
        }

        return [.. definitions
            .OrderBy(it => it.WeaponId)
            .DistinctBy(it => it.WeaponId)];
    }

    public static string GenerateJson(
        IPakFile pak,
        bool includeDlc = false,
        PakList? pakList = null,
        RszTypeRepository? rszRepository = null)
        => DataGenJson.Serialize(Generate(pak, includeDlc, pakList, rszRepository));

    private static void CollectWeaponsFromPrefix(
        IPakFile pak,
        RszTypeRepository rszRepository,
        List<string> pakPaths,
        Dictionary<string, string?> nameLookup,
        string prefix,
        bool? selectable,
        List<WeaponDefinition> result) {
        foreach (var path in pakPaths) {
            if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                !path.Contains(".pfb", StringComparison.OrdinalIgnoreCase)) {
                continue;
            }

            var data = pak.GetEntryData(path);
            if (data == null)
                continue;

            var pfbFile = new PfbFile(FileVersions.PfbFileVersion, data);
            var scene = pfbFile.ReadScene(rszRepository);
            var go = scene.GetGameObjects().FirstOrDefault(
                g => FindWeaponComponent(g, includeDlcSubclasses: selectable == false) != null);
            if (go == null)
                continue;

            var weaponNode = FindWeaponComponent(go, includeDlcSubclasses: selectable == false)!;
            var isGun = IsWeaponGunType(weaponNode.Type);
            var mesh = go.FindComponent("via.render.Mesh");
            var meshPath = mesh?.Children[2].ToString() ?? "";
            var materialPath = mesh?.Children[3].ToString() ?? "";
            var id = ExtractModelId(string.IsNullOrEmpty(meshPath) ? go.Name : meshPath);
            if (string.IsNullOrEmpty(id) || WeaponExclusions.Contains(id))
                continue;

            var weaponId = weaponNode.Get<WeaponID>("WeaponID");
            if (ExcludedWeaponIds.Contains(weaponId) || WeaponExclusions.Contains(id))
                continue;

            var userType = weaponNode.Get<Enums.app.CharacterDefine.Type>("UserType");
            var isInventoryWeapon = weaponNode.Get<bool>("IsInventoryWeapon");
            var adaptiveTriggerPaths = GetAdaptiveTriggerPaths(weaponNode);
            var rcolPaths = GetRcolPaths(id, pakPaths);
            var damage = GetDamageStats(
                pak,
                rszRepository,
                rcolPaths,
                weaponId.ToString(),
                rcolPaths.Any(p => p.Contains("defaultbullet", StringComparison.OrdinalIgnoreCase)));
            nameLookup.TryGetValue(weaponId.ToString(), out var name);

            if (!isGun) {
                var motlistPaths = pakPaths
                    .Where(p => p.Contains(id, StringComparison.OrdinalIgnoreCase) &&
                                p.EndsWith($".motlist.{FileVersions.MotlistFileVersion}", StringComparison.OrdinalIgnoreCase))
                    .ToList()
                    .EmptyToNull();
                var pfbPath = FindWeaponPrefabPath(pakPaths, prefix, id, weaponId, path);

                result.Add(new WeaponDefinition {
                    WeaponId = weaponId,
                    Id = id,
                    IsGun = false,
                    Name = name,
                    UserType = userType,
                    AdaptiveTriggerUserDataPaths = adaptiveTriggerPaths,
                    IsInventoryWeapon = isInventoryWeapon,
                    BulletItemIDs = null,
                    IsBulletStackNumInfinity = false,
                    IsLoadNumInfinity = false,
                    Mesh = meshPath,
                    Material = materialPath,
                    MaxLoadNum = 0,
                    Damage = damage,
                    UserParamsPath = null,
                    RcolPaths = rcolPaths,
                    MotlistPaths = motlistPaths,
                    PrefabPath = pfbPath,
                    Range = null,
                    Selectable = selectable,
                });
            } else {
                var weaponGunComponent = RszSerializer.Deserialize<WeaponGun>(weaponNode)!;
                var userParamsPath = weaponGunComponent.WeaponGunParameter.Path.EmptyToNullStr();
                var userParamsPathFull = userParamsPath == null
                    ? null
                    : $"natives/stm/{userParamsPath.ToLowerInvariant()}.{FileVersions.UserFileVersion}";

                WeaponGunParameter? weaponParams = null;
                if (userParamsPathFull != null && pak.GetEntryData(userParamsPathFull) is { } paramData) {
                    var weaponParamsFile = new UserFile(paramData);
                    weaponParams = RszSerializer.Deserialize<WeaponGunParameter>(weaponParamsFile.GetObjects(rszRepository)[0]);
                }

                var motlistPaths = pakPaths
                    .Where(p => p.EndsWith($"{id}.motlist.{FileVersions.MotlistFileVersion}", StringComparison.OrdinalIgnoreCase))
                    .ToList()
                    .EmptyToNull();
                var pfbPath = FindWeaponPrefabPath(pakPaths, prefix, id, weaponId, path);

                result.Add(new WeaponDefinition {
                    WeaponId = weaponGunComponent.WeaponID,
                    Id = id,
                    Name = name,
                    IsGun = true,
                    BulletItemIDs = weaponGunComponent.BulletInfoList.Select(b => b.BulletItemID).ToList(),
                    Mesh = meshPath,
                    Material = materialPath,
                    UserType = weaponGunComponent.UserType,
                    AdaptiveTriggerUserDataPaths = adaptiveTriggerPaths,
                    IsInventoryWeapon = weaponGunComponent.IsInventoryWeapon,
                    UserParamsPath = userParamsPathFull,
                    RcolPaths = rcolPaths,
                    Damage = damage,
                    IsBulletStackNumInfinity = weaponParams?.IsBulletStackNumInfinity,
                    IsLoadNumInfinity = weaponParams?.IsLoadNumInfinity,
                    MaxLoadNum = weaponParams?.MaxLoadNum,
                    Range = weaponParams?.Range,
                    MotlistPaths = motlistPaths,
                    PrefabPath = pfbPath,
                    Selectable = selectable,
                });
            }
        }
    }

    private static RszObjectNode? FindWeaponComponent(RszGameObject gameObject, bool includeDlcSubclasses)
        => gameObject.Components.FirstOrDefault(c => IsWeaponType(c.Type, includeDlcSubclasses));

    private static bool IsWeaponType(RszType? type, bool includeDlcSubclasses) {
        if (type == null)
            return false;
        if (!includeDlcSubclasses &&
            (type.Name.StartsWith("app.CH8", StringComparison.Ordinal) ||
             type.Name.StartsWith("app.CH9", StringComparison.Ordinal) ||
             type.Name == "app.WeaponBomb")) {
            return false;
        }

        for (var current = type; current != null; current = current.Parent) {
            if (current.Name is "app.Weapon" or "app.WeaponGun")
                return true;
        }

        return false;
    }

    private static bool IsWeaponGunType(RszType? type) {
        for (var current = type; current != null; current = current.Parent) {
            if (current.Name == "app.WeaponGun")
                return true;
        }

        return false;
    }

    private static List<string>? GetAdaptiveTriggerPaths(RszObjectNode weaponNode) {
        var paths = new List<string?> {
            GetResourcePath(weaponNode, "HoldAdaptiveTriggerUserData"),
            GetResourcePath(weaponNode, "FireAdaptiveTriggerUserData"),
            GetResourcePath(weaponNode, "ActiveAdaptiveTriggerUserData"),
        };
        return paths.Choose().ToList().EmptyToNull();
    }

    private static string? GetResourcePath(RszObjectNode node, string fieldName) {
        var index = node.Type.FindFieldIndex(fieldName);
        if (index < 0)
            return null;

        return node.Children[index] switch {
            RszUserDataNode userData when !string.IsNullOrEmpty(userData.Path) => userData.Path,
            RszResourceNode resource when !string.IsNullOrEmpty(resource.Value) => resource.Value,
            _ => null,
        };
    }

    private static string? FindWeaponPrefabPath(
        List<string> pakPaths,
        string prefix,
        string modelId,
        WeaponID weaponId,
        string fallbackPath) {
        var scopedPaths = pakPaths.Where(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        return scopedPaths.FirstOrDefault(p =>
            p.Contains($"prefab/weapon/{modelId}.pfb.{FileVersions.PfbFileVersion}", StringComparison.OrdinalIgnoreCase) ||
            (p.Contains($"prefab/weapon/{modelId}_", StringComparison.OrdinalIgnoreCase) && ItemPrefabRegex().IsMatch(p)) ||
            (p.Contains(weaponId.ToString(), StringComparison.InvariantCultureIgnoreCase) && ItemPrefabRegex().IsMatch(p)))
            ?? fallbackPath;
    }

    private static Dictionary<string, string?> BuildNameLookup(
        IPakFile pak,
        RszTypeRepository rszRepository,
        bool includeDlc) {
        var lookup = new Dictionary<string, string?>(StringComparer.Ordinal);
        AddNameLookupSource(pak, rszRepository, BaseItemSettingsPath, BaseMessagePath, lookup);

        if (includeDlc) {
            AddNameLookupSource(pak, rszRepository, Ch8ItemSettingsPath, Ch8MessagePath, lookup);
            AddNameLookupSource(pak, rszRepository, Ch9ItemSettingsPath, Ch9MessagePath, lookup);
        }

        return lookup;
    }

    private static void AddNameLookupSource(
        IPakFile pak,
        RszTypeRepository rszRepository,
        string settingsPath,
        string messagePath,
        Dictionary<string, string?> lookup) {
        var settingsData = pak.GetEntryData(settingsPath);
        var messageData = pak.GetEntryData(messagePath);
        if (settingsData == null || messageData == null)
            return;

        var msgFile = new MsgFile(messageData);
        var userFile = new UserFile(settingsData);
        var settings = RszSerializer.Deserialize<ItemSettings>(userFile.GetObjects(rszRepository)[0]);
        if (settings == null)
            return;

        foreach (var setting in settings._Settings) {
            if (setting.Category is not (ItemCategoryType.Weapon or ItemCategoryType.StackWeapon))
                continue;

            var name = msgFile.FindMessage(setting.NameMsg)?.Values
                .Where(v => v.Language == LanguageId.English)
                .Select(v => v.Text)
                .FirstOrDefault();
            lookup.TryAdd(setting.ItemDataID, name);
        }
    }

    private static string ExtractModelId(string value)
        => WeaponModelIdRegex().Match(value).Groups[0].Value.ToLowerInvariant();

    private static List<string> GetRcolPaths(string weaponId, List<string> pakPaths) {
        if (weaponId == "wp0060") {
            return ["collision/collider/weapon/wp0060/wp0060_chainsaw.rcol".RcolFile()];
        }

        if (weaponId == "wp1110") {
            return [
                "collision/collider/weapon/acidbullets.rcol".RcolFile(),
                "collision/collider/weapon/flamebullets.rcol".RcolFile(),
            ];
        }

        if (weaponId == "wp1270") {
            return ["collision/collider/weapon/liquidbomb.rcol".RcolFile()];
        }

        var matched = pakPaths
            .Where(p => p.Contains(weaponId, StringComparison.OrdinalIgnoreCase) &&
                        p.EndsWith($".rcol.{FileVersions.RcolFileVersion}", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (matched.Count > 0) {
            return matched;
        }

        return ["collision/collider/weapon/defaultbullet.rcol".RcolFile()];
    }

    private static Dictionary<string, WeaponDamageStats> GetDamageStats(
        IPakFile pak,
        RszTypeRepository rszRepository,
        List<string> rcolPaths,
        string weaponId,
        bool isDefaultBulletWeapon) {
        var result = new Dictionary<string, WeaponDamageStats>();

        foreach (var rcolPath in rcolPaths) {
            var data = pak.GetEntryData(rcolPath);
            if (data == null)
                continue;

            var rcolFile = new RcolFile(FileVersions.RcolFileVersion, data).ToBuilder(rszRepository);
            var requestSets = isDefaultBulletWeapon
                ? rcolFile.RequestSets.Where(rs => rs.Name.Equals(weaponId, StringComparison.InvariantCultureIgnoreCase))
                : rcolFile.RequestSets;

            foreach (var requestSet in requestSets) {
                if (requestSet?.UserData?.Type.Name != "app.Collision.AttackUserData")
                    continue;

                var attackUserData = RszSerializer.Deserialize<app.Collision.AttackUserData>(requestSet.UserData!)!;
                if (attackUserData.Damage > 0 || attackUserData.Stun > 0) {
                    result.TryAdd($"{Path.GetFileNameWithoutExtension(rcolPath)}/{requestSet.Name}", new WeaponDamageStats {
                        Damage = attackUserData.Damage,
                        Stun = attackUserData.Stun,
                    });
                }
            }
        }

        return result;
    }
}
