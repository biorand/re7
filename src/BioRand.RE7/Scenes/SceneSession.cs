using System.Collections.Immutable;
using IntelOrca.Biohazard.REE.Rsz;

namespace BioRand.RE7.Scenes;

internal sealed class SceneSession : IDisposable {
    private readonly ScnFile.Builder _file;
    private readonly Dictionary<Guid, RszGameObject> _index = [];
    private readonly Dictionary<Guid, RszGameObject> _staged = [];
    private readonly List<Guid> _pending = [];
    private readonly HashSet<Guid> _removed = [];
    private ReadOnlyMemory<byte>? _originalBytes;
    private readonly SharedVanillaFiles.SharedScene? _sharedScene;
    private readonly RszScene? _sceneAsRead;
    private bool _dirty;
    private bool _committed;
    private bool _discarded;

    public string Path { get; }
    public RszScene Scene => BuildVisibleScene();

    internal ISceneEnvironment Environment { get; }
    internal bool IsWritable { get; private set; }
    internal bool IsDirty => _dirty;
    internal bool IsCommitted => _committed;
    internal bool IsDiscarded => _discarded;

    internal SceneSession(ISceneEnvironment environment, string path, bool writable) {
        Environment = environment;
        Path = path;
        IsWritable = writable;

        if (environment.Exists(path)) {
            var file = environment.GetScene(path);
            _originalBytes = file.Data;
            _file = SharedVanillaFiles.ToBuilder(file, environment.TypeRepository, out _sharedScene);
            _sceneAsRead = _file.Scene;
        } else {
            _file = new ScnFile.Builder(environment.TypeRepository, FileVersions.SceneFileVersion, 16) {
                Scene = new RszScene(ImmutableArray<IRszSceneNode>.Empty)
            };
        }

        Reindex();
    }

    internal void PromoteToWritable() {
        if (_discarded)
            throw new InvalidOperationException($"Scene '{Path}' was discarded");
        IsWritable = true;
    }

    internal RszGameObject Node(Guid guid) {
        if (_removed.Contains(guid))
            throw new InvalidOperationException($"Game object {guid} was removed from '{Path}'");
        if (_staged.TryGetValue(guid, out var staged))
            return staged;
        if (_index.TryGetValue(guid, out var current))
            return current;

        throw new InvalidOperationException($"Game object {guid} not found in '{Path}'");
    }

    internal void Stage(RszGameObject gameObject) {
        EnsureWritable();
        _staged[gameObject.Guid] = gameObject;
        Index(gameObject);
        _dirty = true;
        _committed = false;
    }

    public SceneSession Add(RszGameObject gameObject) {
        EnsureWritable();
        if (_index.ContainsKey(gameObject.Guid) || _staged.ContainsKey(gameObject.Guid))
            throw new InvalidOperationException($"Duplicate game object GUID {gameObject.Guid} in '{Path}'");

        _pending.Add(gameObject.Guid);
        Stage(gameObject);
        return this;
    }

    public SceneSession Remove(Guid guid) {
        EnsureWritable();
        var node = Node(guid);
        RemoveSubtree(node);
        _dirty = true;
        _committed = false;
        return this;
    }

    public SceneSession Edit(Func<RszScene, RszScene> edit) {
        EnsureWritable();

        var current = Merge();
        var updated = edit(current);
        ValidateUniqueGuids(updated);
        _file.Scene = updated;
        _file.AddMissingResources();
        AddMissingPrefabs(updated);
        _dirty = true;
        _committed = false;
        Reindex();
        return this;
    }

    public void Commit() {
        if (!IsWritable || _committed || _discarded)
            return;

        if (!_dirty && _originalBytes != null) {
            _committed = true;
            return;
        }

        var scene = Merge();
        var data = _sharedScene != null && HasSameNodes(scene, _sceneAsRead!)
            ? _sharedScene.Rebuilt(Build)
            : Build();
        if (_originalBytes != null && data.Span.SequenceEqual(_originalBytes.Value.Span)) {
            _dirty = false;
            _committed = true;
            return;
        }

        Environment.SetFile(Path, data);
        _originalBytes = data;
        _dirty = false;
        _committed = true;
    }

    public void Dispose() => _discarded = true;

    private ReadOnlyMemory<byte> Build() => _file.AddMissingResources().Build().Data;

    private static bool HasSameNodes(RszScene scene, RszScene other) {
        if (scene.Children.Length != other.Children.Length)
            return false;

        for (var i = 0; i < scene.Children.Length; i++) {
            if (!ReferenceEquals(scene.Children[i], other.Children[i]))
                return false;
        }
        return true;
    }

    private void EnsureWritable() {
        if (!IsWritable)
            throw new InvalidOperationException($"Scene '{Path}' was opened read-only");
        if (_discarded)
            throw new InvalidOperationException($"Scene '{Path}' was discarded");
    }

