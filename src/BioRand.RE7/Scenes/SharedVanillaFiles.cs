using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using IntelOrca.Biohazard.REE.Package;
using IntelOrca.Biohazard.REE.Rsz;

namespace BioRand.RE7.Scenes;

internal sealed class SharedVanillaFiles : IDisposable {
    private static readonly ConcurrentDictionary<string, SharedVanillaFiles> _byInputPath = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConditionalWeakTable<byte[], SharedScene> _scenesByData = new();

    private readonly string _gameInputPath;
    private readonly object _pakLock = new();
    private PatchedPakFile? _pakFile;
    private volatile bool _disposed;
    private readonly ConcurrentDictionary<string, byte[]?> _files = new(StringComparer.OrdinalIgnoreCase);

    private static readonly AsyncLocal<bool> _bypassed = new();

    private SharedVanillaFiles(string gameInputPath) {
        _gameInputPath = gameInputPath;
    }

    internal static bool Bypassed { get => _bypassed.Value; set => _bypassed.Value = value; }

    internal static IDisposable Share(string gameInputPath) {
        var normalized = NormalizePath(gameInputPath);
        var created = new SharedVanillaFiles(normalized);
        var active = _byInputPath.GetOrAdd(normalized, created);
        if (!ReferenceEquals(active, created)) {
            created.Dispose();
            return NoOpDisposable.Instance;
        }
        return new ShareScope(normalized, active);
    }

    internal static void Invalidate(string gameInputPath) {
        if (string.IsNullOrEmpty(gameInputPath))
            return;

        var normalized = NormalizePath(gameInputPath);
        if (_byInputPath.TryRemove(normalized, out var shared))
            shared.Dispose();
    }

    internal static SharedVanillaFiles? For(string gameInputPath) =>
        !Bypassed && gameInputPath.Length != 0 && _byInputPath.TryGetValue(NormalizePath(gameInputPath), out var shared)
            ? shared
            : null;

    internal KeyValuePair<string, byte[]?>[] Files => _files.ToArray();

    internal byte[]? GetOrRead(string path) {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_files.TryGetValue(path, out var data))
            return data;

        data = _files.GetOrAdd(path, ReadFromInput(path));
        if (data != null)
            Track(data);
        return data;
    }

    public void Dispose() {
        lock (_pakLock) {
            if (_disposed)
                return;
            _disposed = true;
            _pakFile?.Dispose();
            _pakFile = null;
        }

        foreach (var entry in _files.ToArray()) {
            if (entry.Value != null)
                Untrack(entry.Value);
        }
        _files.Clear();
    }

    private byte[]? ReadFromInput(string path) {
        if (_gameInputPath.EndsWith(".pak", StringComparison.OrdinalIgnoreCase)) {
            lock (_pakLock) {
                ObjectDisposedException.ThrowIf(_disposed, this);
                _pakFile ??= new PatchedPakFile(_gameInputPath);
                return _pakFile.GetEntryData(path);
            }
        }

        ObjectDisposedException.ThrowIf(_disposed, this);
        var filePath = Path.Combine(_gameInputPath, path);
        return File.Exists(filePath) ? File.ReadAllBytes(filePath) : null;
    }

    private static string NormalizePath(string gameInputPath) => Path.GetFullPath(gameInputPath);

    private sealed class ShareScope(string path, SharedVanillaFiles instance) : IDisposable {
        private int _disposed;

        public void Dispose() {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            _byInputPath.TryRemove(new KeyValuePair<string, SharedVanillaFiles>(path, instance));
            instance.Dispose();
        }
    }

    private sealed class NoOpDisposable : IDisposable {
        public static readonly NoOpDisposable Instance = new();
        public void Dispose() { }
    }

    internal static void Track(byte[] data) => _scenesByData.TryAdd(data, new SharedScene());

    internal static void Untrack(byte[] data) => _scenesByData.Remove(data);

    internal static RszScene ReadScene(ScnFile file, RszTypeRepository repository) =>
        SharedSceneOf(file, repository)?.Scene(file, repository) ?? file.ReadScene(repository);

    internal static ScnFile.Builder ToBuilder(ScnFile file, RszTypeRepository repository) =>
        ToBuilder(file, repository, out _);

    internal static ScnFile.Builder ToBuilder(ScnFile file, RszTypeRepository repository, out SharedScene? shared) {
        shared = SharedSceneOf(file, repository);
        if (shared == null)
            return file.ToBuilder(repository);

        var builder = new ScnFile.Builder(repository, file.Version, file.RszVersion) {
            Scene = shared.Scene(file, repository)
        };
        builder.Resources.AddRange(file.Resources);
        builder.Prefabs.AddRange(file.Prefabs);
        return builder;
    }

    internal static byte[]? WholeArrayOf(ReadOnlyMemory<byte> data) =>
        MemoryMarshal.TryGetArray(data, out var segment) && segment.Array != null
            && segment.Offset == 0 && segment.Count == segment.Array.Length
            ? segment.Array
            : null;

    private static SharedScene? SharedSceneOf(ScnFile file, RszTypeRepository repository) {
        if (!ReferenceEquals(repository, EmbeddedData.RszTypeRepository))
            return null;

        return WholeArrayOf(file.Data) is { } array && _scenesByData.TryGetValue(array, out var shared) ? shared : null;
    }

    internal sealed class SharedScene {
        private RszScene? _scene;
        private byte[]? _rebuilt;

        internal RszScene Scene(ScnFile file, RszTypeRepository repository) =>
            LazyInitializer.EnsureInitialized(ref _scene, () => file.ReadScene(repository));

        internal ReadOnlyMemory<byte> Rebuilt(Func<ReadOnlyMemory<byte>> build) =>
            LazyInitializer.EnsureInitialized(ref _rebuilt, () => build().ToArray());
    }
}
