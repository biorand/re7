using BioRand.RE7.Metadata;
using BioRand.RE7;

namespace BioRand.RE7.Models;

internal class MoldedQuick : IEnemyDefinition {
    public string Id => "MoldedQuick";

    public EnemyID EnemyId => EnemyID.Em4100;

    public EnemyCategory Category => EnemyCategory.Molded;

    public string Name => "Molded (4-Legged)";

    public bool IsBoss => false;

    public int BaseHealth => 900;

    public List<string> RcolPaths => ["collision/collider/enemy/em4100/em4100.rcol".RcolFile()];

    public string DirectivesHolderPath
        => "prefab/character/em4100/parameter/directive/em4100directivesholder.user".UserFile();

    public string ResistParamsHolderPath
        => "prefab/character/em4100/parameter/resist/em4100resistparameterholder.user".UserFile();

    public string OriginalPrefabPath
        => $"scenes/enemy/em4100.scn".SceneFile();

    public bool UsesEnemyGenerator => true;

    public bool SupportsSpeedRandomization => true;
}

internal class MoldedQuickDirectiveModifier : IDirectiveModifier {
    public bool Supports(IEnemyDefinition enemy)
        => enemy.EnemyId == EnemyID.Em4100;

    public void Apply(IEnemyDefinition enemy, IReeRandomizerContext context, RandomizerLogger logger) {
        var applySpeed = enemy.ShouldRandomizeSpeed(context);

        var newSpeed = enemy.GetSpeedMultiplier(context);
        if (applySpeed) {
            logger.LogMultiplier("Animation speed multiplier", newSpeed);
        } else {
            logger.LogLine("Animation speed multiplier: 1x (enemy speed randomization disabled)");
        }

        var holder =
            context.DeserializeUserFile<app.Em4100DirectivesHolder>(enemy.DirectivesHolderPath);
        foreach (var directive in holder.holder.Units) {
            var rank = directive.Rank;
            var userFilePath = directive.Directive.Path.UserFile();

            logger.LogDirectiveFile(rank, userFilePath, () =>
                context.ModifyUserFile<app.Em4100BattleDirective>(
                    userFilePath,
                    d => ModifyDirective(d, logger, newSpeed)));
        }
    }

    private app.Em4100BattleDirective ModifyDirective(
        app.Em4100BattleDirective directive,
        RandomizerLogger logger,
        float speed) {
        if (speed == 1f) {
            logger.LogLine("No speed changes.");
            return directive;
        }

        var oldAnimationSpeed = directive.movement.animationSpeedRate;
        directive.movement.animationSpeedRate *= speed;
        logger.LogChange("Animation speed", oldAnimationSpeed, directive.movement.animationSpeedRate);
        return directive;
    }
}