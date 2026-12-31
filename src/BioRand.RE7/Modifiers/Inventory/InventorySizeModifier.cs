using BioRand.RE7.Scenes;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Rsz;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.InventorySize)]
internal class InventorySizeModifier(IReeRandomizerContext context) : Modifier {
    internal const string EthanConfigKey = "random-starting-inventory-size-ethan";
    internal const string MiaConfigKey = "random-starting-inventory-size-mia";

    private const string InventoryType = "app.Inventory";
    private const string SetExtendActionType = "app.fsm.SetInventoryExtend";
    private const string LevelField = "_ExtendLv";
    private const string ActionLevelField = "_SetExtendLv";
    private const string ActionSetsLevelField = "isSetExtendLv";
    private const string EthanNamePrefix = "Pl00";
    private const string MiaNamePrefix = "Pl2";

    internal static readonly string[] EthanPlayerScenePaths = [
        "scenes/chapter/chapter1.scn".SceneFile(),
        "scenes/chapter/chapter123.scn".SceneFile(),
        "scenes/chapter/chapter3.scn".SceneFile(),
        "scenes/chapter/chapter324.scn".SceneFile(),
        "scenes/chapter/chapter4/player_c04_pl0000.scn".SceneFile(),
    ];

    internal static readonly string[] MiaPlayerScenePaths = [
        "scenes/chapter/chapter0.scn".SceneFile(),
        "scenes/chapter/chapter4/player_c04_pl2000.scn".SceneFile(),
        "scenes/chapter/ff030.scn".SceneFile(),
        "scenes/chapter/ff050.scn".SceneFile(),
    ];

    internal static readonly string[] MiaSetLevelScenePaths = [
        "leveldesign/fsm/ff050/level_fsm_ff050.scn".SceneFile(),
    ];

    private int EthanLevel => GetConfiguredLevel(EthanConfigKey);
    private int MiaLevel => GetConfiguredLevel(MiaConfigKey);

    public override void LogState(RandomizerLogger logger) {
        logger.LogLine($"Ethan inventory level: {EthanLevel}");
        logger.LogLine($"Mia inventory level: {MiaLevel}");
    }

    public override void Apply(RandomizerLogger logger) {
        RaisePlayers(logger, EthanPlayerScenePaths, EthanNamePrefix, EthanLevel);
        RaisePlayers(logger, MiaPlayerScenePaths, MiaNamePrefix, MiaLevel);
        RaiseSetActions(logger, MiaSetLevelScenePaths, MiaLevel);
    }

    private int GetConfiguredLevel(string configKey) => GetLevel(context.GetConfigOption(configKey, "12"));

    internal static int GetLevel(string? slots) => slots switch {
        "16" => 1,
        "20" => 2,
        _ => 0,
    };

    private void RaisePlayers(RandomizerLogger logger, string[] paths, string namePrefix, int level) {
        if (level == 0) {
            return;
        }

        foreach (var path in paths) {
            var raised = 0;
            context.EditScene(path, scene => scene.Visit(node => {
                if (node is not RszGameObject player ||
                    !player.Name.StartsWith(namePrefix, StringComparison.Ordinal)) {
                    return node;
                }

                return player.WithComponents([.. player.Components.Select(component => {
                    if (component.Type.Name != InventoryType || component.Get<int>(LevelField) >= level) {
                        return component;
                    }

                    raised++;
                    return component.SetField(LevelField, level);
                })]);
            }));

            if (raised != 1) {
                throw new RandomizerUserException(
                    $"Expected one {namePrefix}* inventory below level {level} in {path}, found {raised}.");
            }

            logger.LogLine($"Inventory level {level} for {namePrefix}* in {path}.");
        }
    }

    private void RaiseSetActions(RandomizerLogger logger, string[] paths, int level) {
        if (level == 0) {
            return;
        }

        foreach (var path in paths) {
            var actions = 0;
            var raised = 0;
            context.EditScene(path, scene => scene.Visit(node => {
                if (node is not RszObjectNode action ||
                    action.Type.Name != SetExtendActionType ||
                    !action.Get<bool>(ActionSetsLevelField)) {
                    return node;
                }

                actions++;
                if (action.Get<int>(ActionLevelField) >= level) {
                    return node;
                }

                raised++;
                return action.SetField(ActionLevelField, level);
            }));

            if (actions == 0) {
                throw new RandomizerUserException($"Expected an inventory size action in {path}.");
            }

            logger.LogLine($"Raised {raised} inventory size action(s) to level {level} in {path}.");
        }
    }
}
