using BioRand.RE7;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using IntelOrca.Biohazard.REE.Rsz;

namespace BioRand.RE7.Services;

internal class TemplateService {
    private const string TemplateSceneFileName = "template.scn";
    private const string EnemyFsmGeneratorTemplateName = "FsmGenerator";
    private readonly ScnFile _templateScnFile;
    private readonly RszScene _scene;
    private readonly IReeRandomizerContext _context;
    private readonly Dictionary<string, RszGameObject> _itemTemplates = new();
    private readonly HashSet<string> _dlcTemplates = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RszGameObject> _baseEnemyTemplates = new(StringComparer.Ordinal);

    public TemplateService(IReeRandomizerContext context) {
        _context = context;
        _templateScnFile = new(
            FileVersions.SceneFileVersion,
            EmbeddedData.GetFile($"{TemplateSceneFileName}.{FileVersions.SceneFileVersion}")
        );

        _scene = _templateScnFile.ReadScene(context.TypeRepository);
        _scene.VisitGameObjects(go => {
            if (go.Name.StartsWith("ItemTemplate")) {
                _itemTemplates.Add(go.Name.SubstringAfter("_"), go);
            }
        });
    }

    public RszGameObject GetObject(string name)
        => _scene.FindGameObject(name) ?? throw new Exception($"Object with name {name} not found in template scene!");

    public RszGameObject? TryGetObject(string name)
        => _scene.FindGameObject(name);

    public RszGameObject GetEnemyTemplate(string enemyID)
        => TryGetEnemyTemplate(enemyID)
           ?? throw new Exception($"Object with name EnemyTemplate_{enemyID} not found in template scene!");

    public RszGameObject? TryGetEnemyTemplate(string enemyID) {
        var template = TryGetObject($"EnemyTemplate_{enemyID}");
        if (template == null)
            return null;
        if (DlcContent.IsAllowed(_context))
            return template;
        if (!_baseEnemyTemplates.TryGetValue(enemyID, out var baseTemplate)) {
            baseTemplate = BaseGameEnemyTemplate.Adapt(_context, enemyID, template);
            _baseEnemyTemplates.Add(enemyID, baseTemplate);
        }
        return baseTemplate;
    }

    public RszGameObject GetEnemySpawnInfo(string enemyID)
        => GetObject($"EnemySpawnInfo_{enemyID}");

    public RszGameObject? TryGetEnemySpawnInfo(string enemyID)
        => TryGetObject($"EnemySpawnInfo_{enemyID}");

    public RszGameObject GetEnemyGenerator()
        => GetObject("EnemyGenerator");

    public RszGameObject GetEnemyFsmGenerator()
        => GetObject(EnemyFsmGeneratorTemplateName);

    public RszGameObject GetItemTemplate(string id) {
        if (!DlcContent.IsItemAllowed(_context, id))
            throw new IntelOrca.Biohazard.BioRand.RandomizerUserException($"Item '{id}' is unavailable in Base Game Only mode.");
        if (!_dlcTemplates.Contains(id) && DlcCampaignItems.Contains(id)) {
            if (!DlcCampaignItems.IsItemSelectable(_context, id))
                throw new InvalidOperationException($"DLC campaign item is not selectable: {id}");
            var template = GetItemTemplate("RemedyM");
            _itemTemplates[id] = CreateDlcItemTemplate(template, id);
            _dlcTemplates.Add(id);
        }
        if (!_dlcTemplates.Contains(id) && DlcCampaignWeapons.Contains(id)) {
            if (!DlcCampaignWeapons.IsWeaponSelectable(_context, id))
                throw new InvalidOperationException($"DLC campaign weapon is not selectable: {id}");
            var baseId = id switch {
                "CKnife" or "CH9_WP002" or "CH9_WP000" or "CH9_WP001" or "CH9_WP006" => "MiaKnife",
                "Grenadebomb" or "Thermatebomb" or "Stangrenadebomb" or "CH9_WP003" or "CH9_WP004" or "CH9_WP005" => "LiquidBomb",
                "Handgun_Albert_C" => "Handgun_M19",
                "Shotgun_Albert" => "MachineGun",
                _ => "Shotgun_DB",
            };
            var definition = WeaponDefinitionRepository.Default.FromWeaponId(
                ItemDefinitionRepository.Default.FromId(id)!.WeaponId!.Value);
            var nativeWeapon = ReadDlcWeaponComponent(id);
            _itemTemplates[id] = CreateDlcWeaponTemplate(GetItemTemplate(baseId), id, definition, nativeWeapon);
            _dlcTemplates.Add(id);
        }
        if (!_itemTemplates.ContainsKey(id) && ItemDrops.DlcCoinDrops.Any(coin => coin.Id == id)) {
            var template = GetItemTemplate("Coin");
            var item = template.FindComponent("app.Item")!.Set("ItemDataID", id);
            _itemTemplates.Add(id, template.AddOrUpdateComponent(item));
        }
        if (!_itemTemplates.ContainsKey(id) && BirthdaySkillVisuals.TryGetResources(id, out var resources)) {
            BirthdaySkillVisuals.CopyRequiredFiles(_context, id);
            var template = GetItemTemplate("Coin");
            var mesh = template.FindComponent("via.render.Mesh")!
                .Set("Mesh", new RszResourceNode(resources.Mesh))
                .Set("Material", new RszResourceNode(resources.Material));
            var item = template.FindComponent("app.Item")!.Set("ItemDataID", id);
            _itemTemplates.Add(id, template.AddOrUpdateComponent(mesh).AddOrUpdateComponent(item));
        }
        _itemTemplates.TryGetValue(id, out RszGameObject? result);
        return result ?? throw new Exception($"Item template {id} not found in template scene!");
    }

