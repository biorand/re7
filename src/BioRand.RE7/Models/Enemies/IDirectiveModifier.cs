using BioRand.RE7.Metadata;

namespace BioRand.RE7.Models;

internal interface IDirectiveModifier {
    bool Supports(IEnemyDefinition enemy);
    void Apply(IEnemyDefinition enemy, IReeRandomizerContext context, RandomizerLogger logger);
}