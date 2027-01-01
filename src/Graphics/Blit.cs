using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Aow.Rtl.Host;

namespace Aow.Graphics;

public static partial class Blit
{
    // The low five bits of a 555 or 565 pixel. Blue lives there, and a channel shifted down to those bits uses the same mask.
    private const int FiveBitChannel = 0b1_1111;

    // Bits 5 to 14, the red and green of a 555 pixel. To565 shifts them left by one.
    private const int Rgb555RedGreen = 0b0111_1111_1110_0000;

    // Bits 6 to 15, the red and the upper green of a 565 pixel. To555 shifts them right by one.
    // RemapRle keeps these bits after it shifts a 555 pixel left.
    private const int Rgb565RedAndUpperGreen = 0b1111_1111_1100_0000;

    // Bits 5 to 15. RemapRle keeps them after it shifts a 565 pixel right.
    private const int Rgb565RedGreenShiftedRight = 0b1111_1111_1110_0000;

    // Half blend. The low bit of red and of green stays clear, so a channel sum cannot carry into the next channel.
    private const int Rgb555Half = 0b0111_1011_1101_1111;
    private const int Rgb565Half = 0b1111_0111_1101_1111;

    private const int Rgb555Red = 0b0111_1100_0000_0000;
    private const int Rgb555Green = 0b0000_0011_1110_0000;
    private const int Rgb565Red = 0b1111_1000_0000_0000;
    private const int Rgb565Green = 0b0000_0111_1110_0000;

    // The fourth pixel of an aligned 565 group. Its low green bit stays clear.
    private const int Rgb565GreenWithoutLowBit = 0b0000_0111_1100_0000;

    private const int Rgb555DarkHalf = 0b0011_1101_1110_1111;
    private const int Rgb565DarkHalf = 0b0111_1011_1110_1111;
    private const int Rgb555DarkQuarter = 0b0111_0011_1001_1100;
    private const int Rgb565DarkQuarter = 0b1110_0111_1001_1100;
    private const uint Rgb555DarkHalfPair = 0b0011_1101_1110_1111_0011_1101_1110_1111;
    private const uint Rgb565DarkHalfPair = 0b0111_1011_1110_1111_0111_1011_1110_1111;
    private const uint Rgb555DarkQuarterPair = 0b0111_0011_1001_1100_0111_0011_1001_1100;
    private const uint Rgb565DarkQuarterPair = 0b1110_0111_1001_1100_1110_0111_1001_1100;

    // The high bit of a mask dword. The mask loop shifts it out and tests it.
    private const uint MaskHighBit = 0b1000_0000_0000_0000_0000_0000_0000_0000;

    internal static ushort UInt16(ReadOnlySpan<byte> source, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(offset, length: 2));

    internal static uint Dword(ReadOnlySpan<byte> source, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(offset, length: 4));

    internal static void UInt16(Span<byte> destination, int offset, int value) => BinaryPrimitives.WriteUInt16LittleEndian(destination.Slice(offset, length: 2), value: unchecked((ushort)value));

    internal static void Dword(Span<byte> destination, int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(offset, length: 4), value);

    private static Span<ushort> Words(Span<byte> row) => MemoryMarshal.Cast<byte, ushort>(row);

    private static Span<uint> Dwords(Span<byte> row) => MemoryMarshal.Cast<byte, uint>(row);

    public static void BlitRectangle(SurfaceView sourceView, SurfaceView destinationView, int width, int height) => RegisterBlitRectangle(sourceView, destinationView, width, height);

    // Whether a row copy of `count` bytes writes what the original's forward loop writes: both
    // rows lie inside their blocks and the destination does not start inside the source row after
    // its first byte. A destination in another block, or at or before the source, receives every
    // source byte before the loop writes over it. `shared` and `shift` describe the two
    // blocks: whether they overlap and where the destination block starts in the source block.
    private static bool Plain(SurfaceView sourceView, int sourceIndex, SurfaceView destinationView, int destinationIndex, int count, bool shared, int shift)
    {
        if (sourceIndex < 0 || destinationIndex < 0 || sourceIndex > sourceView.Memory.Length - count || destinationIndex > destinationView.Memory.Length - count)
        {
            return false;
        }

        int at = destinationIndex + shift;
        return !shared || at <= sourceIndex || at >= sourceIndex + count;
    }

