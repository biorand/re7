using BioRand.RE7.Metadata;
using BioRand.RE7;

namespace BioRand.RE7.Models;

internal class MargeStalker : IEnemyDefinition {
    public string Id => "MargeStalker";

    public EnemyID EnemyId => EnemyID.Em3100;

    public EnemyCategory Category => EnemyCategory.Marguerite;

    public string Name => "Marguerite Baker (Stalker)";

    public bool IsBoss => false;

    public int BaseHealth => int.MaxValue;

    public List<string> RcolPaths =>
        ["collision/collider/enemy/em3100/em3100.rcol".RcolFile()];

    public string DirectivesHolderPath
        => "prefab/character/em3100/em3100directivesholder.user".UserFile();

    public string ResistParamsHolderPath
        => "prefab/character/em3100/em3100resistparameterholder.user".UserFile();

    public string OriginalPrefabPath
        => $"scenes/enemy/em3100.scn".SceneFile();

    public bool UsesEnemyGenerator => false;

    public bool SupportsSpeedRandomization => true;
}

internal class MargeStalkerDirectiveModifier : IDirectiveModifier {
    public bool Supports(IEnemyDefinition enemy)
        => enemy.EnemyId == EnemyID.Em3100;

    public void Apply(IEnemyDefinition enemy, IReeRandomizerContext context, RandomizerLogger logger) {
        if (!enemy.ShouldRandomizeSpeed(context)) {
            logger.LogSkip("Enemy speed randomization is disabled.");
            return;
        }

        var newSpeed = enemy.GetSpeedMultiplier(context);
        logger.LogMultiplier("Speed multiplier", newSpeed);

        var holder =
            context.DeserializeUserFile<app.Em3100DirectivesHolder>(enemy.DirectivesHolderPath);
        foreach (var directive in holder.holder.Units) {
            var rank = directive.Rank;
            var userFilePath = directive.Directive.Path.UserFile();

            logger.LogDirectiveFile(rank, userFilePath, () =>
                context.ModifyUserFile<app.Em3100Directive>(
                    userFilePath,
                    d => ModifyDirective(d, logger, newSpeed)
                ));
        }
    }

    private app.Em3100Directive ModifyDirective(
        app.Em3100Directive directive,
        RandomizerLogger logger,
        float speed) {
        var oldWalkSpeed = directive.FretWalkSpeed;
        directive.FretWalkSpeed *= speed;
        logger.LogChange("Walk speed", oldWalkSpeed, directive.FretWalkSpeed);

        var oldAttackInterval = directive.bugHoleParam.AttackIntervalSec;
        directive.bugHoleParam.AttackIntervalSec /= speed;
        logger.LogChange("Attack interval", oldAttackInterval, directive.bugHoleParam.AttackIntervalSec);

        var oldBugSpawnInterval = directive.bugHoleParam.Em5400SpawnInterval;
        directive.bugHoleParam.Em5400SpawnInterval /= speed;
        logger.LogChange("Bug spawn interval", oldBugSpawnInterval, directive.bugHoleParam.Em5400SpawnInterval);

        return directive;
    }
}