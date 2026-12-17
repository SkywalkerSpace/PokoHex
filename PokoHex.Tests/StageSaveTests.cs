using System;
using System.IO;
using System.IO.Compression;
using PokoHex.Core;
using Xunit;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PokoHex.Tests;

public static class StageSaveTests
{
    [Theory]
    [InlineData(StageSave.Version, 0x58571B)]
    [InlineData(StageSave.Version605, 0x5907F2)]
    public static void PreserveStaleLinksAndValidatePoints(uint version, int chunkMap)
    {
        var raw = new byte[StageSave.DataSize];
        var pool = chunkMap + 0x2008;
        var secondPoint = pool + 0xC80000 + 4;
        raw.AsSpan(chunkMap, 0x2000).Fill(0xFF);
        WriteUInt16LittleEndian(raw.AsSpan(chunkMap), 0);
        WriteInt32LittleEndian(raw.AsSpan(chunkMap + 0x2000), 1);
        WriteInt32LittleEndian(raw.AsSpan(chunkMap + 0x2004), 2);
        // Forward link and a stale link beyond the active pool, as in issue #8.
        WriteUInt32LittleEndian(raw.AsSpan(pool), 1);
        WriteUInt32LittleEndian(raw.AsSpan(pool + 4), 1498);
        WriteUInt32LittleEndian(raw.AsSpan(pool + 16), 5);
        WriteUInt32LittleEndian(raw.AsSpan(pool + 20), 1498);
        WriteUInt32LittleEndian(raw.AsSpan(pool + 24), 1 << 4);
        WriteUInt32LittleEndian(raw.AsSpan(secondPoint), 1 << 12);
        var original = Pack(raw, version);
        var stage = StageSave.Read(original);
        Assert.Equal(2, stage.Parts.Length);
        Assert.Equal(1u, stage.Parts[0].Link);
        Assert.Equal(5u, stage.Parts[1].Link);
        Assert.False(stage.IsEdited);
        Assert.Equal(original, stage.Write());

        WriteUInt32LittleEndian(raw.AsSpan(secondPoint), 0);
        Assert.Throws<InvalidDataException>(() => StageSave.Read(Pack(raw, version)));
        WriteUInt32LittleEndian(raw.AsSpan(secondPoint), (1 << 12) | 1);
        Assert.Throws<InvalidDataException>(() => StageSave.Read(Pack(raw, version)));
    }

    private static byte[] Pack(byte[] raw, uint version)
    {
        using var output = new MemoryStream();
        output.Write(new byte[StageSave.HeaderSize]);
        using (var zlib = new ZLibStream(output, CompressionLevel.Fastest, true))
            zlib.Write(raw);
        var data = output.ToArray();
        WriteUInt32LittleEndian(data, 0x31227687);
        WriteUInt32LittleEndian(data.AsSpan(4), version);
        WriteInt32LittleEndian(data.AsSpan(0x10), data.Length);
        return data;
    }
}