    internal static RszGameObject CreateDlcItemTemplate(RszGameObject template, string id) {
        return template.WithName($"ItemTemplate_{id}").WithPrefab("").Visit(node => {
            if (node is not RszObjectNode obj) return node;
            return obj.Type.Name switch {
                "app.Item" => obj.Set("ItemDataID", id),
                "app.fsm.ItemAddTest" => obj.Set("_ItemDataID", id),
                _ => obj,
            };
        });
    }

    internal static RszGameObject CreateDlcWeaponTemplate(RszGameObject template, string id, WeaponDefinition definition, RszObjectNode nativeWeapon) {
        return template.WithName($"ItemTemplate_{id}").WithPrefab("").Visit(node => {
            if (node is not RszObjectNode obj) return node;
            return obj.Type.Name switch {
                "app.Item" => obj.Set("ItemDataID", id),
                "app.fsm.ItemAddTest" => obj.Set("_ItemDataID", id),
                "app.WeaponGun" or "app.Weapon" or "app.CH8WeaponThrowable" or "app.CH9Weapon1500" or "app.CH9Weapon1800" or "app.CH9Weapon1900" => nativeWeapon,
                "via.render.Mesh" => obj.Set("Mesh", new RszResourceNode(definition.Mesh))
                    .Set("Material", new RszResourceNode(definition.Material)),
                _ => obj,
            };
        });
    }

    public RszGameObject RebindDlcPickup(RszGameObject pickup, string originalId, string id) {
        if (!DlcCampaignWeapons.Contains(id)) return pickup;
        var weapon = ReadDlcWeaponComponent(id);
        return pickup.Visit(node => node is RszObjectNode obj ? obj.Type.Name switch {
            "app.Weapon" or "app.WeaponGun" or "app.CH8WeaponThrowable" or "app.CH9Weapon1500" or "app.CH9Weapon1800" or "app.CH9Weapon1900" => weapon,
            "app.fsm.ItemAddTest" when obj.Get<string>("_ItemDataID") == originalId => obj.Set("_ItemDataID", id),
            _ => obj,
        } : node);
    }

    private RszObjectNode ReadDlcWeaponComponent(string id) {
        var source = DlcCampaignWeapons.Sources.Single(w => w.ItemId == id);
        var inventory = _context.GetPfbFile(source.CampaignPrefab.Of() + ".17")
            .ReadScene(_context.TypeRepository);
        return inventory.GetGameObjects().SelectMany(g => g.Components)
            .Single(c => c.Type.Name is "app.Weapon" or "app.WeaponGun" or "app.CH8WeaponThrowable" or "app.CH9Weapon1500" or "app.CH9Weapon1800" or "app.CH9Weapon1900");
    }
}
