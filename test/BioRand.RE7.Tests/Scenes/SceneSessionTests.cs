using BioRand.RE7.Scenes;
using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.REE.Rsz;

namespace BioRand.RE7.Tests.Scenes;

public class SceneSessionTests {
    private const string ScenePath = "natives/stm/environment/scene/chapter1/test.scn.20";

    [Fact]
    public void ReadThenCommit_DoesNotWrite() {
        var env = new InMemorySceneEnvironment();
        env.AddScene(ScenePath, SceneWith(NewObject()));

        using var scenes = new SceneScope(env);
        scenes.Read(ScenePath).Commit();

        Assert.Single(env.SceneLoads);
        Assert.Empty(env.Writes);
    }

    [Fact]
    public void OpenUneditedScene_ThenCommit_DoesNotWrite() {
        var env = new InMemorySceneEnvironment();
        env.AddScene(ScenePath, SceneWith(NewObject()));

        using var scenes = new SceneScope(env);
        scenes.Open(ScenePath).Commit();

        Assert.Single(env.SceneLoads);
        Assert.Empty(env.Writes);
    }

    [Fact]
    public void OpenAbsentScene_EditThenCommit_WritesOneParseableScene() {
        var env = new InMemorySceneEnvironment();
        var guid = Guid.NewGuid();
        var gameObject = CreateGameObject(guid, "Added");

        using var scenes = new SceneScope(env);
        var session = scenes.Open(ScenePath);
        session.Edit(scene => scene.Add(CreateFolder("AddedFolder").Add(gameObject)));
        session.Commit();

        Assert.Empty(env.SceneLoads);
        var write = Assert.Single(env.Writes);
        Assert.Equal(ScenePath, write.Path);

        var parsed = new ScnFile(FileVersions.SceneFileVersion, write.Data);
        Assert.Equal(FileVersions.SceneFileVersion, parsed.Version);
        Assert.Contains(guid, Guids(parsed.ReadScene(EmbeddedData.RszTypeRepository)));
    }

    [Fact]
    public void OpenSamePathMultipleTimes_DecodesOnceAndWritesOnce() {
        var env = new InMemorySceneEnvironment();
        var firstGuid = Guid.NewGuid();
        var secondGuid = Guid.NewGuid();
        env.AddScene(ScenePath, SceneWith(NewObject()));

        using var scenes = new SceneScope(env);
        var first = scenes.Open(ScenePath);
        var second = scenes.Open(ScenePath);
        Assert.Same(first, second);

        first.Add(CreateGameObject(firstGuid, "First"));
        second.Edit(scene => scene.Add(CreateFolder("SecondFolder").Add(CreateGameObject(secondGuid, "Second"))));

        scenes.CommitAll();

        Assert.Single(env.SceneLoads);
        var write = Assert.Single(env.Writes);
        Assert.Equal(ScenePath, write.Path);

        var committedGuids = Guids(new ScnFile(FileVersions.SceneFileVersion, write.Data)
            .ReadScene(EmbeddedData.RszTypeRepository));
        Assert.Contains(firstGuid, committedGuids);
        Assert.Contains(secondGuid, committedGuids);
    }

    [Fact]
    public void ReadThenOpenSamePath_ThrowsInStrictScope() {
        var env = new InMemorySceneEnvironment();
        env.AddScene(ScenePath, SceneWith(NewObject()));

        using var scenes = new SceneScope(env);
        scenes.Read(ScenePath);

        Assert.Throws<InvalidOperationException>(() => scenes.Open(ScenePath));
    }

    [Fact]
    public void ReadThenOpenSamePath_UpgradesWithoutRedecodingWhenAllowed() {
        var env = new InMemorySceneEnvironment();
        var addedGuid = Guid.NewGuid();
        env.AddScene(ScenePath, SceneWith(NewObject()));

        using var scenes = new SceneScope(env, allowModeUpgrade: true);
        var read = scenes.Read(ScenePath);
        var writable = scenes.Open(ScenePath);

        Assert.Same(read, writable);
        Assert.Single(env.SceneLoads);

        writable.Add(CreateGameObject(addedGuid, "AddedAfterUpgrade"));
        scenes.CommitAll();

        Assert.Single(env.SceneLoads);
        var write = Assert.Single(env.Writes);
        Assert.Contains(addedGuid, Guids(new ScnFile(FileVersions.SceneFileVersion, write.Data)
            .ReadScene(EmbeddedData.RszTypeRepository)));
    }