    // The assembler aligns the source to 4 with single bytes, copies pairs of dwords, a dword and
    // the remaining bytes. When the head and the tail exceed the width the dword count wraps around
    // and the loop runs off the block, so the original's order is kept for that case, for a row
    // that leaves its block and for a destination that starts inside the source row ahead of it.
    public static void RegisterBlitRectangle(SurfaceView sourceView, SurfaceView destinationView, int width, int height)
    {
        if (width == 0 || height == 0)
        {
            return;
        }

        int head = (-sourceView.Start) & 0b11, tail = (sourceView.Start + width) & 0b11;
        bool whole = width - tail - head >= 0;
        uint words = unchecked((uint)(width - tail - head)) >> 2;
        bool shared = sourceView.Memory.Overlaps(destinationView.Memory, elementOffset: out int shift);
        for (int y = 0; y < height; y++)
        {
            int sourceIndex = sourceView.RowIndex(y), destinationIndex = destinationView.RowIndex(y);
            if (whole && Plain(sourceView, sourceIndex, destinationView: destinationView, destinationIndex, count: width, shared, shift))
            {
                sourceView.Memory.Slice(sourceIndex, length: width).CopyTo(destinationView.Memory.Slice(destinationIndex, length: width));
            }
            else
            {
                RegisterRow(sourceView.Memory, sourceIndex, destination: destinationView.Memory, destinationIndex, head, words, tail);
            }
        }
    }

    private static void RegisterRow(Span<byte> source, int sourceIndex, Span<byte> destination, int destinationIndex, int head, uint words, int tail)
    {
        int offset = 0;
        for (int i = 0; i < head; i++)
        {
            byte value = source[sourceIndex + offset];
            destination[destinationIndex + offset++] = value;
        }
        for (uint i = 0; i < (words >> 1); i++)
        {
            uint first = Dword(source, offset: sourceIndex + offset), second = Dword(source, offset: sourceIndex + offset + 4);
            Dword(destination, offset: destinationIndex + offset, value: first);
            Dword(destination, offset: destinationIndex + offset + 4, value: second);
            offset += 8;
        }
        if ((words & 1) != 0)
        {
            Dword(value: Dword(source, offset: sourceIndex + offset), destination: destination, offset: destinationIndex + offset);
            offset += 4;
        }
        for (int i = 0; i < tail; i++)
        {
            byte value = source[sourceIndex + offset];
            destination[destinationIndex + offset++] = value;
        }
    }

    // `rep movsd` with the bytes before and after: a row shorter than 4 bytes is copied byte by
    // byte, a longer one as the bytes that align its end, the dwords and the tail bytes. A
    // negative width copies nothing.
    public static void RepMovsdBlitRectangle(SurfaceView sourceView, SurfaceView destinationView, int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        int tail = width < 4 ? width : (sourceView.Start + width) & 0b11;
        int head = width < 4 ? 0 : (width - tail) & 0b11;
        int words = width < 4 ? 0 : (width - tail) >> 2;
        bool shared = sourceView.Memory.Overlaps(destinationView.Memory, elementOffset: out int shift);
        for (int y = 0; y < height; y++)
        {
            int sourceIndex = sourceView.RowIndex(y), destinationIndex = destinationView.RowIndex(y);
            if (Plain(sourceView, sourceIndex, destinationView: destinationView, destinationIndex, count: width, shared, shift))
            {
                sourceView.Memory.Slice(sourceIndex, length: width).CopyTo(destinationView.Memory.Slice(destinationIndex, length: width));
            }
            else
            {
                int offset = 0;
                for (int i = 0; i < head; i++)
                {
                    byte value = sourceView.Memory[sourceIndex + offset];
                    destinationView.Memory[destinationIndex + offset++] = value;
                }
                for (int i = 0; i < words; i++)
                {
                    Dword(value: Dword(sourceView.Memory, offset: sourceIndex + offset), destination: destinationView.Memory, offset: destinationIndex + offset);
                    offset += 4;
                }
                for (int i = 0; i < tail; i++)
                {
                    byte value = sourceView.Memory[sourceIndex + offset];
                    destinationView.Memory[destinationIndex + offset++] = value;
                }
            }
        }
    }

    public static void BlitColorKey16(SurfaceView sourceView, SurfaceView destinationView, int width, int height, int key)
    {
        for (int y = 0; y < height; y++)
        {
            Span<ushort> source = Words(sourceView.Row(y, count: width * 2));
            Span<ushort> destination = Words(destinationView.Row(y, count: width * 2));
            for (int x = 0; x < width; x++)
            {
                int pixel = source[x];
                if (pixel != key)
                {
                    destination[x] = (ushort)pixel;
                }
            }
        }
    }

