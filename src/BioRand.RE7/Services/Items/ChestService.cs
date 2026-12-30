using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using BioRand.RE7.Extensions;
using BioRand.RE7.Modifiers;
using IntelOrca.Biohazard.REE.Rsz;
using System.Numerics;
using System.Collections.Immutable;
using IntelOrca.Biohazard.BioRand.REE;

namespace BioRand.RE7.Services;

internal class ChestService(IReeRandomizerContext context) {
    private readonly RszGameObject _chestTemplate = PrepareUnlockedTemplate(context.GetService<TemplateService>().GetObject("Chest"));
    private readonly Dictionary<string, RszGameObject> _weaponCache = new();
    private readonly Rng _rng = context.GetRng("drops/weapon-chests");
    private readonly Rng _templateRng = context.GetRng("drops/weapon-chests/template-instances");

    private static RszGameObject PrepareUnlockedTemplate(RszGameObject chest) {
        var drawer = chest.Children.Single(child => child.Name == "InteractDrawer");
        drawer = drawer.WithSettings(drawer.Settings.Set("Update", true).Set("Draw", true));
        chest = chest.WithChildren([drawer]);
        return chest.WithComponents(chest.Components.Select(component => component.Visit(node => {
            if (node is not RszObjectNode obj) return node;
            return obj.Type.Name switch {
                "app.fsm.InteractTest" => obj.SetField("InteractObj", drawer.Guid),
                "app.fsm.ActivateObject" => obj.SetField("GameObj", drawer.Guid),
                "app.ObjectSet" => obj.SetField("GameObj", chest.Guid),
                _ => node,
            };
        })).ToImmutableArray());
    }

    private RszGameObject GetCachedWeaponOrCreate(string weaponId) {
        if (!_weaponCache.ContainsKey(weaponId))
            _weaponCache[weaponId] = context.GetService<TemplateService>().GetItemTemplate(weaponId);
        return _weaponCache[weaponId];
    }

    public RszScene PlaceWeaponChest(RandomizerLogger logger, RszScene scene, ItemPlacement placement) {
        var weaponDrop = context.GetService<ItemRandomizer>().GetRandomGun(_rng, allowReoccurance: false);
        if (weaponDrop == null) {
            logger.LogLine("Failed to get random weapon! Empty weapon pool.");
            return scene;
        }

        var transform = new GeneratedViaTransform(){
            Position = new Vector3(placement.PosX, placement.PosY, placement.PosZ),
            Rotation = placement.Rotation,
            Scale = Vector3.One,
            ParentJoint = "",
            SameJointsContraint = false,
            AbsoluteScaling = false,
            JointFastLockScene = false,
            JointSegmentScale = false
        };

        var weaponGuid = _rng.NextGuid();
        var weapon = GetCachedWeaponOrCreate(weaponDrop.Id)
            .CloneWithNewGuids(_templateRng, weaponGuid)
            .PreparePickupInteractionsForPlacement()
            .PrepareWeaponPickupInteractionGameObjects();

        weapon = weapon.WithSettings(
            weapon.Settings
                .Set("Update", false)
                .Set("Draw", false)
        );

        weapon = weapon.AddOrUpdateComponent(new GeneratedViaTransform() {
            Position = Vector3.Zero,
            Rotation = Quaternion.Identity,
            Scale = Vector3.One,
            ParentJoint = ""
        });

        var chest = _chestTemplate.CloneWithNewGuids(_templateRng);
        chest = chest.AddOrUpdateComponent(transform);
        var interactDrawer = chest.Children.Single(c => c.Name == "InteractDrawer");
        var interactDrawerComponent = interactDrawer.FindComponent<app.InteractDrawer>()!;
        interactDrawerComponent.SaveGUID = _templateRng.NextGuid();
        interactDrawerComponent.SetItemID = "";
        interactDrawerComponent.ChangeStackNum = -1;
        interactDrawerComponent.UseDrawerPos = false;
        interactDrawerComponent.IsDirectGameObjectSet = true;
        interactDrawerComponent.DirectSetGameObject = weaponGuid;
        interactDrawer = interactDrawer.AddOrUpdateComponent(interactDrawerComponent);
        interactDrawer = interactDrawer.AddOrUpdateChild(weapon);
        chest = chest.AddOrUpdateChild(interactDrawer);

        scene = scene.Add(chest);

        context.GetService<WalkthroughService>().RecordWeaponPlacement(
            placement.SceneFile,
            ExtraPlacementModifier.GetGeneratedItemGuid(placement),
            placement.Chapter,
            weaponDrop.Id,
            weaponDrop.Name ?? weaponDrop.Id,
            "Weapon chest",
            placement.Comment ?? "",
            placement.PosX,
            placement.PosY,
            placement.PosZ);

        logger.LogLine($"[EXTRA] Chest at {transform.Position} in {placement.SceneFile} containing {weapon.Name}");
        return scene;
    }
}
