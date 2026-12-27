using System.Buffers.Binary;
using Aow.Engine.Collections;
using Aow.Formats.Tree;

namespace Aow.Game.Tests;

// The stored bit lists are a set of indices. These facts pin the reads and writes the callers live
// from, and the image the save writes.
public sealed class FlagIndexSetTests
{
    [Fact]
    public void AReadPastTheEndReturnsTheLowBitOfTheDefault()
    {
        FlagIndexSet marks = new();
        Assert.False(marks.Read(-1));
        Assert.False(marks.Read(0));
        marks.LoadImage(new BitListImage(Default: 2, Count: 1, Bits: [0x00]), raiseCountToCapacity: false);
        Assert.False(marks.Read(-1));
        Assert.False(marks.Read(4));
        marks.LoadImage(new BitListImage(Default: 1, Count: 1, Bits: [0x00]), raiseCountToCapacity: false);
        Assert.True(marks.Read(-1));
        Assert.True(marks.Read(4));
        Assert.False(marks.Read(0));
    }

    [Fact]
    public void AWritePastTheEndGrowsAndFillsTheGapFromTheDefaultByte()
    {
        FlagIndexSet marks = new();
        marks.Write(2, marked: true);
        Assert.Equal(3, marks.Count);
        Assert.Equal([2], marks.Marked);
        ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(() => marks.Write(-1, marked: true));
        Assert.Equal("List index out of bounds (-1)", error.Message);
        Assert.Equal(3, marks.Count);

        marks.LoadImage(new BitListImage(Default: 1, Count: 0, Bits: []));
        marks.Write(2, marked: false);
        Assert.Equal(3, marks.Count);
        Assert.Equal([0, 1], marks.Marked);
    }

    [Fact]
    public void ClearDropsTheMarksAndKeepsTheDefault()
    {
        FlagIndexSet marks = new();
        marks.LoadImage(new BitListImage(Default: 3, Count: 2, Bits: [0x02]), raiseCountToCapacity: false);
        marks.Clear();
        Assert.Equal(0, marks.Count);
        Assert.Empty(marks.Marked);
        Assert.Equal(3, marks.Default);
        Assert.True(marks.Read(0));
    }

    [Fact]
    public void TheSaveImageIsTheStoredDefaultCountAndMarks()
    {
        FlagIndexSet marks = new();
        marks.Write(0, marked: true);
        marks.Write(2, marked: true);
        marks.Write(12, marked: true);
        BitListImage image = marks.SaveImage();
        Assert.Equal(0, image.Default);
        Assert.Equal(13, image.Count);
        Assert.Equal([0x05, 0x10], image.Bits);

        marks.LoadImage(new BitListImage(Default: 2, Count: 32, Bits: [0x05, 0x10, 0x00, 0x80]));
        Assert.Equal([2, 32, 0, 0, 0, 0x05, 0x10, 0x00, 0x80], ImageBytes(marks));
        Assert.True(marks.Read(31));
        Assert.False(marks.Read(30));
    }

    [Fact]
    public void AnEmulatedLoadRaisesTheCountAndTakesTheBytesPastTheStoredBits()
    {
        FlagIndexSet marks = new();
        marks.LoadImage(new BitListImage(Default: 0, Count: 2, Bits: [0x02], ReadPast: new byte[] { 0x03, 0x00, 0x1F }), raiseCountToCapacity: true);
        Assert.Equal(32, marks.Count);
        Assert.Equal([1, 8, 9, 24, 25, 26, 27, 28], marks.Marked);

        marks.LoadImage(new BitListImage(Default: 0, Count: 2, Bits: [0x02], ReadPast: new byte[] { 0x03, 0x00, 0x1F }), raiseCountToCapacity: false);
        Assert.Equal(2, marks.Count);
        Assert.Equal([1], marks.Marked);
        Assert.False(marks.Read(8));
    }

    private static byte[] ImageBytes(FlagIndexSet marks)
    {
        BitListImage image = marks.SaveImage();
        byte[] bytes = new byte[5 + image.Bits.Length];
        bytes[0] = image.Default;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(start: 1), value: image.Count);
        image.Bits.CopyTo(bytes.AsSpan(start: 5));
        return bytes;
    }
}
