using System.Buffers.Binary;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Graphics;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 804. A shadow darkens the pixel of a set bit. A clip keeps every other pixel, including the next row.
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

    // A cut at either edge keeps each set bit on its own pixel. Tight means the clip ends on the last column of the surface, so a write past it would land on the next row.
    [Fact]
    public void ALeftCutKeepsEachSetBitOnItsOwnPixel()
    {
        using EmulatedOriginalBugs emulation = new(isOn: false);
        List<string> mismatches = [];
        foreach (bool shadow in (bool[])[false, true])
        {
            foreach (bool is565 in (bool[])[false, true])
            {
                if (!shadow && is565)
                {
                    continue;
                }

                foreach (int width in (int[])[30, 31, 32, 33, 64, 70, 96])
                {
                    byte[] mask = MaskRows(width);
                    foreach (int left in (int[])[0, 1, 5, 31, 32, 33, 64])
                    {
                        foreach (bool tight in (bool[])[false, true])
                        {
                            for (int right = 0; right <= 66; right++)
                            {
                                NoteCut(mismatches, shadow: shadow, is565: is565, width: width, left: left, right: right, tight: tight, mask: mask);
                                if (mismatches.Count >= 8)
                                {
                                    Assert.Fail(string.Join('\n', values: mismatches));
                                }
                            }

                            int oneColumn = width - left - 1;
                            if (oneColumn > 66)
                            {
                                NoteCut(mismatches, shadow: shadow, is565: is565, width: width, left: left, right: oneColumn, tight: tight, mask: mask);
                            }
                        }
                    }
                }
            }
        }

        Assert.True(mismatches.Count == 0, userMessage: string.Join('\n', values: mismatches));
    }

    // Width 30 with five pixels past the right used to throw. Width 70 with ten pixels past the right used to darken four pixels on the next row.
    [Fact]
    public void ARealShadowCutShortOnTheRightDrawsTheVisiblePixels()
    {
        using EmulatedOriginalBugs emulation = new(isOn: false);
        DrawSlice(maskWidth: 30, visible: 25, surfaceWidth: 40, shadow: true);
        DrawSlice(maskWidth: 70, visible: 60, surfaceWidth: 80, shadow: true);
        DrawSlice(maskWidth: 30, visible: 25, surfaceWidth: 40, shadow: false);
        DrawSlice(maskWidth: 96, visible: 31, surfaceWidth: 80, shadow: true);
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

    private const int Wide = 160;
    private const int High = 5;
    private const int OriginX = 4;
    private const int OriginY = 1;
    private const int SpriteRows = 3;

    private static void NoteCut(List<string> mismatches, bool shadow, bool is565, int width, int left, int right, bool tight, byte[] mask)
    {
        int clipRight = OriginX + width - right;
        if (tight && clipRight <= 0)
        {
            return;
        }

        int clipLeft = tight && left == 0 ? 0 : OriginX + left;
        int pitchPixels = tight ? clipRight : Wide;
        string label = $"{(shadow ? "shadow" : "white")} {Format(is565)} width {width} left {left} right {right}{(tight ? " tight" : "")}";
        byte[] actual = Blank(pitchPixels, shadow: shadow, is565: is565, width: width);
        byte[] expected = (byte[])actual.Clone();
        Exception? actualError = null;
        try
        {
            DrawCut(actual, pitchPixels: pitchPixels, shadow: shadow, is565: is565, width: width, clipLeft: clipLeft, clipRight: clipRight, mask: mask);
        }
        catch (Exception error)
        {
            actualError = error;
        }

        if (actualError is not null)
        {
            mismatches.Add($"{label} drew {NameOf(actualError)}");
            return;
        }

        PaintCorrect(expected, pitchPixels: pitchPixels, shadow: shadow, is565: is565, width: width, clipLeft: clipLeft, clipRight: clipRight);
        for (int row = 0; row < High; row++)
        {
            for (int column = 0; column < pitchPixels; column++)
            {
                int at = (row * pitchPixels) + column;
                int seen = Pixel(actual, at: at);
                int wanted = Pixel(expected, at: at);
                if (seen != wanted)
                {
                    mismatches.Add($"{label} pixel {column} row {row} is {seen:X4}");
                    return;
                }
            }
        }
    }

    private static void DrawCut(byte[] memory, int pitchPixels, bool shadow, bool is565, int width, int clipLeft, int clipRight, byte[] mask)
    {
        SurfaceView view = new(memory, start: 0, pitch: pitchPixels * 2, clip: new Rect(clipLeft, 0, clipRight, High));
        if (!shadow)
        {
            Blit.ShowBitMask16(OriginX, y: OriginY, destination: view, data: mask, width: width, height: SpriteRows);
        }
        else if (is565)
        {
            Blit.ShowShadow565(OriginX, y: OriginY, destination: view, data: mask, width: width, height: SpriteRows);
        }
        else
        {
            Blit.ShowShadow555(OriginX, y: OriginY, destination: view, data: mask, width: width, height: SpriteRows);
        }
    }

    // Each set bit inside the clip is written at its own column. Pixels outside the clip stay as they were.
    private static void PaintCorrect(byte[] memory, int pitchPixels, bool shadow, bool is565, int width, int clipLeft, int clipRight)
    {
        int firstColumn = Math.Max(0, clipLeft - OriginX);
        int lastColumn = Math.Min(width, clipRight - OriginX);
        if (firstColumn >= lastColumn)
        {
            return;
        }

        for (int row = 0; row < SpriteRows; row++)
        {
            for (int column = firstColumn; column < lastColumn; column++)
            {
                int screen = OriginX + column;
                if (screen < 0 || screen >= pitchPixels || !SetAt(row, column: column, width: width))
                {
                    continue;
                }

                int at = (((OriginY + row) * pitchPixels) + screen) * 2;
                int pixel = shadow ? Dark(Pixel(memory, at: at / 2), is565: is565) : 0xFFFF;
                BinaryPrimitives.WriteUInt16LittleEndian(memory.AsSpan(at), value: unchecked((ushort)pixel));
            }
        }
    }

    private static void DrawSlice(int maskWidth, int visible, int surfaceWidth, bool shadow)
    {
        const int maskHeight = 2;
        const int surfaceHeight = 4;
        int origin = surfaceWidth - visible;
        DataSurface source = new(maskWidth, maskHeight, pixelFormatId: PixelFormat.Rgb565, palette: null);
        LockedSurface grabbed = source.Lock().Surface;
        for (int row = 0; row < maskHeight; row++)
        {
            for (int column = 0; column < maskWidth; column++)
            {
                grabbed.View().UInt16((row * grabbed.Pitch) + (column * 2), value: 1);
            }
        }

        BitMask image = shadow ? new Shadow(null) : new BitMask(null);
        Assert.True(image.GrabImage(grabbed, rectangle: new Rect(0, 0, maskWidth, maskHeight), grabInfo: new BitMask.GrabInfo
        {
            TransparentPixel = 0,
        }));
        Assert.Equal(maskWidth, actual: image.MaskWidth);
        Assert.Equal(maskHeight, actual: image.MaskHeight);
        Assert.Equal(0, actual: image.MaskLeft);
        DataSurface destination = new(surfaceWidth, surfaceHeight, pixelFormatId: PixelFormat.Rgb565, palette: null);
        LockedSurface locked = destination.Lock().Surface;
        Assert.Equal(0, actual: locked.ClipRectangle.Left);
        Assert.Equal(surfaceWidth, actual: locked.ClipRectangle.Right);
        Assert.Equal(surfaceHeight, actual: locked.ClipRectangle.Bottom);
        int fill = shadow ? Rgb565White : Sentinel;
        int drawn = shadow ? Dark(Rgb565White, is565: true) : 0xFFFF;
        for (int row = 0; row < surfaceHeight; row++)
        {
            for (int column = 0; column < surfaceWidth; column++)
            {
                locked.View().UInt16((row * locked.Pitch) + (column * 2), value: fill);
            }
        }

        image.ShowOpaque(origin, y: 1, lockedSurface: locked);
        for (int row = 0; row < surfaceHeight; row++)
        {
            for (int column = 0; column < surfaceWidth; column++)
            {
                bool inside = row >= 1 && row < 1 + maskHeight && column >= origin && column < surfaceWidth;
                int expected = inside ? drawn : fill;
                Assert.Equal(expected, actual: locked.View().UInt16((row * locked.Pitch) + (column * 2)));
            }
        }
    }

    private static byte[] Blank(int pitchPixels, bool shadow, bool is565, int width)
    {
        byte[] memory = new byte[pitchPixels * 2 * High];
        for (int i = 0; i < memory.Length; i += 2)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(memory.AsSpan(i), value: Sentinel);
        }

        if (!shadow)
        {
            return memory;
        }

        int white = is565 ? Rgb565White : Rgb555White;
        for (int row = 0; row < SpriteRows; row++)
        {
            for (int column = 0; column < width; column++)
            {
                int screen = OriginX + column;
                if ((uint)screen >= (uint)pitchPixels)
                {
                    continue;
                }

                int at = (((OriginY + row) * pitchPixels) + screen) * 2;
                BinaryPrimitives.WriteUInt16LittleEndian(memory.AsSpan(at), value: unchecked((ushort)white));
            }
        }

        return memory;
    }

    private static bool SetAt(int row, int column, int width)
    {
        uint bits = MaskWord(row, word: column >> 5, width: width);
        return (bits & (0x8000_0000u >> (column & 0b1_1111))) != 0;
    }

    private static byte[] MaskRows(int width)
    {
        int words = (width + 31) >> 5;
        byte[] data = new byte[words * 4 * SpriteRows];
        for (int row = 0; row < SpriteRows; row++)
        {
            for (int word = 0; word < words; word++)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(((row * words) + word) * 4), value: MaskWord(row, word: word, width: width));
            }
        }

        return data;
    }

    // Distinct bits in each word of each row, so a borrowed word lands on the wrong pixels.
    private static uint MaskWord(int row, int word, int width)
    {
        int words = (width + 31) >> 5;
        if ((uint)word >= (uint)words)
        {
            return 0;
        }

        uint bits = 0;
        int start = word << 5;
        for (int lane = 0; lane < 32; lane++)
        {
            int column = start + lane;
            if (column < width && (lane == row * 3 || lane == 31 - row || lane == 10 + row + (word * 4)))
            {
                bits |= 0x8000_0000u >> lane;
            }
        }

        return bits;
    }

    private static string NameOf(Exception? error) => error is null ? "drew" : error.GetType().Name;
}
