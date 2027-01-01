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

    // Issue 804, second fault. A left cut inside a mask word skipped the next word of a shadow.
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

                foreach (int width in (int[])[31, 32, 33, 64, 70, 96])
                {
                    for (int cut = 0; cut <= 66; cut++)
                    {
                        foreach (bool rightCut in (bool[])[false, true])
                        {
                            NoteLeft(mismatches, shadow: shadow, is565: is565, width: width, cut: cut, rightCut: rightCut);
                            if (mismatches.Count >= 8)
                            {
                                Assert.Fail(string.Join('\n', values: mismatches));
                            }
                        }
                    }
                }
            }
        }

        Assert.True(mismatches.Count == 0, userMessage: string.Join('\n', values: mismatches));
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

    private static void NoteLeft(List<string> mismatches, bool shadow, bool is565, int width, int cut, bool rightCut)
    {
        string label = $"{(shadow ? "shadow" : "white")} {Format(is565)} width {width} cut {cut}{(rightCut ? " right" : "")}";
        byte[] mask = MaskRows(width);
        byte[] actual = Blank(shadow, is565: is565, width: width);
        byte[] expected = (byte[])actual.Clone();
        Exception? actualError = null;
        Exception? expectedError = null;
        try
        {
            DrawLeft(actual, shadow: shadow, is565: is565, width: width, cut: cut, rightCut: rightCut, mask: mask);
        }
        catch (Exception error)
        {
            actualError = error;
        }

        try
        {
            PaintCorrect(expected, shadow: shadow, is565: is565, width: width, cut: cut, rightCut: rightCut);
        }
        catch (Exception error)
        {
            expectedError = error;
        }

        if (actualError is not null || expectedError is not null)
        {
            if (actualError is AccessViolationException && expectedError is AccessViolationException)
            {
                return;
            }

            mismatches.Add($"{label} drew {NameOf(actualError)} and the reference {NameOf(expectedError)}");
            return;
        }

        for (int row = 0; row < High; row++)
        {
            for (int column = 0; column < Wide; column++)
            {
                int at = (row * Wide) + column;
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

    private static void DrawLeft(byte[] memory, bool shadow, bool is565, int width, int cut, bool rightCut, byte[] mask)
    {
        SurfaceView view = new(memory, start: 0, pitch: Wide * 2, clip: ClipOf(cut, width: width, rightCut: rightCut));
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

    // The pixels a corrected mask writes. Each set bit of a row stays on that row.
    private static void PaintCorrect(byte[] memory, bool shadow, bool is565, int width, int cut, bool rightCut)
    {
        int clipLeft = OriginX + cut;
        int clipRight = rightCut ? OriginX + width - 10 : Wide;
        int x = OriginX;
        int y = OriginY;
        if (x + width < clipLeft || x >= clipRight || clipRight <= clipLeft || y + SpriteRows < 0 || y >= High)
        {
            return;
        }

        int words = (width + 31) >> 5;
        int limit = width * 2;
        int left = 0;
        int skip = 0;
        int drawX = x;
        bool clipped = x < clipLeft || x + width > clipRight;
        if (clipped)
        {
            int edge = Math.Max(0, clipLeft - x);
            left = edge & 0b1_1111;
            skip = edge >> 5;
            if (skip != 0)
            {
                words -= skip;
                limit -= skip * 64;
                drawX += skip * 32;
            }

            int right = drawX + width - (skip * 32) - clipRight;
            if (right >= 0)
            {
                limit -= right * 2;
                words -= (right >> 5) + 1;
            }
        }

        if (clipped && words == 0 && left == 0)
        {
            throw new AccessViolationException("Original clipped mask loop underflows its word count");
        }

        int pitch = Wide * 2;
        for (int row = 0; row < SpriteRows; row++)
        {
            int wordIndex = skip;
            int offset = left * 2;
            int remaining = words;
            uint bits = MaskWord(row, word: wordIndex, width: width);
            if (left != 0)
            {
                bits <<= left;
            }

            wordIndex++;
            bool partial = clipped && left != 0 && remaining == 0;
            if (!partial)
            {
                int next = 64;
                do
                {
                    Consume(memory, shadow: shadow, is565: is565, row: y + row, drawX: drawX, pitch: pitch, offset: ref offset, bits: ref bits, limit: int.MaxValue, checkLimit: false);
                    remaining--;
                    if (!clipped && remaining == 0)
                    {
                        break;
                    }

                    offset = next;
                    next += 64;
                    if (remaining == 0)
                    {
                        break;
                    }

                    bits = MaskWord(row, word: wordIndex, width: width);
                    wordIndex++;
                }
                while (true);

                if (!clipped || limit <= offset)
                {
                    continue;
                }

                bits = MaskWord(row, word: wordIndex, width: width);
            }

            Consume(memory, shadow: shadow, is565: is565, row: y + row, drawX: drawX, pitch: pitch, offset: ref offset, bits: ref bits, limit: limit, checkLimit: true);
        }
    }

    private static void Consume(byte[] memory, bool shadow, bool is565, int row, int drawX, int pitch, ref int offset, ref uint bits, int limit, bool checkLimit)
    {
        while (true)
        {
            bool set = (bits & 0x8000_0000u) != 0;
            bits <<= 1;
            if (set)
            {
                int at = (row * pitch) + (drawX * 2) + offset;
                int pixel = shadow ? Dark(Pixel(memory, at: at / 2), is565: is565) : 0xFFFF;
                BinaryPrimitives.WriteUInt16LittleEndian(memory.AsSpan(at), value: unchecked((ushort)pixel));
            }

            offset += 2;
            if (bits == 0 || (checkLimit && limit <= offset))
            {
                break;
            }
        }
    }

    private static Rect ClipOf(int cut, int width, bool rightCut)
    {
        int clipRight = rightCut ? OriginX + width - 10 : Wide;
        return new Rect(OriginX + cut, 0, clipRight, High);
    }

    private static byte[] Blank(bool shadow, bool is565, int width)
    {
        byte[] memory = new byte[Wide * 2 * High];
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
                int at = (((OriginY + row) * Wide) + OriginX + column) * 2;
                BinaryPrimitives.WriteUInt16LittleEndian(memory.AsSpan(at), value: unchecked((ushort)white));
            }
        }

        return memory;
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
