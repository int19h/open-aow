using System.Buffers.Binary;
using Aow.Graphics;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 799. A dialog darkens what is below it, and beside a side panel it has only one column to darken. The original
/// leaves such a narrow row as it is.
/// </summary>
[Collection("Engine")]
public sealed class NarrowBlend799Tests
{
    private const int Rows = 3, Pitch = 32;

    [Fact]
    public void ABlendDrawsEveryPixelOfANarrowRow()
    {
        foreach (bool emulate in (bool[])[false, true])
        {
            using EmulatedOriginalBugs emulation = new(isOn: emulate);
            foreach (int head in (int[])[0, 1])
            {
                for (int width = 1; width <= 6; width++)
                {
                    // The original draws an unaligned first pixel, and then the rest only when it has a pair.
                    int drawn = emulate && width - head < 2 ? head : width;
                    int[] expected = [.. Enumerable.Range(0, count: Pitch / 2).Select(x => x >= head && x < head + drawn ? 0x7F_FF : 0)];
                    byte[] source = new byte[Rows * Pitch], destination = new byte[Rows * Pitch], table = new byte[1_024];
                    Array.Fill(source, value: (byte)0xFF);
                    Array.Fill(table, value: (byte)0x1F);
                    Blit.BlendSurface555(new(source, start: 0, Pitch), destinationView: new(destination, start: head * 2, Pitch), width, height: Rows, table);
                    int[] firstRow = [.. Enumerable.Range(0, count: Pitch / 2).Select(x => (int)BinaryPrimitives.ReadUInt16LittleEndian(destination.AsSpan(x * 2)))];
                    Assert.Equal(expected, actual: firstRow);
                }
            }
        }
    }

    // The hash from the pointer implementation of the original loop.
    [Fact]
    public void TheEmulatedBlendKeepsTheBytesOfTheOriginal()
    {
        using EmulatedOriginalBugs emulation = new(isOn: true);
        Assert.Equal("BlendSurface555 680 CAFFAE49", actual: BlitterTests.ResultOf("BlendSurface555"));
    }
}