    [Fact]
    public void EditOnReadSession_Throws() {
        var env = new InMemorySceneEnvironment();
        env.AddScene(ScenePath, SceneWith(NewObject()));

        using var scenes = new SceneScope(env);
        var session = scenes.Read(ScenePath);

        Assert.Throws<InvalidOperationException>(
            () => session.Edit(scene => scene.Add(NewObject())));
        Assert.Empty(env.Writes);
    }

    [Fact]
    public void EditWithDuplicateGuid_Throws() {
        var env = new InMemorySceneEnvironment();
        var gameObject = NewObject();

        using var scenes = new SceneScope(env);
        var session = scenes.Open(ScenePath);

        Assert.Throws<InvalidOperationException>(
            () => session.Edit(scene => scene.Add(gameObject).Add(gameObject)));
        Assert.Empty(env.Writes);
    }

    [Fact]
    public void NoOpEdit_DoesNotWrite() {
        var env = new InMemorySceneEnvironment();
        env.AddScene(ScenePath, SceneWith(NewObject()));

        using var scenes = new SceneScope(env);
        var session = scenes.Open(ScenePath);
        session.Edit(scene => scene);

        session.Commit();
        Assert.Empty(env.Writes);
    }

    [Fact]
    public void EditScene_CommitsOnce() {
        var env = new InMemorySceneEnvironment();
        env.AddScene(ScenePath, SceneWith(NewObject()));
        var guid = Guid.NewGuid();

        using var scenes = new SceneScope(env);
        scenes.EditScene(ScenePath, session => session.Edit(scene => scene.Add(
            CreateFolder("AddedFolder").Add(CreateGameObject(guid, "Added")))));

        var write = Assert.Single(env.Writes);
        Assert.Equal(ScenePath, write.Path);
        Assert.Contains(guid, Guids(new ScnFile(FileVersions.SceneFileVersion, write.Data)
            .ReadScene(EmbeddedData.RszTypeRepository)));
    }

    [Fact]
    public void EditAfterCommit_CommitsAgain() {
        var env = new InMemorySceneEnvironment();
        env.AddScene(ScenePath, SceneWith(NewObject()));
        var guid = Guid.NewGuid();

        using var scenes = new SceneScope(env);
        var session = scenes.Open(ScenePath);
        session.Commit();
        Assert.Empty(env.Writes);

        session.Edit(scene => scene.Add(CreateFolder("AddedFolder").Add(CreateGameObject(guid, "Added"))));
        Assert.True(session.IsDirty);
        session.Commit();
        Assert.False(session.IsDirty);

        var write = Assert.Single(env.Writes);
        Assert.Equal(ScenePath, write.Path);
        Assert.Contains(guid, Guids(new ScnFile(FileVersions.SceneFileVersion, write.Data)
            .ReadScene(EmbeddedData.RszTypeRepository)));
    }

    [Fact]
    public void DiscardedSession_RollsBackAndCannotBeCommittedOrReopened() {
        var env = new InMemorySceneEnvironment();
        env.AddScene(ScenePath, SceneWith(NewObject()));

        using var scenes = new SceneScope(env);
        var session = scenes.Open(ScenePath);
        session.Edit(scene => scene.Add(NewObject()));
        session.Dispose();
        session.Commit();

        Assert.Empty(env.Writes);
        Assert.Throws<InvalidOperationException>(() => scenes.Open(ScenePath));
    }

    [Fact]
    public void DisposeScopeWithoutCommit_RollsBackUncommittedEdits() {
        var env = new InMemorySceneEnvironment();
        env.AddScene(ScenePath, SceneWith(NewObject()));

        using (var scenes = new SceneScope(env)) {
            var session = scenes.Open(ScenePath);
            session.Add(NewObject());
        }

        Assert.Empty(env.Writes);
    }

    [Fact]
    public void RemoveNestedObject_DeletesItFromCommittedScene() {
        var env = new InMemorySceneEnvironment();
        var parentGuid = Guid.NewGuid();
        var childGuid = Guid.NewGuid();
        var parent = CreateGameObject(parentGuid, "Parent")
            .WithChildren([CreateGameObject(childGuid, "Child")]);
        env.AddScene(ScenePath, SceneWith(parent));

        using var scenes = new SceneScope(env);
        var session = scenes.Open(ScenePath);
        session.Remove(childGuid);
        session.Commit();

        var write = Assert.Single(env.Writes);
        var committed = new ScnFile(FileVersions.SceneFileVersion, write.Data)
            .ReadScene(EmbeddedData.RszTypeRepository);
        Assert.NotNull(committed.FindGameObject(parentGuid));
        Assert.Null(committed.FindGameObject(childGuid));
    }