    internal static int Half(int sourcePixel, int destinationPixel, bool isRgb565, bool high = false)
    {
        int mask = isRgb565 ? Rgb565Half : Rgb555Half;
        if (high)
        {
            mask &= ~1;
        }

        return ((sourcePixel & mask) + (destinationPixel & mask)) >> 1;
    }

    private static void Transparent(SurfaceView sourceView, SurfaceView destinationView, int width, int height, bool isRgb565)
    {
        int paired = ((sourceView.Start | destinationView.Start) & 0b11) == 0 ? width & ~0b11 : 0;
        for (int y = 0; y < height; y++)
        {
            Span<ushort> source = Words(sourceView.Row(y, count: width * 2));
            Span<ushort> destination = Words(destinationView.Row(y, count: width * 2));
            for (int x = 0; x < width; x++)
            {
                destination[x] = (ushort)Half(source[x], destinationPixel: destination[x], isRgb565, high: x < paired && (x & 1) != 0);
            }
        }
    }

    public static void BlitTransparent555(SurfaceView sourceView, SurfaceView destinationView, int width, int height) => Transparent(sourceView, destinationView: destinationView, width, height, isRgb565: false);

    public static void BlitTransparent565(SurfaceView sourceView, SurfaceView destinationView, int width, int height) => Transparent(sourceView, destinationView: destinationView, width, height, isRgb565: true);

    public static void FillInteger(Span<byte> destination, int count, int value)
    {
        for (uint integerIndex = 0; integerIndex < unchecked((uint)count); integerIndex++)
        {
            if (integerIndex >= (uint)(destination.Length / 4))
            {
                throw new AccessViolationException("FillInt crossed the buffer");
            }

            BinaryPrimitives.WriteInt32LittleEndian(destination.Slice((int)integerIndex * 4, length: 4), value);
        }
    }

