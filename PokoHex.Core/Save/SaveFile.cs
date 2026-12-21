using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PokoHex.Core;

public sealed class SaveFile
{
    public const int MaxUnknownInventoryCount = 99;
    private const uint Magic = 0x31227687;
    private static readonly UTF8Encoding Encoding = new(false, true);
    private readonly byte[] Original;
    private readonly byte[] OriginalData;
    public byte[] Data { get; }
    public SaveLayout Layout { get; }
    public Item[] Inventory { get; }
    public Villager[] Villagers { get; }
    public PlayerAbilities? Abilities { get; }
    public FunctionFlags? Flags { get; }
    public PhotoHistory? Photos { get; }
    public PhotoStyleHistory? PhotoStyles { get; }
    public Catalogue? Catalogue { get; }
    public bool IsEdited => !Data.AsSpan().SequenceEqual(OriginalData);

    private SaveFile(byte[] original, byte[] data, SaveLayout layout)
    {
        Original = original;
        OriginalData = (byte[])data.Clone();
        Data = data;
        Layout = layout;
        Inventory = Enumerable.Range(0, layout.InventoryCount)
            .Select(i => new Item(Data.AsMemory(layout.InventoryOffset + (i * Item.SIZE), Item.SIZE),
                layout.ObtainedItemsOffset != 0,
                layout.ObtainedItemsOffset != 0 ? Data.AsMemory(layout.ObtainedItemsOffset, SaveLayout.ObtainedItemsCount) : default)).ToArray();
        Villagers = Enumerable.Range(0, layout.VillagerCount)
            .Select(i => new Villager(i, Data.AsMemory(i * Villager.SIZE, Villager.SIZE),
                Data.AsMemory(layout.VillagerHomeOffset + (i * VillagerHome.SIZE), VillagerHome.SIZE))).ToArray();
        if (layout.FunctionFlagsOffset != 0)
            Flags = new FunctionFlags(Data.AsMemory(layout.FunctionFlagsOffset, FunctionFlags.SIZE));
        if (layout.PhotoHistoryOffset != 0)
            Photos = new PhotoHistory(Data.AsMemory(layout.PhotoHistoryOffset, PhotoHistory.SIZE));
        if (layout.PhotoStyleOffset != 0)
            PhotoStyles = new PhotoStyleHistory(Data.AsMemory(layout.PhotoStyleOffset, PhotoStyleHistory.SIZE));
        if (layout.PokedexOffset != 0)
            Catalogue = new Catalogue(Data.AsMemory(layout.PokedexOffset, Catalogue.PokedexCount),
                Data.AsMemory(layout.HabitatOffset, Catalogue.HabitatCount * Catalogue.HabitatSize),
                Data.AsMemory(layout.RecipeOffset, Catalogue.RecipeCount * Catalogue.RecipeSize),
                Data.AsMemory(layout.CookingOffset, Catalogue.CookingCount));
        if (layout.PlayerAbilitiesOffset != 0)
            Abilities = new PlayerAbilities(Data.AsMemory(layout.PlayerAbilitiesOffset, PlayerAbilities.ReactionTableEnd),
                Data.AsMemory(layout.ReactionWheelOffset, PlayerAbilities.ReactionWheelCount * 2),
                Data.AsMemory(layout.FunctionFlagsOffset, FunctionFlags.SIZE));
    }

    public bool LifeCoinsEditable => Layout.LifeCoinsOffset != 0;

    public int LifeCoins
    {
        get => LifeCoinsEditable ? ReadInt32LittleEndian(Data.AsSpan(Layout.LifeCoinsOffset)) : 0;
        set
        {
            if (!LifeCoinsEditable)
                throw new InvalidOperationException("Life Coin editing is not available.");
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            WriteInt32LittleEndian(Data.AsSpan(Layout.LifeCoinsOffset), value);
        }
    }

    public string PlayerName
    {
        get => ReadName(GetNameOffset());
        set
        {
            if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsControl))
                throw new ArgumentException("Enter a name without control characters.");
            var bytes = Encoding.GetBytes(value);
            if (bytes.Length >= Layout.PlayerNameSize)
                throw new ArgumentException($"The name must fit in {Layout.PlayerNameSize - 1} UTF-8 bytes.");

