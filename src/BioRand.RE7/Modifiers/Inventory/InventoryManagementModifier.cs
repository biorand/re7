using IntelOrca.Biohazard.BioRand.REE;
using BioRand.RE7;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.InventoryManagement)]
internal class InventoryManagementModifier(IReeRandomizerContext context) : Modifier {
    internal const string ConfigKey = "inventory-unrestricted-management";

    private static readonly HashSet<string> TransferableItemDataIds = new(StringComparer.Ordinal){
        "BlueBlaster",
        "RedBlaster",
    };

    private readonly string _birthdayResourceItemSettingsPath =
        "prefab/item/resourceitemsettings_birthday.user".UserFile();

    private bool Enabled => DlcContent.IsAllowed(context)
        && context.GetConfigOption(ConfigKey, true);

    public override void LogState(RandomizerLogger logger)
        => logger.LogLine($"Unrestricted inventory management: {Enabled}");

    public override void Apply(RandomizerLogger logger) {
        if (!Enabled) {
            return;
        }

        if (!context.Exists(_birthdayResourceItemSettingsPath)) {
            return;
        }

        var settings = context.DeserializeUserFile<app.ItemSettings>(_birthdayResourceItemSettingsPath);
        var changed = false;
        foreach (var setting in settings._Settings) {
            if (TransferableItemDataIds.Contains(setting.ItemDataID) && !setting.CanStoreItembox) {
                setting.CanStoreItembox = true;
                changed = true;
            }
        }

        if (changed) {
            context.SerializeUserFile(_birthdayResourceItemSettingsPath, settings);
        }
    }
}
