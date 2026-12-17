using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using PokoHex.Core;
using PokoHex.Web;
using Xunit;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PokoHex.Tests;

public static class SaveFolderTests
{
    [Fact]
    public static void PreserveImportedFiles()
    {
        var source = GetFiles();
        var save = SaveFolder.ReadFiles(source);
        var output = save.ExportFiles();
        foreach (var (path, data) in source)
            Assert.Equal(data, output[path.Replace('/', Path.DirectorySeparatorChar)]);
        source["S00/opaque.dat"][0] = 99;
        output[Path.Combine("S00", "opaque.dat")][0] = 88;
        Assert.Equal(new byte[] { 1, 2, 3 }, save.ExportFiles()[Path.Combine("S00", "opaque.dat")]);
        save.Common.PlayerName = "Web";
        var reopened = SaveFolder.ReadFiles(save.ExportFiles());
        Assert.Equal("Web", reopened.Common.PlayerName);
        Assert.Equal(new byte[] { 1, 2, 3 }, reopened.ExportFiles()[Path.Combine("S00", "opaque.dat")]);
    }

    [Fact]
    public static void RejectInvalidImportedPaths()
    {
        foreach (var path in new[] { "../file", "/file", "G00/../file", "C:/file", "G00//file", "G00/./file" })
        {
            var files = GetFiles();
            files.Add(path, []);
            Assert.Throws<InvalidDataException>(() => SaveFolder.ReadFiles(files));
        }
        var duplicate = GetFiles();
        duplicate.Add("g00\\cmndat.bin", duplicate["G00/CMNDAT.BIN"]);
        Assert.Throws<InvalidDataException>(() => SaveFolder.ReadFiles(duplicate));
        var missing = GetFiles();
        missing.Remove("S00/opaque.dat");
        Assert.Throws<InvalidDataException>(() => SaveFolder.ReadFiles(missing));
    }

    [Fact]
    public static void EditVersion600InventoryAndPreserveUnrecognizedSlots()
    {
        const int inventory = 0x479AA2;
        var source = GetFiles(SaveLayout.Version600, initialize: raw =>
        {
            WriteUInt32LittleEndian(raw.AsSpan(inventory), 0xA0000007u);
            raw[inventory + 4] = 24;
            WriteUInt32LittleEndian(raw.AsSpan(inventory + 5), 0x90001FFFu);
            raw[inventory + 9] = 77;
            "Original"u8.CopyTo(raw.AsSpan(0x478A9A + 7 * 25));
        });
        source.Add("E00/EXT00.BIN", [4, 5, 6]);
        source.Add("B00/CMNDAT.BIN", [7, 8, 9]);
        source.Add("G00/STGDAT01.BIN", [10, 11]);
        source.Add("G00/SCSHDAT.BIN", [12, 13]);
        var wrapped = new Dictionary<string, byte[]>();
        foreach (var (path, data) in source)
            wrapped.Add($"slot/{path}", data);

        using var zip = SaveArchive.WriteZip(wrapped);
        foreach (var save in new[] { SaveArchive.ReadFiles(wrapped), SaveArchive.ReadZip(zip) })
        {
            Assert.True(save.Common.Layout.PreserveUnknownInventory);
            Assert.Equal(0x02000258u, save.Common.Layout.Version);
            Assert.Equal("Original", save.Common.PlayerName);
            Assert.Equal(130, save.Common.Inventory.Length);
            Assert.True(save.Common.LifeCoinsEditable);
            Assert.False(save.IsEdited);
            Assert.Equal((ushort)7, save.Common.Inventory[0].ItemId);
            Assert.True(save.Common.CanEditInventorySlot(0));
            Assert.False(save.Common.CanEditInventorySlot(1));
            Assert.Throws<ArgumentException>(() => save.Common.SetInventorySlot(1, 0, 0));
            Assert.Throws<ArgumentException>(() => save.Common.SetInventorySlot(0, 8191, 1));

            var expected = (byte[])save.Common.Data.Clone();
            expected[inventory + 4] = 25;
            const int secondary = inventory + 120 * 5;
            WriteUInt32LittleEndian(expected.AsSpan(secondary), 404u);
            expected[secondary + 4] = 3;
            expected[0x40D22B + 7] = expected[0x40D22B + 404] = 0x43;
            WriteInt32LittleEndian(expected.AsSpan(0x477A35), 240);
            expected.AsSpan(0x478A9A + 7 * 25, 25).Clear();
            "Test"u8.CopyTo(expected.AsSpan(0x478A9A + 7 * 25));
            expected[0x40FB19 + 7] = 1;
            expected[0x40FC18] = 7;
            save.Common.SetInventorySlot(0, 7, 25);
            save.Common.SetInventorySlot(120, 404, 3);
            save.Common.LifeCoins = 240;
            save.Common.PlayerName = "Test";
            Assert.NotNull(save.Common.Abilities);
            save.Common.Abilities.LearnReaction(7);

            using var exported = SaveArchive.WriteZip(save);
            var reopened = SaveArchive.ReadZip(exported);
            Assert.Equal(expected, reopened.Common.Data);
            var output = reopened.ExportFiles();
            Assert.Equal(source.Count, output.Count);
            foreach (var (path, data) in source)
            {
                if (path != "G00/CMNDAT.BIN")
                    Assert.Equal(data, output[path.Replace('/', Path.DirectorySeparatorChar)]);
            }

            save.Common.Inventory[1].Count = 1;
            Assert.Throws<InvalidDataException>(() => save.ExportFiles());
            save.Common.Inventory[1].Count = 77;
            save.Common.Inventory[0].RawValue = 8191;
            Assert.Throws<InvalidDataException>(() => save.ExportFiles());
        }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public static void RejectWrongVersion600PayloadSize(int delta)
    {
        var error = Record.Exception(() => SaveArchive.ReadFiles(GetFiles(SaveLayout.Version600, delta)));
        if (delta < 0)
            Assert.IsType<EndOfStreamException>(error);
        else
            Assert.IsType<InvalidDataException>(error);
    }

    private static Dictionary<string, byte[]> GetFiles(SaveLayout? layout = null, int sizeDelta = 0, Action<byte[]>? initialize = null)
    {
        layout ??= SaveLayout.Version70;
        var raw = new byte[layout.DataSize + sizeDelta];
        initialize?.Invoke(raw);
        using var output = new MemoryStream();
        output.Write(new byte[layout.HeaderSize]);
        using (var zlib = new ZLibStream(output, CompressionLevel.Fastest, true))
            zlib.Write(raw);
        var common = output.ToArray();
        WriteUInt32LittleEndian(common, 0x31227687);
        WriteUInt32LittleEndian(common.AsSpan(4), layout.Version);
        WriteUInt32LittleEndian(common.AsSpan(8), 0x40001);
        WriteInt32LittleEndian(common.AsSpan(0x10), common.Length);
        return new Dictionary<string, byte[]>
        {
            ["G00/CMNDAT.BIN"] = common,
            ["S00/opaque.dat"] = [1, 2, 3],
        };
    }
}
