using System.Buffers.Binary;
using BioRand.RE7.Extensions;
using BioRand.RE7.Scenes;
using IntelOrca.Biohazard.REE.Rsz;

namespace BioRand.RE7.Tests.TestInfrastructure;

internal sealed class InMemorySceneEnvironment : ISceneEnvironment {
    private const uint UserFileMagic = 5395285;

    private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);

    public List<string> SceneLoads { get; } = [];
    public List<string> UserFileLoads { get; } = [];
    public List<(string Path, byte[] Data)> Writes { get; } = [];

    public RszTypeRepository TypeRepository => EmbeddedData.RszTypeRepository;
    public IReadOnlyDictionary<string, byte[]> Files => _files;

    public bool Exists(string path) => _files.ContainsKey(path);

    public bool HasModifiedFile(string path) => Writes.Any(w => w.Path.Equals(path, StringComparison.OrdinalIgnoreCase));

    public ScnFile GetScene(string path) {
        SceneLoads.Add(path);
        return new ScnFile(FileVersions.SceneFileVersion, _files[path]);
    }

    public UserFile GetUserFile(string path) {
        UserFileLoads.Add(path);
        return new UserFile(_files[path]);
    }

    public byte[] GetFile(string path) => _files[path];

    public byte[]? TryGetFile(string path) => _files.TryGetValue(path, out var data) ? data : null;

    public void SetFile(string path, ReadOnlyMemory<byte> data) {
        var copy = data.ToArray();
        _files[path] = copy;
        Writes.Add((path, copy));
    }

    public void AddFile(string path, byte[] data) => _files[path] = data;

    public void AddScene(string path, RszScene scene) {
        var builder = new ScnFile.Builder(TypeRepository, FileVersions.SceneFileVersion, 16) {
            Scene = scene
        };
        _files[path] = builder.Build().Data.ToArray();
    }

    public void AddUserFile(string path, RszObjectNode root) {
        var rsz = new RszFile.Builder(TypeRepository, 16) { Objects = [root] }.Build();
        var bytes = new byte[48 + rsz.Data.Length];

        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0), UserFileMagic);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(16), 48);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(24), 48);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(32), 48);
        rsz.Data.CopyTo(bytes.AsMemory(48));

        _files[path] = bytes;
    }

    public void AddUserFile<T>(string path, T value) where T : notnull
        => AddUserFile(path, TypeRepository.Serialize(value));

    public RszScene ReadScene(string path)
        => new ScnFile(FileVersions.SceneFileVersion, _files[path]).ReadScene(TypeRepository);

    public T DeserializeUserFile<T>(string path)
        => RszSerializer.Deserialize<T>(new UserFile(_files[path]).GetObjects(TypeRepository)[0])!;
}
