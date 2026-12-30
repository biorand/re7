using BioRand.RE7.Services;
using BioRand.RE7.Tests.TestInfrastructure;
using BioRand.RE7.Modifiers;
using IntelOrca.Biohazard.BioRand;
using IntelOrca.Biohazard.REE.Rsz;
using BioRand.RE7.Metadata;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public class EnemyCloneIsolationTests {
    [Fact]
    public void RandomizableTemplates_DoNotContainSwarmOrHiveSpawnInfos() {
        using var randomizer = TestGenerator.Create(new RandomizerInput {
            Seed = 42,
            Configuration = RandomizerTest.CreateFeatureTestConfiguration(),
        }, "");
        foreach (var enemy in EnemyDefinitions.Instance.Randomizable) {
            Assert.False(EnemySpawnInfoRules.IsSwarmOrHiveAlias(enemy.EnemyId.ToString()));
            randomizer.GetService<TemplateService>().GetEnemyTemplate(enemy.EnemyId.ToString()).VisitGameObjects(gameObject => {
                var spawnInfo = gameObject.FindComponent<app.EnemySpawnInfo>();
                if (spawnInfo?.Enabled == true)
                    Assert.False(EnemySpawnInfoRules.IsSwarmOrHiveAlias(spawnInfo.UnitAlias), enemy.Id);
            });
        }
    }

    [Theory]
    [InlineData("MiaChainsaw")]
    [InlineData("JackShears")]
    public void EnemyTemplates_CopiesHaveIndependentSaveAndFsmState(string enemyId) {
        using var randomizer = TestGenerator.Create(new RandomizerInput {
            Seed = 42,
            Configuration = RandomizerTest.CreateFeatureTestConfiguration(),
        }, "");
        var factory = new EnemyTemplateFactory(randomizer);
        var enemy = EnemyDefinitions.Instance.All.Single(enemy => enemy.Id == enemyId);
        var rng = new Rng(42);
        var copies = Enumerable.Range(0, 3).Select(_ => factory.GetOrCreateEnemyTemplate(
            enemy.EnemyId.ToString(), new GeneratedViaTransform(), false, false,
            new ScaleOptions(0, 1, 1), rng, enemy)).ToArray();

        var sceneFile = new ScnFile(FileVersions.SceneFileVersion,
            EmbeddedData.GetFile($"template.scn.{FileVersions.SceneFileVersion}"));
        var builder = sceneFile.ToBuilder(EmbeddedData.RszTypeRepository);
        builder.Scene = builder.Scene.WithChildren([.. copies]);
        var scene = builder.Build().ReadScene(EmbeddedData.RszTypeRepository);
        var reloadedCopies = copies.Select(copy => scene.FindGameObject(copy.Guid)!).ToArray();

        AssertIndependentState(reloadedCopies);
        var template = randomizer.GetService<TemplateService>().GetEnemyTemplate(enemy.EnemyId.ToString());
        Assert.DoesNotContain(template.FindComponent<app.EnemySave>()!.SaveGUID,
            reloadedCopies.Select(copy => copy.FindComponent<app.EnemySave>()!.SaveGUID));

        Assert.All(reloadedCopies, copy => Assert.Equal(GetActionUids(template), GetActionUids(copy)));
        var replayRng = new Rng(42);
        foreach (var copy in reloadedCopies) {
            var replay = factory.GetOrCreateEnemyTemplate(enemy.EnemyId.ToString(), new GeneratedViaTransform(),
                false, false, new ScaleOptions(0, 1, 1), replayRng, enemy);
            Assert.Equal(copy.Guid, replay.Guid);
            Assert.Equal(GetStateIds(copy), GetStateIds(replay));
        }
    }

    internal static void AssertIndependentState(IEnumerable<RszGameObject> copies) {
        var ids = copies.SelectMany(GetStateIds).ToArray();
        Assert.NotEmpty(ids);
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }

    internal static IReadOnlyList<Guid> GetStateIds(RszGameObject copy) {
        var ids = new List<Guid>();
        Assert.NotNull(copy.FindComponent<app.EnemySave>());
        copy.VisitComponents(component => {
            foreach (var field in new[] { "SaveGUID", "InstanceGuid" }) {
                if (component.Type.FindFieldIndex(field) >= 0) {
                    var guid = component.Get<Guid>(field);
                    if (guid != Guid.Empty) ids.Add(guid);
                }
            }
            return component;
        });
        return ids;
    }

    private static uint[] GetActionUids(RszGameObject root) {
        var result = new List<uint>();
        root.Visit(node => {
            if (node is RszObjectNode obj && obj.Type.FindFieldIndex("v2_UID") >= 0)
                result.Add(obj.Get<uint>("v2_UID"));
            return node;
        });
        return result.ToArray();
    }
}
