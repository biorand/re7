using IntelOrca.Biohazard.REE.Package;
using IntelOrca.Biohazard.REE.Rsz;
using System.Reflection;

namespace BioRand.RE7;

public static class EmbeddedData {
    private static readonly Assembly assembly = Assembly.GetExecutingAssembly();
    public const string DataDirectoryName = "data";

    private static readonly Lazy<RszTypeRepository> _rszTypeRepository = new(() =>
        RszRepositorySerializer.Default.FromJson(GetFile("rszre7rt.json.gz").Ungzip()));

    private static readonly Lazy<PakList> _pakList = new(() =>
        new PakList(Encoding.UTF8.GetString(GetFile("pakcontentsrt.txt.gz").Ungzip())));

    public static RszTypeRepository RszTypeRepository => _rszTypeRepository.Value;
    public static PakList PakList => _pakList.Value;

    public static Stream? GetStream(string name) {
        var exeDirectory = AppContext.BaseDirectory;
        var dataDirectory = Path.Combine(exeDirectory, DataDirectoryName);
        var dataPath = Path.Combine(dataDirectory, name.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(dataPath))
            return new MemoryStream(File.ReadAllBytes(dataPath));

        var resourcePath = name.Replace('/', '.').Replace('\\', '.');
        var resourceName = $"BioRand.RE7.{DataDirectoryName}.{resourcePath}";
        return assembly.GetManifestResourceStream(resourceName);
    }

    public static byte[] GetFile(string name) {
        return TryGetFile(name) ?? throw new FileNotFoundException($"{name} not found");
    }

    public static byte[]? TryGetFile(string name) {
        using var stream = GetStream(name);
        if (stream == null)
            return null;

        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    public static byte[]? GetCompressedFile(string name) {
        using var stream = GetStream(name);
        if (stream == null)
            return null;

        using var gzipStream = new GZipStream(stream, CompressionMode.Decompress);
        using var ms = new MemoryStream();
        gzipStream.CopyTo(ms);
        return ms.ToArray();
    }
}
