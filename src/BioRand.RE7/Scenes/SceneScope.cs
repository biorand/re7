using System.Diagnostics;
using IntelOrca.Biohazard.REE.Rsz;

namespace BioRand.RE7.Scenes;

internal sealed class SceneScope : IDisposable {
    private readonly ISceneEnvironment _environment;
    private readonly bool _allowModeUpgrade;
    private readonly object _lock = new();
    private readonly Dictionary<string, SceneSession> _sessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<SceneSession> _openOrder = [];
    private readonly Dictionary<string, RszGameObject> _templates = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public SceneScope(Re7RandomizerGenerator randomizer)
        : this(new GeneratorSceneEnvironment(randomizer)) {
    }

    internal SceneScope(ISceneEnvironment environment, bool allowModeUpgrade = false) {
        _environment = environment;
        _allowModeUpgrade = allowModeUpgrade;
    }

    public SceneSession Open(string path) => GetOrCreate(path, writable: true);

    public SceneSession Read(string path) => GetOrCreate(path, writable: false);

    public bool Exists(string path) => _environment.Exists(path);

    public void CommitAll() {
        SceneSession[] sessions;
        lock (_lock) {
            sessions = [.. _openOrder];
        }

        foreach (var session in sessions) {
            if (session.IsWritable && !session.IsCommitted && !session.IsDiscarded)
                session.Commit();
        }
    }

    internal void FlushIfDirty(string path) {
        SceneSession? session;
        lock (_lock) {
            _sessions.TryGetValue(path, out session);
        }

        if (session is { IsWritable: true, IsDirty: true, IsCommitted: false, IsDiscarded: false }) {
            session.Commit();
        }
    }

    internal void Invalidate(string path) {
        lock (_lock) {
            if (_sessions.Remove(path, out var session)) {
                _openOrder.Remove(session);
                session.Dispose();
            }
        }
    }

    public RszGameObject GetTemplate(string scenePath, string objectName) {
        var key = $"{scenePath}\0{objectName}";
        lock (_lock) {
            if (_templates.TryGetValue(key, out var cached))
                return cached;
        }

        var scene = SharedVanillaFiles.ReadScene(_environment.GetScene(scenePath), _environment.TypeRepository);
        var template = scene.FindGameObject(objectName)
            ?? throw new Exception($"{objectName} not found in {scenePath}");

        lock (_lock) {
            _templates[key] = template;
        }
        return template;
    }

    public void Dispose() {
        lock (_lock) {
            if (_disposed)
                return;

            _disposed = true;
            foreach (var session in _openOrder) {
                session.Dispose();
            }
            _sessions.Clear();
            _openOrder.Clear();
            _templates.Clear();
        }
    }

    [Conditional("DEBUG")]
    public void VerifyAllCommitted() {
        lock (_lock) {
            var uncommitted = _openOrder.FirstOrDefault(
                x => x.IsWritable && !x.IsCommitted && !x.IsDiscarded);
            if (uncommitted != null)
                throw new InvalidOperationException(
                    $"Scene '{uncommitted.Path}' was opened for writing but never committed");
        }
    }

    private SceneSession GetOrCreate(string path, bool writable) {
        lock (_lock) {
            if (_sessions.TryGetValue(path, out var existing)) {
                if (existing.IsDiscarded) {
                    throw new InvalidOperationException(
                        $"Scene '{path}' was discarded and cannot be reopened in this scope");
                }
                if (existing.IsWritable != writable) {
                    if (_allowModeUpgrade) {
                        if (writable)
                            existing.PromoteToWritable();
                        return existing;
                    }
                    throw new InvalidOperationException(
                        $"Scene '{path}' is already open for {(existing.IsWritable ? "writing" : "reading")}");
                }
                return existing;
            }

            var session = new SceneSession(_environment, path, writable);
            _sessions.Add(path, session);
            _openOrder.Add(session);
            return session;
        }
    }
}
