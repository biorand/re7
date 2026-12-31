using BioRand.RE7;
using BioRand.RE7.Commands;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using BioRand.RE7.Services;

namespace BioRand.RE7.Patches;

internal class WeaponPatch(IReeRandomizerContext context) : IPatch {
    private readonly string _weaponPrefabPath = "prefab/item/resourceitemsettings.user".UserFile();

    public void Apply() {
        var problematicWeapons = WeaponDefinitionRepository.Default.PlayerWeapons
            .Where(wp => ItemDefinitionRepository.Default.FromWeaponId(wp.WeaponId)!.IsStoryProgressionItem)
            .Select(wp => wp.WeaponId.ToString());

        context.ModifyUserFile<app.ItemSettings>(_weaponPrefabPath, root => {
            foreach (var setting in root._Settings) {
                if (!problematicWeapons.Contains(setting.ItemDataID))
                    continue;

                setting.MaxStackNum = 2;
            }

            return root;
        });
    }
}
