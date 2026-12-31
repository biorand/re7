using BioRand.RE7.Scenes;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.BioRand.REE;
using IntelOrca.Biohazard.REE.Rsz;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.BasementChainsaw)]
internal class BasementChainsawModifier(IReeRandomizerContext context) : Modifier {
    internal const string ConfigKey = "keep-basement-chainsaw";

    private const string ChainSawItemId = "ChainSaw";

    private readonly string _chainSawDoorScenePath =
        "environment/scene/chapter3/c03_rightareab1ffreezer.scn".SceneFile();

    private bool Enabled => context.GetConfigOption(ConfigKey, true);

    public override void LogState(RandomizerLogger logger)
        => logger.LogLine($"Keep basement chainsaw: {Enabled}");

    public override void Apply(RandomizerLogger logger) {
        if (Enabled) {
            KeepBasementChainsawAfterDoorCut();
        }
    }

    private void KeepBasementChainsawAfterDoorCut() {
        var patchedReductions = 0;
        context.EditScene(_chainSawDoorScenePath, scene => {
            return scene.Visit(node => {
                if (node is not RszObjectNode objectNode ||
                    objectNode.Type.Name != "app.fsm.ItemReduce" ||
                    !string.Equals(objectNode.Get<string>("ItemID"), ChainSawItemId, StringComparison.Ordinal) ||
                    objectNode.Get<int>("Num") <= 0) {
                    return node;
                }

                patchedReductions++;
                return objectNode.SetField("Num", 0);
            });
        });

        if (patchedReductions != 3) {
            throw new RandomizerUserException(
                $"Expected to patch three basement chainsaw reductions, patched {patchedReductions}.");
        }
    }
}
