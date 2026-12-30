using BioRand.RE7.Metadata;
using BioRand.RE7.Models;
using IntelOrca.Biohazard.BioRand.REE;
using BioRand.RE7;

namespace BioRand.RE7.Modifiers;

[Order(ModifierOrders.EnemyDirective)]
internal class EnemyDirectiveModifier : Modifier {
    internal const string RandomEnemyDamageConfigKey = "random-enemy-damage";
    internal const string EnemyInstaDeathConfigKey = "enemy-insta-death";
    internal const string EnemyDamageMinConfigKey = "enemy-damage-min";
    internal const string EnemyDamageMaxConfigKey = "enemy-damage-max";

    private readonly IReeRandomizerContext _context;

    public EnemyDirectiveModifier(IReeRandomizerContext context) {
        _context = context;
    }

    private readonly List<IDirectiveModifier> _enemySpecificDirectiveModifiers =[
        new EvelineFinalBossDirectiveModifier(),
        new InsectsDirectiveModifier(),
        new JackShearsKneeDownDirectiveModifier(),
        new JackShearsDirectiveModifier(),
        new JackMutatedDirectiveModifier(),
        new JackStalkerDirectiveModifier(),
        new MargeMutatedDirectiveModifier(),
        new MargeStalkerDirectiveModifier(),
        new MiaDirectiveModifier(),
        new MoldedDirectiveModifier(),
        new MoldedFatDirectiveModifier(),
        new MoldedQuickDirectiveModifier(),
    ];

    private readonly List<IDirectiveModifier> _genericDirectiveModifiers =[
        new EnemyRankParamDirectiveModifier(),
    ];

    public override void Apply(RandomizerLogger logger) {
        var context = _context;
        foreach (var enemy in EnemyDefinitions.Instance.All.OrderBy(em => em.EnemyId)) {
            var matchingModifiers = _enemySpecificDirectiveModifiers
                .Where(modifier => modifier.Supports(enemy))
                .ToArray();

            if (matchingModifiers.Length == 0) {
                continue;
            }

            logger.Push($"{enemy.EnemyId} -- {enemy.Name}");
            if (matchingModifiers.Length == 1) {
                matchingModifiers[0].Apply(enemy, context, logger);
            } else {
                foreach (var enemySpecificModifier in matchingModifiers) {
                    logger.Push(enemySpecificModifier.GetLogLabel());
                    enemySpecificModifier.Apply(enemy, context, logger);
                    logger.Pop();
                }
            }

            logger.Pop();
        }

        foreach (var modifier in _genericDirectiveModifiers) {
            logger.Push($"Generic -- {modifier.GetLogLabel()}");
            modifier.Apply(null!, context, logger);
            logger.Pop();
        }
    }
}

internal sealed class EnemyRankParamDirectiveModifier : IDirectiveModifier {
    private const string EnemyRankParameterHolderPath =
        "prefab/character/misc/parameter/battle/enemyrankparameterholder.user";

    public bool Supports(IEnemyDefinition enemy) => true;

    public void Apply(IEnemyDefinition enemy, IReeRandomizerContext context, RandomizerLogger logger) {
        var applyDamage = context.GetConfigOption<bool>(EnemyDirectiveModifier.RandomEnemyDamageConfigKey);

        if (!applyDamage) {
            logger.LogSkip("Enemy damage randomization is disabled.");
            return;
        }

        var rng = context.GetRng("enemy/enemy-rank-params");
        var damageMultiplier = GetDamageMultiplier(context, rng);
        logger.LogMultiplier("Damage multiplier", damageMultiplier);

        var holderPath = EnemyRankParameterHolderPath.UserFile();
        var holder = context.DeserializeUserFile<app.EnemyRankParameterHolder>(holderPath);

        foreach (var unit in holder.Units) {
            var rank = unit.Rank;
            var userFilePath = unit.RankParameter.Path.UserFile();

            logger.LogDirectiveFile(rank, userFilePath, () =>
                context.ModifyUserFile<app.EnemyRankParameter>(userFilePath, param => {
                    var oldRate = param.DamageRate;
                    param.DamageRate *= damageMultiplier;
                    logger.LogChange("Damage rate", oldRate, param.DamageRate);

                    return param;
                }));
        }
    }

    private static float GetDamageMultiplier(IReeRandomizerContext context, Rng rng) {
        if (context.GetConfigOption<bool>(EnemyDirectiveModifier.EnemyInstaDeathConfigKey)) {
            return 9999f;
        }

        return (float)rng.NextDouble(
            context.GetConfigOption<double>(EnemyDirectiveModifier.EnemyDamageMinConfigKey),
            context.GetConfigOption<double>(EnemyDirectiveModifier.EnemyDamageMaxConfigKey));
    }
}
