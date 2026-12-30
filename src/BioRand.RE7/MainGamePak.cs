using System.Buffers.Binary;
using System.Collections.Frozen;

namespace BioRand.RE7;

internal static class MainGamePak {
    private const string PathHashesFile = "main_pak_hashes.bin";

    private static readonly Lazy<FrozenSet<ulong>> PathHashes = new(() => ReadPathHashes(EmbeddedData.GetFile(PathHashesFile)));

    public static bool Contains(string path) => PathHashes.Value.Contains(path.PakHash());

    private static FrozenSet<ulong> ReadPathHashes(byte[] data) {
        var hashes = new ulong[data.Length / sizeof(ulong)];
        for (var i = 0; i < hashes.Length; i++) {
            hashes[i] = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(i * sizeof(ulong)));
        }

        return hashes.ToFrozenSet();
    }
}
