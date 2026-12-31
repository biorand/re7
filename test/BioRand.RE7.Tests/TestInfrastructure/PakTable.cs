using System.Buffers.Binary;

namespace BioRand.RE7.Tests.TestInfrastructure;

internal sealed record PakTableEntry(
    ulong PathHash, long Offset, long StoredSize, long RawSize, byte Compression, ulong Checksum);

internal static class PakTable {
    private const int HeaderSize = 16;
    private const int EntrySize = 48;

    public static PakTableEntry[] Read(byte[] pak) {
        var count = BinaryPrimitives.ReadInt32LittleEndian(pak.AsSpan(8));
        var entries = new PakTableEntry[count];
        for (var i = 0; i < count; i++) {
            var entry = pak.AsSpan(HeaderSize + i * EntrySize, EntrySize);
            entries[i] = new PakTableEntry(
                BinaryPrimitives.ReadUInt64LittleEndian(entry),
                BinaryPrimitives.ReadInt64LittleEndian(entry[8..]),
                BinaryPrimitives.ReadInt64LittleEndian(entry[16..]),
                BinaryPrimitives.ReadInt64LittleEndian(entry[24..]),
                entry[32],
                BinaryPrimitives.ReadUInt64LittleEndian(entry[40..]));
        }

        return entries;
    }

    public static PakTableEntry Find(byte[] pak, string path)
        => Read(pak).Single(entry => entry.PathHash == BioRand.RE7.PakPath.PakHash(path));
}
