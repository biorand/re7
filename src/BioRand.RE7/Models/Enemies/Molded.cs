using BioRand.RE7.Metadata;
using BioRand.RE7;

namespace BioRand.RE7.Models;

internal class Molded : IEnemyDefinition {
    public string Id => "Molded";

    public EnemyID EnemyId => EnemyID.Em4000;

    public EnemyCategory Category => EnemyCategory.Molded;

    public string Name => "Molded (Normal)";

    public bool IsBoss => false;

    public int BaseHealth => 3000;

    public List<string> RcolPaths => ["collision/collider/enemy/em4000/em4000.rcol".RcolFile()];

    public string DirectivesHolderPath
        => "prefab/character/em4000/parameter/directive/em4000directivesholder.user".UserFile();

    public string ResistParamsHolderPath
        => "prefab/character/em4000/parameter/resist/em4000resistparameterholder.user".UserFile();

    public string OriginalPrefabPath
        => $"scenes/enemy/em4000.scn".SceneFile();

    public bool UsesEnemyGenerator => true;

    public bool SupportsSpeedRandomization => true;
}

internal class MoldedBlade : IEnemyDefinition {
    public string Id => "MoldedBlade";

    public EnemyID EnemyId => EnemyID.Em4000;

    public EnemyCategory Category => EnemyCategory.Molded;

    public string Name => "Molded (Blade)";

    public bool IsBoss => false;

    public int BaseHealth => 3000;

    public string HealthConfigId => "Molded";

    public List<string> RcolPaths => ["collision/collider/enemy/em4000/em4000.rcol".RcolFile()];

    public string DirectivesHolderPath
        => "prefab/character/em4000/parameter/directive/em4000bladebattledirectivesholder.user".UserFile();

    public string ResistParamsHolderPath
        => "prefab/character/em4000/parameter/resist/em4000bladeresistparameterholder.user".UserFile();

    public string OriginalPrefabPath
        => $"scenes/enemy/em4000.scn".SceneFile();

    public bool UsesEnemyGenerator => true;

    public bool SupportsSpeedRandomization => true;
}

internal class MoldedDirectiveModifier : IDirectiveModifier {
    public bool Supports(IEnemyDefinition enemy)
        => enemy.EnemyId == EnemyID.Em4000;

    public void Apply(IEnemyDefinition enemy, IReeRandomizerContext context, RandomizerLogger logger) {
        var applySpeed = enemy.ShouldRandomizeSpeed(context);

        var newSpeed = enemy.GetSpeedMultiplier(context);
        if (applySpeed) {
            logger.LogMultiplier("Animation speed multiplier", newSpeed);
        } else {
            logger.LogLine("Animation speed multiplier: 1x (enemy speed randomization disabled)");
        }

        var holder =
            context.DeserializeUserFile<app.Em4000DirectivesHolder>(enemy.DirectivesHolderPath);
        foreach (var directive in holder.holder.Units) {
            var rank = directive.Rank;
            var userFilePath = directive.Directive.Path.UserFile();

            logger.LogDirectiveFile(rank, userFilePath, () =>
                context.ModifyUserFile<app.Em4000BattleDirective>(
                    userFilePath,
                    d => ModifyDirective(d, logger, newSpeed)));
        }
    }

    private app.Em4000BattleDirective ModifyDirective(
        app.Em4000BattleDirective directive,
        RandomizerLogger logger,
        float speed) {
        if (speed == 1f) {
            logger.LogLine("No speed changes.");
            return directive;
        }

        var oldIdleInterval = directive.movement.idleIntervalTime;
        directive.movement.idleIntervalTime /= speed;
        logger.LogChange("Idle interval", oldIdleInterval, directive.movement.idleIntervalTime);

        var oldAnimationSpeed = directive.movement.animationSpeedRate;
        directive.movement.animationSpeedRate *= speed;
        logger.LogChange("Animation speed", oldAnimationSpeed, directive.movement.animationSpeedRate);

        return directive;
    }
}