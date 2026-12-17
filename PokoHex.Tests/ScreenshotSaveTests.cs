using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using PokoHex.Core;
using Xunit;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PokoHex.Tests;

public static class ScreenshotSaveTests
{
    [Fact]
    public static void ResetVersion514PhotoPreservesOpaqueRecords()
    {
        const int primary = 0x2EC;
        const int stride = 234;
        const int secondary = 0xAFF6;
        var raw = new byte[0x4EEE37D];
        for (int i = 0; i < 187; i++)
            raw.AsSpan(primary + i * stride, 8).Fill(0xFF);
        for (int i = 0; i < 135; i++)
            raw.AsSpan(secondary + i * stride, 8).Fill(0xFF);
        WriteUInt64LittleEndian(raw.AsSpan(0x12B5C), 187 * 256000);
        WriteUInt64LittleEndian(raw.AsSpan(0x2DBA36C), 256000);
        WriteUInt64LittleEndian(raw.AsSpan(0x2DF8B75), 135 * 256000);

        var ids = Enumerable.Range(1, PhotoHistory.SIZE - 1).Where(PhotoOpInfo.IsPublic).Take(2).ToArray();
        var editable = primary + stride;
        var locked = primary + 2 * stride;
        WriteUInt64LittleEndian(raw.AsSpan(editable), 0);
        WriteUInt32LittleEndian(raw.AsSpan(editable + 20), (uint)ids[0]);
        raw[editable + 25] = 4;
        WriteUInt64LittleEndian(raw.AsSpan(locked), 1);
        WriteUInt32LittleEndian(raw.AsSpan(locked + 20), (uint)ids[1]);
        raw[locked + 25] = 4;
        raw[locked + PhotoEntry.SIZE] = 0x7F;
        using var output = new MemoryStream();
        output.Write(new byte[ScreenshotSave.HeaderSize]);
        using (var zlib = new ZLibStream(output, CompressionLevel.Fastest, true))
            zlib.Write(raw);
        var packed = output.ToArray();
        WriteUInt32LittleEndian(packed, 0x31227687);
        WriteUInt32LittleEndian(packed.AsSpan(4), ScreenshotSave.Version514);
        WriteUInt32LittleEndian(packed.AsSpan(8), 0x40001);
        WriteInt32LittleEndian(packed.AsSpan(0x10), packed.Length);

        var screenshots = ScreenshotSave.Read(packed);
        var photos = new PhotoOps(new PhotoHistory(new byte[PhotoHistory.SIZE]), screenshots);
        Assert.False(photos.CanReset(ids[1]));
        Assert.Throws<ArgumentException>(() => photos.Reset(ids[1]));
        Assert.True(photos.CanReset(ids[0]));
        photos.Reset(ids[0]);
        Assert.True(screenshots.IsEdited);
        photos.UndoEdit();
        Assert.False(screenshots.IsEdited);
        photos.RedoEdit();
        raw.AsSpan(editable, PhotoEntry.SIZE).Clear();
        raw.AsSpan(editable, 8).Fill(0xFF);
        var reopened = ScreenshotSave.Read(screenshots.Write());
        Assert.True(reopened.Data.Span.SequenceEqual(raw));
    }
}