    private void RemoveSubtree(RszGameObject gameObject) {
        _removed.Add(gameObject.Guid);
        _staged.Remove(gameObject.Guid);
        _pending.Remove(gameObject.Guid);
        _index.Remove(gameObject.Guid);

        foreach (var child in gameObject.Children) {
            RemoveSubtree(child);
        }
    }

    private RszScene Merge() {
        if (_staged.Count == 0 && _pending.Count == 0 && _removed.Count == 0)
            return _file.Scene;

        var scene = BuildVisibleScene();
        _staged.Clear();
        _pending.Clear();
        _removed.Clear();
        _file.Scene = scene;
        Reindex();
        return scene;
    }

    private RszScene BuildVisibleScene() {
        if (_staged.Count == 0 && _pending.Count == 0 && _removed.Count == 0)
            return _file.Scene;

        var children = ImmutableArray.CreateBuilder<IRszSceneNode>(_file.Scene.Children.Length + _pending.Count);
        foreach (var child in _file.Scene.Children) {
            var resolved = Resolve(child);
            if (resolved != null)
                children.Add(resolved);
        }

        foreach (var guid in _pending) {
            if (_removed.Contains(guid) || !_staged.TryGetValue(guid, out var pending))
                continue;
            children.Add(Resolve(pending)!);
        }

        return new RszScene(children.ToImmutable());
    }

    private IRszSceneNode? Resolve(IRszSceneNode node) {
        if (node is RszFolder folder) {
            var children = ResolveNodes(folder.Children);
            return children == null ? folder : folder.WithChildren(children.Value);
        }

        if (node is RszGameObject gameObject) {
            if (_removed.Contains(gameObject.Guid))
                return null;

            var current = _staged.TryGetValue(gameObject.Guid, out var staged) ? staged : gameObject;
            var children = ResolveChildren(current.Children);
            return children == null ? current : current.WithChildren(children.Value);
        }

        return node;
    }

    private ImmutableArray<IRszSceneNode>? ResolveNodes(ImmutableArray<IRszSceneNode> children) {
        if (children.IsDefaultOrEmpty)
            return null;

        ImmutableArray<IRszSceneNode>.Builder? builder = null;
        for (var i = 0; i < children.Length; i++) {
            var child = children[i];
            var resolved = Resolve(child);
            if (builder == null && ReferenceEquals(resolved, child))
                continue;

            if (builder == null) {
                builder = ImmutableArray.CreateBuilder<IRszSceneNode>(children.Length);
                for (var j = 0; j < i; j++)
                    builder.Add(children[j]);
            }

            if (resolved != null)
                builder.Add(resolved);
        }

        return builder?.ToImmutable();
    }

    private ImmutableArray<RszGameObject>? ResolveChildren(ImmutableArray<RszGameObject> children) {
        if (children.IsDefaultOrEmpty)
            return null;

        ImmutableArray<RszGameObject>.Builder? builder = null;
        for (var i = 0; i < children.Length; i++) {
            var child = children[i];
            var resolved = Resolve(child);
            if (builder == null && ReferenceEquals(resolved, child))
                continue;

            if (builder == null) {
                builder = ImmutableArray.CreateBuilder<RszGameObject>(children.Length);
                for (var j = 0; j < i; j++)
                    builder.Add(children[j]);
            }

            if (resolved is RszGameObject gameObject)
                builder.Add(gameObject);
        }

        return builder?.ToImmutable();
    }

    private void Index(RszGameObject gameObject) {
        _index[gameObject.Guid] = gameObject;
        foreach (var child in gameObject.Children) {
            Index(child);
        }
    }

    private void Reindex() {
        _index.Clear();
        _file.Scene.VisitGameObjects(gameObject => {
            _index[gameObject.Guid] = gameObject;
        });
    }

    private void AddMissingPrefabs(RszScene scene) {
        var existing = new HashSet<string>(_file.Prefabs, StringComparer.Ordinal);
        VisitPreOrder(scene);

        void VisitPreOrder(IRszSceneNode node) {
            if (node is RszGameObject gameObject &&
                gameObject.Prefab != null &&
                existing.Add(gameObject.Prefab)) {
                _file.Prefabs.Add(gameObject.Prefab);
            }

            foreach (var child in node.Children) {
                VisitPreOrder(child);
            }
        }
    }

    private void ValidateUniqueGuids(RszScene scene) {
        var guids = new HashSet<Guid>();
        scene.VisitGameObjects(gameObject => {
            if (!guids.Add(gameObject.Guid))
                throw new InvalidOperationException($"Duplicate game object GUID {gameObject.Guid} in '{Path}'");
        });
    }
}
