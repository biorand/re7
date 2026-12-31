using BioRand.RE7.Scenes;
using IntelOrca.Biohazard.REE.Rsz;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Patches;

internal class GuestHouseHealingPatch(IReeRandomizerContext context) : IPatch {
    internal static readonly string ScenePath = "environment/scene/chapter1/c01_bathroom01.scn".SceneFile();
    internal static readonly Guid DrawerGuid = new("be9e9bb7-e25d-00f8-2788-7d5afcdfb432");

    public void Apply() {
        context.EditScene(ScenePath, scene => {
            var gameObject = scene.FindGameObject(DrawerGuid)!;
            var drawer = gameObject.FindComponent<app.InteractDrawer>()!;
            drawer.SetItemID = "RemedyL";
            drawer.ChangeStackNum = 1;
            drawer.IsHardNoItem = false;
            return scene.UpdateGameObject(gameObject.AddOrUpdateComponent(drawer));
        });
    }
}
