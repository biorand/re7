using BioRand.RE7.Tests.TestInfrastructure;
using IntelOrca.Biohazard.REE.Package;
using System.Buffers.Binary;
using BioRand.RE7;
using BioRand.RE7.Models;

namespace BioRand.RE7.Tests;

public class SeedPakWriterTests {
    private const string ScenePath = "natives/stm/leveldesign/test.scn.20";
    private const string OtherScenePath = "natives/stm/leveldesign/other.scn.20";
    private const string NoisePath = "natives/stm/noise.tex.35";
    private const string TinyPath = "natives/stm/biorand/tiny.txt";
    private const string SoundBankPath = "natives/stm/sound/wwise/test.bnk.2.stm.en";
    private const byte Raw = 0;
    private const byte Zstd = 2;
    private const uint ZstdFrameMagic = 0xFD2FB528;
    private const long LargestWindow = 1 << SeedPakWriter.WindowLog;

    private static readonly byte[] Scene = EmbeddedData.GetFile("template.scn.20");
    private static readonly byte[] Noise = CreateNoise(64 * 1024);
    private static readonly byte[] Tiny = [1, 2, 3];
    private static readonly byte[] SoundBank = [.. "BKHD"u8, .. new byte[4096]];

    [Fact]
    public void Write_EveryEntryReadsBackThroughThePakReader() {
        var files = new Dictionary<string, byte[]> {
            [ScenePath] = Scene,
            [NoisePath] = Noise,
            [TinyPath] = Tiny,
            [SoundBankPath] = SoundBank,
        };

        using var pak = new PakFile(SeedPakWriter.Write(files, SeedPakWriter.SeedFileLevel));

        Assert.Equal(files.Count, pak.EntryCount);
        foreach (var (path, data) in files) {
            Assert.Equal(data, pak.GetEntryData(path));
        }
    }

    [Fact]
    public void Write_MatchesTheLibraryWriterOnPathHashAndChecksum() {
        var library = new PakFileBuilder();
        library.AddEntry(ScenePath, Scene);

        var expected = Assert.Single(PakTable.Read(library.ToByteArray()));
        var actual = Assert.Single(PakTable.Read(SeedPakWriter.Write([new(ScenePath, Scene)], SeedPakWriter.SeedFileLevel)));

        Assert.Equal(expected.PathHash, actual.PathHash);
        Assert.Equal(expected.Checksum, actual.Checksum);
        Assert.Equal(expected.RawSize, actual.RawSize);
    }

    [Theory]
    [InlineData(SeedPakWriter.SeedFileLevel)]
    [InlineData(SeedPakWriter.SharedAssetLevel)]
    public void Write_CompressesHarderThanTheLibraryWriter(int zstdLevel) {
        var library = new PakFileBuilder();
        library.AddEntry(ScenePath, Scene);

        var pak = SeedPakWriter.Write([new(ScenePath, Scene)], zstdLevel);

        var entry = PakTable.Find(pak, ScenePath);
        Assert.Equal(Zstd, entry.Compression);
        Assert.True(pak.Length < library.ToByteArray().Length,
            $"{pak.Length} bytes against the library writer's {library.ToByteArray().Length}");
    }

    [Theory]
    [InlineData(64 * 1024, SeedPakWriter.SeedFileLevel)]
    [InlineData(6 * 1024 * 1024, SeedPakWriter.SeedFileLevel)]
    [InlineData(6 * 1024 * 1024, SeedPakWriter.SharedAssetLevel)]
    public void Write_FramesNeedNoLargerWindowThanTheSeedsTheGameAlreadyLoads(int length, int zstdLevel) {
        var data = CreateRepetitive(length);

        var pak = SeedPakWriter.Write([new(ScenePath, data)], zstdLevel);

        var entry = PakTable.Find(pak, ScenePath);
        Assert.Equal(Zstd, entry.Compression);
        Assert.True(ReadFrameWindow(pak.AsSpan((int)entry.Offset)) <= LargestWindow);
    }

    [Fact]
    public void Write_StoresContentThatDoesNotShrinkOrIsStreamedAsRawBytes() {
        var pak = SeedPakWriter.Write([new(NoisePath, Noise), new(TinyPath, Tiny), new(SoundBankPath, SoundBank)], SeedPakWriter.SeedFileLevel);

        foreach (var (path, data) in new[] { (NoisePath, Noise), (TinyPath, Tiny), (SoundBankPath, SoundBank) }) {
            var entry = PakTable.Find(pak, path);
            Assert.Equal(Raw, entry.Compression);
            Assert.Equal(data, pak.AsSpan((int)entry.Offset, (int)entry.StoredSize).ToArray());
        }
    }

    [Fact]
    public void Write_StoresIdenticalContentOnce() {
        var shared = SeedPakWriter.Write([new(ScenePath, Scene), new(OtherScenePath, [.. Scene])], SeedPakWriter.SeedFileLevel);
        var single = SeedPakWriter.Write([new(ScenePath, Scene)], SeedPakWriter.SeedFileLevel);

        var first = PakTable.Find(shared, ScenePath);
        var second = PakTable.Find(shared, OtherScenePath);
        Assert.Equal(first.Offset, second.Offset);
        Assert.Equal(first.StoredSize, second.StoredSize);
        Assert.Equal(single.Length + 48, shared.Length);
        using var pak = new PakFile(shared);
        Assert.Equal(Scene, pak.GetEntryData(ScenePath));
        Assert.Equal(Scene, pak.GetEntryData(OtherScenePath));
    }

    [Fact]
    public void Write_SeedFilesAreCompressedHarderThanSharedAssets() {
        var seed = SeedPakWriter.Write([new(ScenePath, Scene)], SeedPakWriter.SeedFileLevel);
        var shared = SeedPakWriter.Write([new(ScenePath, Scene)], SeedPakWriter.SharedAssetLevel);

        Assert.True(seed.Length < shared.Length, $"{seed.Length} bytes against {shared.Length}");
    }

    [Fact]
    public void Write_GivesTheSameBytesForTheSameFiles() {
        KeyValuePair<string, byte[]>[] files = [
            new(ScenePath, Scene), new(NoisePath, Noise), new(OtherScenePath, CreateRepetitive(300_000)),
        ];

        Assert.Equal(SeedPakWriter.Write(files, SeedPakWriter.SeedFileLevel), SeedPakWriter.Write(files, SeedPakWriter.SeedFileLevel));
    }

    private static long ReadFrameWindow(ReadOnlySpan<byte> frame) {
        Assert.Equal(ZstdFrameMagic, BinaryPrimitives.ReadUInt32LittleEndian(frame));
        var descriptor = frame[4];
        var singleSegment = (descriptor & 0x20) != 0;
        if (!singleSegment) {
            var windowDescriptor = frame[5];
            var windowBase = 1L << (10 + (windowDescriptor >> 3));
            return windowBase + windowBase / 8 * (windowDescriptor & 7);
        }

        return (descriptor >> 6) switch {
            0 => frame[5],
            1 => BinaryPrimitives.ReadUInt16LittleEndian(frame[5..]) + 256,
            2 => BinaryPrimitives.ReadUInt32LittleEndian(frame[5..]),
            _ => (long)BinaryPrimitives.ReadUInt64LittleEndian(frame[5..]),
        };
    }

    private static byte[] CreateNoise(int length) {
        var data = new byte[length];
        new Random(61).NextBytes(data);
        return data;
    }

    private static byte[] CreateRepetitive(int length) {
        var random = new Random(61);
        var data = new byte[length];
        for (var i = 0; i < data.Length; i++) {
            data[i] = (byte)random.Next(8);
        }

        return data;
    }
}