    [Fact]
    public void GetTemplate_CachesSceneLookup() {
        var templatePath = "natives/stm/environment/scene/chapter1/template.scn.20";
        var env = new InMemorySceneEnvironment();
        env.AddScene(templatePath, SceneWith(CreateGameObject(Guid.NewGuid(), "TemplateObj")));

        using var scenes = new SceneScope(env);
        var first = scenes.GetTemplate(templatePath, "TemplateObj");
        var second = scenes.GetTemplate(templatePath, "TemplateObj");

        Assert.Same(first, second);
        Assert.Single(env.SceneLoads);
    }

    [Fact]
    public void CommitAll_WritesOnlyWritableSessionsInOpenOrder() {
        var firstPath = "natives/stm/environment/scene/chapter2/first.scn.20";
        var secondPath = "natives/stm/environment/scene/chapter2/second.scn.20";

        var env = new InMemorySceneEnvironment();
        env.AddScene(ScenePath, SceneWith(NewObject()));

        using var scenes = new SceneScope(env);
        scenes.Read(ScenePath);
        var first = scenes.Open(firstPath);
        first.Edit(scene => scene.Add(CreateFolder("First").Add(NewObject())));
        var second = scenes.Open(secondPath);
        second.Edit(scene => scene.Add(CreateFolder("Second").Add(NewObject())));

        scenes.CommitAll();

        Assert.Equal([firstPath, secondPath], env.Writes.Select(x => x.Path).ToArray());
    }

    [Fact]
    public void CommitAll_LeavesReadSessionsUnwritten() {
        var readPath = "natives/stm/environment/scene/chapter1/read.scn.20";
        var writePath = "natives/stm/environment/scene/chapter1/write.scn.20";
        var env = new InMemorySceneEnvironment();
        var guid = Guid.NewGuid();

        using var scenes = new SceneScope(env);
        Assert.False(env.Exists(readPath));
        scenes.Read(readPath);
        scenes.Open(writePath).Edit(scene => scene.Add(
            CreateFolder("Written").Add(CreateGameObject(guid, "Written"))));

        scenes.CommitAll();

        var write = Assert.Single(env.Writes);
        Assert.Equal(writePath, write.Path);
        Assert.Contains(guid, Guids(new ScnFile(FileVersions.SceneFileVersion, write.Data)
            .ReadScene(EmbeddedData.RszTypeRepository)));
        Assert.False(env.Exists(readPath));
    }

    [Fact]
    public void CommitWithIdenticalBytes_DoesNotWriteAndIsIdempotent() {
        var env = new InMemorySceneEnvironment();
        env.AddScene(ScenePath, SceneWith(NewObject()));

        using var scenes = new SceneScope(env);
        var session = scenes.Open(ScenePath);

        session.Commit();
        Assert.Empty(env.Writes);

        session.Commit();
        Assert.Empty(env.Writes);
    }

#if DEBUG
    [Fact]
    public void VerifyAllCommitted_ThrowsAfterUncommittedOpen() {
        var env = new InMemorySceneEnvironment();
        env.AddScene(ScenePath, SceneWith(NewObject()));

        using var scenes = new SceneScope(env);
        scenes.Open(ScenePath);

        Assert.Throws<InvalidOperationException>(() => scenes.VerifyAllCommitted());
    }
#endif

    private static RszGameObject NewObject() => CreateGameObject(Guid.NewGuid(), "Thing");

    private static RszGameObject CreateGameObject(Guid guid, string name) {
        var settings = EmbeddedData.RszTypeRepository.Create("via.GameObject")
            .Set("Name", name)
            .Set("Update", true)
            .Set("Draw", true);
        return new RszGameObject(guid, "", settings, [], []);
    }

    private static RszFolder CreateFolder(string name) {
        var settings = EmbeddedData.RszTypeRepository.Create("via.Folder")
            .Set("Name", name)
            .Set("Update", true)
            .Set("Draw", true)
            .Set("Standby", true);
        return new RszFolder(settings, []);
    }

    private static RszScene SceneWith(params RszGameObject[] gameObjects) {
        var folder = CreateFolder("TestRoot");
        foreach (var gameObject in gameObjects)
            folder = folder.Add(gameObject);
        return new RszScene([folder]);
    }

    private static HashSet<Guid> Guids(RszScene scene) {
        var guids = new HashSet<Guid>();
        scene.VisitGameObjects(x => guids.Add(x.Guid));
        return guids;
    }
}
