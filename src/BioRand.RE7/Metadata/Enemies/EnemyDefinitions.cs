using BioRand.RE7.Models;

namespace BioRand.RE7.Metadata;

public sealed class EnemyDefinitions {
    private static readonly Lazy<EnemyDefinitions> _instance = new(Create, isThreadSafe: true);

    public List<IEnemyDefinition> All { get; private set; } = [];
    public List<IEnemyDefinition> Bosses { get; private set; } = [];
    public List<IEnemyDefinition> NonBosses { get; private set; } = [];
    public List<IEnemyDefinition> Randomizable { get; private set; } = [];

    public static EnemyDefinitions Instance => _instance.Value;

    private static EnemyDefinitions Create() {
        var instance = new EnemyDefinitions();
        instance.Initialize();
        return instance;
    }

    private void Initialize() {
        All =[
            new EvelineGrandmother(),
            new FlyingBug(),
            new InsectHive(),
            new InsectSwarm(),
            new JackShears(),
            new JackMutated(),
            new JackStalker(),
            new MargeMutated(),
            new MiaChainsaw(),
            new Molded(),
            new MoldedBlade(),
            new MoldedQuick(),
            new MoldedFat(),
        ];
        Bosses = All.Where(em => em.IsBoss).ToList();
        NonBosses = All.Where(em => !em.IsBoss).ToList();
        Randomizable = All.Where(em => em.SupportsRandomEnemyPlacement).ToList();
    }

    public IEnemyDefinition? FromId(EnemyID id)
        => All.Concat(DlcEnemies.All).FirstOrDefault(em => em.EnemyId == id);

    public IEnemyDefinition? FromId(string id)
        => All.Concat(DlcEnemies.All).FirstOrDefault(
            em => em.EnemyId.ToString().Equals(id, StringComparison.InvariantCultureIgnoreCase));
}