            var old = PlayerName;
            for (int i = 0; i < Layout.PlayerNameCount; i++)
            {
                var offset = Layout.PlayerNameOffset + (i * Layout.PlayerNameSize);
                if (ReadName(offset) != old)
                    continue;
                var dest = Data.AsSpan(offset, Layout.PlayerNameSize);
                dest.Clear();
                bytes.CopyTo(dest);
            }
        }
    }

    private int GetNameOffset()
    {
        for (int i = 0; i < Layout.PlayerNameCount; i++)
        {
            var offset = Layout.PlayerNameOffset + (i * Layout.PlayerNameSize);
            if (Data[offset] != 0)
                return offset;
        }
        return Layout.PlayerNameOffset;
    }

    private string ReadName(int offset)
    {
        var data = Data.AsSpan(offset, Layout.PlayerNameSize);
        var end = data.IndexOf((byte)0);
        if (end < 0)
            throw new InvalidDataException("The player name is not terminated.");
        return Encoding.GetString(data[..end]);
    }

    public static SaveFile Read(byte[] data)
    {
        if (data.Length < 0x130 || ReadUInt32LittleEndian(data) != Magic)
            throw new InvalidDataException("This is not a supported common save file.");
        var layout = SaveLayout.GetLayout(ReadUInt32LittleEndian(data.AsSpan(4)));
        if (ReadUInt32LittleEndian(data.AsSpan(8)) != 0x40001)
            throw new InvalidDataException("This save version is not supported.");
        var length = ReadInt32LittleEndian(data.AsSpan(0x10));
        if (length <= layout.HeaderSize || length > data.Length)
            throw new InvalidDataException("The compressed save length is invalid.");

        using var input = new MemoryStream(data, layout.HeaderSize, length - layout.HeaderSize, false);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        var raw = new byte[layout.DataSize];
        zlib.ReadExactly(raw);
        if (zlib.ReadByte() != -1)
            throw new InvalidDataException("The common save layout is not supported.");
        var result = new SaveFile((byte[])data.Clone(), raw, layout);
        _ = result.PlayerName;
        return result;
    }

    public static bool IsKnownInventoryItem(ushort id)
    {
        if (id == 0)
            return true;
        var names = GameInfo.GetStrings(GameLanguage.DefaultLanguage).itemlist;
        return id < names.Length && names[id].Length != 0;
    }

    private ReadOnlySpan<byte> OriginalSlot(int slot) => OriginalData.AsSpan(Layout.InventoryOffset + slot * Item.SIZE, Item.SIZE);

    private static bool IsEditableSlot(ReadOnlySpan<byte> slot)
    {
        var value = ReadUInt32LittleEndian(slot);
        var id = (ushort)(value & Item.ItemIdMask);
        return id == 0 ? value == 0 && slot[4] == 0 : IsKnownInventoryItem(id);
    }

    public bool CanEditInventorySlot(int slot) => !Layout.PreserveUnknownInventory || IsEditableSlot(OriginalSlot(slot));

    public bool CanEditUnknownInventoryCount(int slot) => Layout.PreserveUnknownInventory &&
        (uint)slot < (uint)Inventory.Length && IsUnknownInventoryItem(OriginalSlot(slot));

    private static bool IsUnknownInventoryItem(ReadOnlySpan<byte> slot)
    {
        var id = (ushort)(ReadUInt32LittleEndian(slot) & Item.ItemIdMask);
        return id != 0 && !IsKnownInventoryItem(id);
    }

    public void SetUnknownInventoryCount(int slot, int count)
    {
        if (!CanEditUnknownInventoryCount(slot))
            throw new ArgumentException("This slot does not support count-only editing.");
        if (!IsValidUnknownInventoryCount(count))
            throw new ArgumentOutOfRangeException(nameof(count), $"Enter a count between 1 and {MaxUnknownInventoryCount}.");
        Inventory[slot].Count = (byte)count;
    }

    private static bool IsValidUnknownInventoryCount(int count) => count is >= 1 and <= MaxUnknownInventoryCount;

    public void SetInventorySlot(int slot, ushort id, int count)
    {
        if (!CanEditInventorySlot(slot))
            throw new ArgumentException("This slot contains an unrecognized item and must be preserved.");
        if (Layout.PreserveUnknownInventory && !IsKnownInventoryItem(id))
            throw new ArgumentException("Choose an item from the catalogue.");
        Inventory[slot].Set(id, count);
    }

    private void VerifyInventoryChanges()
    {
        var start = Layout.InventoryOffset;
        for (int i = 0; i < Inventory.Length; i++)
        {
            var previous = OriginalSlot(i);
            var current = Data.AsSpan(start + i * Item.SIZE, Item.SIZE);
            if (current.SequenceEqual(previous))
                continue;
            if (CanEditUnknownInventoryCount(i) && IsValidUnknownInventoryCount(current[4]) && current[..4].SequenceEqual(previous[..4]))
                continue;
            if (!IsEditableSlot(previous) || !IsEditableSlot(current))
                throw new InvalidDataException("Unrecognized inventory slots must be preserved except for valid count-only edits.");
        }
    }

    public byte[] Write()
    {
        if (!IsEdited)
            return (byte[])Original.Clone();
        if (Layout.PreserveUnknownInventory)
            VerifyInventoryChanges();

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize, true))
            zlib.Write(Data);
        var length = checked(Layout.HeaderSize + (int)compressed.Length);
        // Keep the original file capacity when compression shrinks. The header already records the active length
        var result = new byte[Math.Max(length, Original.Length)];
        Original.AsSpan(0, Layout.HeaderSize).CopyTo(result);
        compressed.GetBuffer().AsSpan(0, (int)compressed.Length).CopyTo(result.AsSpan(Layout.HeaderSize));
        WriteInt32LittleEndian(result.AsSpan(0x10), length);
        return result;
    }
}
