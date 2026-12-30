using IntelOrca.Biohazard.REE.Rsz;
using System.ComponentModel.DataAnnotations;
using BioRand.RE7.Models;

namespace BioRand.RE7.Metadata;

public interface IEnemyDefinition {
    internal const string EnemyRandomHealthConfigKey = "enemy-random-health";
    internal const string BossRandomHealthConfigKey = "boss-random-health";
    internal const string RandomEnemySpeedConfigKey = "random-enemy-speed";
    internal const string EnemySpeedProbabilityConfigKey = "enemy-speed-probability";

    [Key] public string Id { get; }

    public EnemyID EnemyId { get; }

    public EnemyCategory Category { get; }

    public string Name { get; }

    public bool IsBoss { get; }

    public int BaseHealth { get; }

    public string HealthConfigId => Id;
    public IReadOnlyList<EnemyHealthPart> HealthParts => [new(HealthConfigId, Name, BaseHealth)];
    public string SpeedConfigId => Id;
    public bool SupportsSpeedRandomization => false;
    public bool SupportsRandomEnemyPlacement => true;
    public string PlacementId => Id;
    public DlcType? Dlc => null;

    internal bool IsAllowed(IReeRandomizerContext context)
        => (Dlc == null || DlcContent.IsAllowed(context))
           && DlcContent.IsRegistryEntrySelectable(context, Id)
           && DlcContent.IsRegistryEntrySelectable(context, EnemyId.ToString());

    public string DirectivesHolderPath { get; }
    public string ResistParamsHolderPath { get; }

    public string OriginalPrefabPath { get; }

    public bool UsesEnemyGenerator { get; }

    public bool IsMolded => Category == EnemyCategory.Molded;
    public bool IsInsect => Category == EnemyCategory.Insect;

    public string? SpawnOptionType => UsesEnemyGenerator ? $"app.EnemySpawnInfoOption{EnemyId}" : null;

    public RszGameObject IndividualizeTemplate(Rng rng, RszGameObject template) => template;

    internal bool ShouldRandomizeHealth(IReeRandomizerContext context) {
        var randomEnemyHealth = context.GetConfigOption<bool>(EnemyRandomHealthConfigKey);
        var randomBossHealth = context.GetConfigOption<bool>(BossRandomHealthConfigKey);
        return (randomEnemyHealth && !IsBoss) || (randomBossHealth && IsBoss);
    }

    internal float GetHealth(IReeRandomizerContext context, Rng rng, EnemyHealthPart healthPart) {
        if (!ShouldRandomizeHealth(context)) {
            return healthPart.BaseHealth;
        }

        var healthPrefix = IsBoss ? "boss" : "enemy";
        var healthConfigId = healthPart.ConfigId.ToLowerInvariant();
        var min = context.GetConfigOption($"{healthPrefix}-health-min-{healthConfigId}", healthPart.BaseHealth);
        var max = context.GetConfigOption($"{healthPrefix}-health-max-{healthConfigId}", healthPart.BaseHealth);
        if (max < min) {
            (min, max) = (max, min);
        }

        return (float)rng.NextDouble(min, max);
    }

    internal float GetHealth(IReeRandomizerContext context, Rng rng) {
        return GetHealth(context, rng, HealthParts[0]);
    }

    internal bool ShouldRandomizeSpeed(IReeRandomizerContext context) {
        if (!SupportsSpeedRandomization || !context.GetConfigOption<bool>(RandomEnemySpeedConfigKey))
            return false;

        var speedConfigId = SpeedConfigId.ToLowerInvariant();
        var probability = Math.Clamp(context.GetConfigOption(EnemySpeedProbabilityConfigKey, 1.0), 0.0, 1.0);
        return context.GetRng("enemy/speed/probability", speedConfigId).NextProbability(probability);
    }

    internal float GetSpeedMultiplier(IReeRandomizerContext context) {
        if (!ShouldRandomizeSpeed(context))
            return 1f;

        var speedConfigId = SpeedConfigId.ToLowerInvariant();
        var legacyGlobalMinConfigId = "enemy-speed-min";
        var legacyGlobalMaxConfigId = "enemy-speed-max";
        var globalMin = context.GetConfigOption(legacyGlobalMinConfigId, 0.5);
        var globalMax = context.GetConfigOption(legacyGlobalMaxConfigId, 2.0);
        var min = context.GetConfigOption($"enemy-speed-min-{speedConfigId}", globalMin);
        var max = context.GetConfigOption($"enemy-speed-max-{speedConfigId}", globalMax);
        return (float)context.GetRng("enemy/speed", speedConfigId).NextDouble(min, max);
    }
}
