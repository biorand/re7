using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Threading.Tasks;
using ZstdSharp;
using ZstdSharp.Unsafe;

namespace BioRand.RE7;

internal static class SeedPakWriter {
    internal const int SeedFileLevel = 19;
    internal const int SharedAssetLevel = 9;
    internal const int WindowLog = 21;

    private const uint PakMagic = 0x414B504B;
    private const byte PakMajorVersion = 4;
    private const uint PakTableHash = 0xDEC0ADDE;
    private const int HeaderSize = 16;
    private const int EntrySize = 48;
    private const byte StoredRaw = 0;
    private const byte StoredZstd = 2;
    private const int SmallestCompressedLength = 8;
    private const ulong Crc64Polynomial = 0x42F0E1EBA9EA3693;

    private static readonly uint[] StreamedContentMagics = [0x75B22630, 0x564D4552, 0x44484B42, 0x4B504B41];
    private const uint Mp4BrandMagic = 0x70797466;

    private static readonly ulong[] Crc64Table = CreateCrc64Table();

    private sealed class Blob(byte[] raw) {
        public byte[] Raw { get; } = raw;
        public byte[] Stored { get; set; } = raw;
        public byte Compression { get; set; }
        public long Offset { get; set; }
        public ulong Checksum { get; set; }
    }

    public static byte[] Write(IEnumerable<KeyValuePair<string, byte[]>> files, int zstdLevel) {
        var blobs = new Dictionary<string, Blob>(StringComparer.Ordinal);
        var entries = new SortedDictionary<ulong, Blob>();
        foreach (var (path, data) in files) {
            var contentKey = Convert.ToHexString(SHA256.HashData(data));
            if (!blobs.TryGetValue(contentKey, out var blob)) {
                blob = new Blob(data);
                blobs.Add(contentKey, blob);
            }

            entries[path.PakHash()] = blob;
        }

        var referenced = entries.Values.ToHashSet();
        var stored = blobs.Values.Where(referenced.Contains).ToArray();
        Parallel.ForEach(stored, blob => Store(blob, zstdLevel));

        long offset = HeaderSize + (long)entries.Count * EntrySize;
        foreach (var blob in stored) {
            blob.Offset = offset;
            offset += blob.Stored.Length;
        }

        var pak = new byte[offset];
        WriteHeader(pak, entries.Count);
        var entryOffset = HeaderSize;
        foreach (var (pathHash, blob) in entries) {
            WriteEntry(pak.AsSpan(entryOffset, EntrySize), pathHash, blob);
            entryOffset += EntrySize;
        }

        foreach (var blob in stored) {
            blob.Stored.CopyTo(pak.AsSpan((int)blob.Offset));
        }

        return pak;
    }

    private static void Store(Blob blob, int zstdLevel) {
        blob.Checksum = Crc64(blob.Raw);
        if (IsStoredRaw(blob.Raw))
            return;

        using var compressor = new Compressor(zstdLevel);
        compressor.SetParameter(ZSTD_cParameter.ZSTD_c_windowLog, WindowLog);
        var compressed = compressor.Wrap(blob.Raw);
        if (compressed.Length >= blob.Raw.Length)
            return;

        blob.Stored = compressed.ToArray();
        blob.Compression = StoredZstd;
    }

    private static bool IsStoredRaw(byte[] data) {
        if (data.Length < SmallestCompressedLength)
            return true;

        return StreamedContentMagics.Contains(BinaryPrimitives.ReadUInt32LittleEndian(data))
            || BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4)) == Mp4BrandMagic;
    }

    private static void WriteHeader(Span<byte> pak, int entryCount) {
        BinaryPrimitives.WriteUInt32LittleEndian(pak, PakMagic);
        pak[4] = PakMajorVersion;
        BinaryPrimitives.WriteInt32LittleEndian(pak[8..], entryCount);
        BinaryPrimitives.WriteUInt32LittleEndian(pak[12..], PakTableHash);
    }

    private static void WriteEntry(Span<byte> entry, ulong pathHash, Blob blob) {
        BinaryPrimitives.WriteUInt64LittleEndian(entry, pathHash);
        BinaryPrimitives.WriteInt64LittleEndian(entry[8..], blob.Offset);
        BinaryPrimitives.WriteInt64LittleEndian(entry[16..], blob.Stored.Length);
        BinaryPrimitives.WriteInt64LittleEndian(entry[24..], blob.Raw.Length);
        entry[32] = blob.Compression;
        BinaryPrimitives.WriteUInt64LittleEndian(entry[40..], blob.Checksum);
    }

    private static ulong Crc64(ReadOnlySpan<byte> data) {
        ulong crc = 0;
        foreach (var value in data) {
            crc = Crc64Table[(byte)(crc >> 56) ^ value] ^ (crc << 8);
        }

        return crc;
    }

    private static ulong[] CreateCrc64Table() {
        var table = new ulong[256];
        for (var i = 0; i < table.Length; i++) {
            var crc = (ulong)i << 56;
            for (var bit = 0; bit < 8; bit++) {
                crc = (crc & 0x8000000000000000) != 0 ? (crc << 1) ^ Crc64Polynomial : crc << 1;
            }

            table[i] = crc;
        }

        return table;
    }
}