    public static void FillWord(Span<byte> destination, int count, int value)
    {
        uint pair = unchecked(((uint)value << 16) + (uint)value), pairs = (uint)count >> 1;
        for (uint pairIndex = 0; pairIndex < pairs; pairIndex++)
        {
            if (pairIndex >= (uint)(destination.Length / 4))
            {
                throw new AccessViolationException("FillWord crossed the buffer");
            }

            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice((int)pairIndex * 4, length: 4), value: pair);
        }
        if ((count & 1) != 0)
        {
            int offset = checked((int)pairs * 4);
            if (offset > destination.Length - 2)
            {
                throw new AccessViolationException("FillWord crossed the buffer");
            }

            BinaryPrimitives.WriteUInt16LittleEndian(destination.Slice(offset, length: 2), value: (ushort)pair);
        }
    }

    public static void FillTripleByte(Span<byte> destination, int count, int value)
    {
        int offset = 0;
        do
        {
            if (offset > destination.Length - 2)
            {
                throw new AccessViolationException("FillTrippleByte crossed the buffer");
            }

            BinaryPrimitives.WriteUInt16LittleEndian(destination.Slice(offset, length: 2), value: (ushort)value);
            if (offset + 2 >= destination.Length)
            {
                throw new AccessViolationException("FillTrippleByte crossed the buffer");
            }

            destination[offset + 2] = (byte)(value >> 16);
            offset += 3;
        } while (--count != 0);
    }

    // The aligned remappers read and write four pixels at a time and run past a row shorter than
    // four pixels. The port raises there.
    private static void CheckShortRows(SurfaceView sourceView, SurfaceView destinationView, int width, int height)
    {
        if (width is > 0 and < 4 && height > 0 && ((sourceView.Start | destinationView.Start) & 0b11) == 0)
        {
            throw new AccessViolationException("Original aligned remapper overruns short rows");
        }
    }

    public static void RemapSurface16To16(SurfaceView sourceView, SurfaceView destinationView, ReadOnlySpan<byte> table, int width, int height)
    {
        CheckShortRows(sourceView, destinationView: destinationView, width, height);
        ReadOnlySpan<ushort> map = MemoryMarshal.Cast<byte, ushort>(table);
        for (int y = 0; y < height; y++)
        {
            Span<ushort> source = Words(sourceView.Row(y, count: width * 2));
            Span<ushort> destination = Words(destinationView.Row(y, count: width * 2));
            for (int x = 0; x < width; x++)
            {
                destination[x] = map[source[x]];
            }
        }
    }

    public static void RemapSurface16To08(SurfaceView sourceView, SurfaceView destinationView, ReadOnlySpan<byte> table, int width, int height)
    {
        CheckShortRows(sourceView, destinationView: destinationView, width, height);
        for (int y = 0; y < height; y++)
        {
            Span<ushort> source = Words(sourceView.Row(y, count: width * 2));
            Span<byte> destination = destinationView.Row(y, count: width);
            for (int x = 0; x < width; x++)
            {
                destination[x] = table[source[x]];
            }
        }
    }

    public static void RemapSurface16To32(SurfaceView sourceView, SurfaceView destinationView, ReadOnlySpan<byte> table, int width, int height)
    {
        CheckShortRows(sourceView, destinationView: destinationView, width, height);
        ReadOnlySpan<uint> map = MemoryMarshal.Cast<byte, uint>(table);
        for (int y = 0; y < height; y++)
        {
            Span<ushort> source = Words(sourceView.Row(y, count: width * 2));
            Span<uint> destination = Dwords(destinationView.Row(y, count: width * 4));
            for (int x = 0; x < width; x++)
            {
                destination[x] = map[source[x]];
            }
        }
    }

    internal static int To565(int pixel) => ((pixel & Rgb555RedGreen) << 1) + (pixel & FiveBitChannel);

    internal static int To555(int pixel) => ((pixel & Rgb565RedAndUpperGreen) >> 1) + (pixel & FiveBitChannel);

    // In place (TImage16.RemapToPixelFormat passes one buffer as both) each pixel is read before
    // it is written, as in the original.
    public static void RemapSurface555To565(SurfaceView sourceView, SurfaceView destinationView, int width, int height)
    {
        for (int y = 0; y < height; y++)
        {
            Span<ushort> source = Words(sourceView.Row(y, count: width * 2));
            Span<ushort> destination = Words(destinationView.Row(y, count: width * 2));
            for (int x = 0; x < width; x++)
            {
                destination[x] = (ushort)To565(source[x]);
            }
        }
    }

    public static void RemapSurface565To555(SurfaceView sourceView, SurfaceView destinationView, int width, int height)
    {
        for (int y = 0; y < height; y++)
        {
            Span<ushort> source = Words(sourceView.Row(y, count: width * 2));
            Span<ushort> destination = Words(destinationView.Row(y, count: width * 2));
            for (int x = 0; x < width; x++)
            {
                destination[x] = (ushort)To555(source[x]);
            }
        }
    }

    public static void RemapSurface555To32(SurfaceView sourceView, SurfaceView destinationView, int width, int height)
    {
        CheckShortRows(sourceView, destinationView: destinationView, width, height);
        int paired = ((sourceView.Start | destinationView.Start) & 0b11) == 0 ? width & ~0b11 : 0;
        for (int y = 0; y < height; y++)
        {
            Span<ushort> source = Words(sourceView.Row(y, count: width * 2));
            Span<uint> destination = Dwords(destinationView.Row(y, count: width * 4));
            for (int x = 0; x < width; x++)
            {
                int pixel = source[x];
                destination[x] = (uint)((x < paired ? (pixel & Rgb555Red) << 9 : 0) + ((pixel & Rgb555Green) << 6) + ((pixel & FiveBitChannel) << 3));
            }
        }
    }

    public static void RemapSurface565To32(SurfaceView sourceView, SurfaceView destinationView, int width, int height)
    {
        CheckShortRows(sourceView, destinationView: destinationView, width, height);
        bool paired = ((sourceView.Start | destinationView.Start) & 0b11) == 0;
        for (int y = 0; y < height; y++)
        {
            Span<ushort> source = Words(sourceView.Row(y, count: width * 2));
            Span<uint> destination = Dwords(destinationView.Row(y, count: width * 4));
            for (int x = 0; x < width; x++)
            {
                int pixel = source[x];
                destination[x] = (uint)(((pixel & Rgb565Red) << 8) + ((pixel & (paired && x < (width & ~0b11) && (x & 0b11) == 3 ? Rgb565GreenWithoutLowBit : Rgb565Green)) << 5) + ((pixel & FiveBitChannel) << 3));
            }
        }
    }

    internal static int BlendPixel(int sourcePixel, int destinationPixel, ReadOnlySpan<byte> table, bool isRgb565)
    {
        int greenShift = isRgb565 ? 6 : 5, redShift = isRgb565 ? 11 : 10;
        return table[((sourcePixel & FiveBitChannel) << 5) + (destinationPixel & FiveBitChannel)] + (table[(((sourcePixel >> greenShift) & FiveBitChannel) << 5) + ((destinationPixel >> greenShift) & FiveBitChannel)] << greenShift) + (table[(((sourcePixel >> redShift) & FiveBitChannel) << 5) + ((destinationPixel >> redShift) & FiveBitChannel)] << redShift);
    }

    private static void Blend(SurfaceView sourceView, SurfaceView destinationView, int width, int height, ReadOnlySpan<byte> table, bool isRgb565, int key = -1)
    {
        for (int y = 0; y < height; y++)
        {
            Span<ushort> source = Words(sourceView.Row(y, count: width * 2));
            Span<ushort> destination = Words(destinationView.Row(y, count: width * 2));
            for (int x = 0; x < width; x++)
            {
                int pixel = source[x];
                if (pixel != key)
                {
                    destination[x] = (ushort)BlendPixel(pixel, destinationPixel: destination[x], table, isRgb565);
                }
            }
        }
    }

    public static void BlendSurface555(SurfaceView sourceView, SurfaceView destinationView, int width, int height, ReadOnlySpan<byte> table)
    {
        if (GateSwitches.EmulateOriginalBugs)
        {
            // deviations.md section 367. The original handles an unaligned first pixel alone and then pairs. A row of
            // fewer than three pixels (two when aligned) draws only that first pixel and keeps the row pitch short by
            // the pixels it did not draw.
            int head = (destinationView.Start & 0b11) == 0 ? 0 : 1;
            int draw = (width - head) / 2 == 0 ? head : width;
            sourceView = sourceView.WithPitch(sourceView.Pitch - ((width - draw) * 2));
            destinationView = destinationView.WithPitch(destinationView.Pitch - ((width - draw) * 2));
            width = draw;
        }

        Blend(sourceView, destinationView: destinationView, width, height, table: table, isRgb565: false);
    }

    public static void BlendSurface565(SurfaceView sourceView, SurfaceView destinationView, int width, int height, ReadOnlySpan<byte> table) => Blend(sourceView, destinationView: destinationView, width, height, table: table, isRgb565: true);

    public static void BlendColorKey555(SurfaceView sourceView, SurfaceView destinationView, int width, int height, int k, ReadOnlySpan<byte> table) => Blend(sourceView, destinationView: destinationView, width, height, table: table, isRgb565: false, key: k);

    public static void BlendColorKey565(SurfaceView sourceView, SurfaceView destinationView, int width, int height, int k, ReadOnlySpan<byte> table) => Blend(sourceView, destinationView: destinationView, width, height, table: table, isRgb565: true, key: k);

    // `rows[y]` is the byte offset of source row y from the source's first pixel (an address in
    // the original) and `columns[x]` the source column of destination pixel x.
    private static void Stretch(SurfaceView source, ReadOnlySpan<int> rows, ReadOnlySpan<int> columns, SurfaceView destination, int width, int height, ReadOnlySpan<byte> table, bool isRgb565, bool blend)
    {
        for (int y = 0; y < height; y++)
        {
            Span<ushort> row = Words(destination.Row(y, count: width * 2));
            for (int x = 0; x < width; x++)
            {
                int pixel = source.UInt16(rows[y] + (columns[x] * 2));
                row[x] = (ushort)(!blend ? pixel : BlendPixel(pixel, destinationPixel: row[x], table, isRgb565));
            }
        }
    }

    public static void BlitStretched16(SurfaceView source, ReadOnlySpan<int> rows, ReadOnlySpan<int> cols, SurfaceView destination, int width, int height) => Stretch(source, rows, cols, destination, width, height, table: default, isRgb565: false, blend: false);

    public static void BlendStretched555(SurfaceView source, ReadOnlySpan<int> rows, ReadOnlySpan<int> cols, SurfaceView destination, int width, int height, ReadOnlySpan<byte> table) => Stretch(source, rows, cols, destination, width, height, table, isRgb565: false, blend: true);

    public static void BlendStretched565(SurfaceView source, ReadOnlySpan<int> rows, ReadOnlySpan<int> cols, SurfaceView destination, int width, int height, ReadOnlySpan<byte> table) => Stretch(source, rows, cols, destination, width, height, table, isRgb565: true, blend: true);

    public static int ReadTimeStampCounter() => 0;

    public static bool CpuIdSupported() => false;

    public static bool MmxSupport() => false;
}
