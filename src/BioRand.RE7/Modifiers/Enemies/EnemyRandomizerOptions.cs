using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Modifiers;

internal sealed record EnemyRandomizerOptions(
    int EnemyVariety,
    int MaxPackSize,
    bool DebugUniqueHp,
    bool IsBalanced,
    ScaleOptions ScaleOptions,
    double ForceTargetingProbability
);

internal sealed record ScaleOptions(
    double Probability,
    float Min,
    float Max
);

internal sealed class EnemyHealthResolver(IReeRandomizerContext context, EnemyRandomizerOptions options, Rng healthRng) {
    private readonly HashSet<float> _assignedHealthValues = [];

    public float GetHealth(IEnemyDefinition enemy) {
        var health = enemy.GetHealth(context, healthRng);
        if (!options.DebugUniqueHp) {
            return health;
        }

        while (!_assignedHealthValues.Add(health)) {
            health += 1f;
        }

        return health;
    }
}
