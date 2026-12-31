using IntelOrca.Biohazard.BioRand;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Services;

internal class GoldenCrowbarInventoryImport(IReeRandomizerContext context) {
    internal const string ItemId = "GoldenBar";
    internal const string MeshPath = "Weapon/wp1370_GoldenBar/wp1370_GoldenBar.mesh";
    internal const string MaterialPath = "Weapon/wp1370_GoldenBar/wp1370.mdf2";

    internal static readonly string BirthdaySettingsPath = "prefab/item/resourceitemsettings_birthday.user".UserFile();
    internal static readonly string CampaignSettingsPath = "prefab/item/resourceitemsettings.user".UserFile();
    internal static readonly string BirthdayMessagePath = "message/ui_birthday_mes.msg".MessageFile();
    internal static readonly string ItemMessagePath = "message/ui_item_mes.msg".MessageFile();

    internal static readonly string[] DlcDependencies = [
        "natives/stm/prefab/weapon/wp1370_goldenbar/item/wp1370_goldenbar_item.pfb.17",
        "natives/stm/collision/collider/weapon/wp1370/wp1370_goldenbar.rcol.20",
        "natives/stm/vfx/vfx_provider/vfx_epv_weapon_id/epv_wp1370/epvc_wp1370.pfb.17",
    ];

    public void Apply() {
        var goldenCrowbar = context.DeserializeUserFile<app.ItemSettings>(BirthdaySettingsPath)
            ._Settings.Single(item => item.ItemDataID == ItemId);
        context.ModifyUserFile<app.ItemSettings>(CampaignSettingsPath, settings => {
            settings._Settings.RemoveAll(item => item.ItemDataID == ItemId);
            settings._Settings.Add(goldenCrowbar);
            return settings;
        });

        foreach (var path in DlcDependencies) {
            var data = context.TryGetFile(path) ?? throw new RandomizerUserException(
                $"Unable to read Golden Crowbar dependency '{path}'.");
            context.SetFile(path, data);
        }

        var birthdayMessages = context.GetMsgFile(BirthdayMessagePath);
        context.ModifyMsgFile(ItemMessagePath, messages => {
            BirthdaySkillInventoryImport.CopyMessageIfMissing(messages, birthdayMessages, goldenCrowbar.NameMsg);
            BirthdaySkillInventoryImport.CopyMessageIfMissing(messages, birthdayMessages, goldenCrowbar.ManualMsg);
        });
    }
}
