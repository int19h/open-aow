using System.Buffers.Binary;
using Aow.Graphics;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 804. A shadow darkens the pixel of a set bit. The pair whose second bit is clear wrote two pixels further on.
/// </summary>
[Collection("Engine")]
public sealed class ShadowEdge804Tests
{
    private const int Sentinel = 0x0001;
    private const int Rgb555White = 0x7FFF;
    private const int Rgb565White = 0xFFFF;
    private const int Rgb555Half = 0x3DEF;
    private const int Rgb555Quarter = 0x739C;
    private const int Rgb565Half = 0x7BEF;
    private const int Rgb565Quarter = 0xE79C;
    private const int Pixels = 64;
    private const int Pitch = Pixels * 2;
    private const int Rows = 3;

    [Fact]
    public void ASetBitDarkensItsOwnPixel()
    {
        using EmulatedOriginalBugs emulation = new(isOn: false);
        List<string> mismatches = [];
        foreach (bool is565 in (bool[])[false, true])
        {
            for (int pattern = 0; pattern < 8; pattern++)
            {
                foreach (int start in (int[])[0, 1, 29, 30])
                {
                    int[] set = [.. Enumerable.Range(0, count: 3).Where(bit => (pattern & (4 >> bit)) != 0).Select(bit => start + bit)];
                    Note(mismatches, label: $"{Format(is565)} pattern {pattern:X} at {start}", is565: is565, origin: 2, width: start + 3, clipRight: Pixels, set: set);
                }
            }

            // The right edge leaves the last three bits of the second mask word to the one-bit tail.
            Note(mismatches, label: $"{Format(is565)} clipped tail", is565: is565, origin: 2, width: 40, clipRight: 38, set: [32, 34]);
        }

        Assert.True(mismatches.Count == 0, userMessage: string.Join('\n', values: mismatches));
    }

    [Fact]
    public void TheEmulatedPairWritesPastTheSetBit()
    {
        using EmulatedOriginalBugs emulation = new(isOn: true);
        byte[] memory = Draw(is565: false, origin: 2, width: 3, clipRight: Pixels, set: [0, 2]);
        Assert.Equal(Rgb555White, actual: Pixel(memory, at: Pixels + 2));
        Assert.Equal(Rgb555White, actual: Pixel(memory, at: Pixels + 3));
        Assert.Equal(Dark(Dark(Rgb555White, is565: false), is565: false), actual: Pixel(memory, at: Pixels + 4));
        Assert.Equal(Sentinel, actual: Pixel(memory, at: Pixels + 1));
        Assert.Equal(Sentinel, actual: Pixel(memory, at: Pixels + 5));

        memory = Draw(is565: true, origin: 2, width: 40, clipRight: 38, set: [32]);
        Assert.Equal(Rgb565White, actual: Pixel(memory, at: Pixels + 34));
        Assert.Equal(Dark(Rgb565White, is565: true), actual: Pixel(memory, at: Pixels + 35));
    }

    [Fact]
    public void TheEmulatedShadowKeepsTheBytesOfTheOriginal()
    {
        using EmulatedOriginalBugs emulation = new(isOn: true);
        Assert.Equal("ShowShadow555 440 42D54B7D", actual: BlitterTests.MaskResultOf("ShowShadow555"));
        Assert.Equal("ShowShadow565 440 235901A7", actual: BlitterTests.MaskResultOf("ShowShadow565"));
    }

    private static void Note(List<string> mismatches, string label, bool is565, int origin, int width, int clipRight, ReadOnlySpan<int> set)
    {
        int white = is565 ? Rgb565White : Rgb555White;
        int dark = Dark(white, is565: is565);
        byte[] memory = Draw(is565, origin: origin, width: width, clipRight: clipRight, set: set);
        for (int row = 0; row < Rows; row++)
        {
            for (int screen = 0; screen < Pixels; screen++)
            {
                int mask = screen - origin;
                bool insideSprite = mask >= 0 && mask < width;
                bool insideClip = screen >= 0 && screen < clipRight && row == 1;
                int expected = insideSprite && row == 1 ? white : Sentinel;
                if (insideSprite && insideClip && Contains(set, sought: mask))
                {
                    expected = dark;
                }

                int actual = Pixel(memory, at: (row * Pixels) + screen);
                if (actual != expected)
                {
                    mismatches.Add($"{label} pixel {screen} row {row} is {actual:X4}");
                    return;
                }
            }
        }
    }

    private static byte[] Draw(bool is565, int origin, int width, int clipRight, ReadOnlySpan<int> set)
    {
        byte[] memory = new byte[Pitch * Rows];
        int white = is565 ? Rgb565White : Rgb555White;
        for (int i = 0; i < memory.Length; i += 2)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(memory.AsSpan(i), value: Sentinel);
        }

        for (int screen = origin; screen < origin + width; screen++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(memory.AsSpan(Pitch + (screen * 2)), value: unchecked((ushort)white));
        }

        byte[] mask = MaskBits(width, setAt: set);
        SurfaceView view = new(memory, start: 0, pitch: Pitch, clip: new Rect(0, 0, clipRight, Rows));
        if (is565)
        {
            Blit.ShowShadow565(origin, y: 1, destination: view, data: mask, width: width, height: 1);
        }
        else
        {
            Blit.ShowShadow555(origin, y: 1, destination: view, data: mask, width: width, height: 1);
        }

        return memory;
    }

    private static byte[] MaskBits(int width, ReadOnlySpan<int> setAt)
    {
        int words = (width + 31) >> 5;
        byte[] data = new byte[words * 4];
        foreach (int pixel in setAt)
        {
            int at = (pixel >> 5) * 4;
            uint bits = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(at));
            bits |= 0x8000_0000u >> (pixel & 31);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(at), value: bits);
        }

        return data;
    }

    private static int Dark(int pixel, bool is565)
    {
        int half = is565 ? Rgb565Half : Rgb555Half;
        int quarter = is565 ? Rgb565Quarter : Rgb555Quarter;
        return ((pixel >> 1) & half) + ((pixel & quarter) >> 2);
    }

    private static int Pixel(byte[] memory, int at) => BinaryPrimitives.ReadUInt16LittleEndian(memory.AsSpan(at * 2));

    private static bool Contains(ReadOnlySpan<int> values, int sought)
    {
        foreach (int value in values)
        {
            if (value == sought)
            {
                return true;
            }
        }

        return false;
    }

    private static string Format(bool is565) => is565 ? "565" : "555";
}
