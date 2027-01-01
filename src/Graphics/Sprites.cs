using System.Numerics;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Graphics;

public static partial class Blit
{
    private static int Dark(SurfaceView destination, int at, int halfMask, int quarterMask)
    {
        int pixel = destination.UInt16(at);
        return ((pixel >> 1) & halfMask) + ((pixel & quarterMask) >> 2);
    }

    private static bool Visible(int x, int y, in Rect clip) => x >= clip.Left && x < clip.Right && y >= clip.Top && y < clip.Bottom;
    public static void BlitRle16(int x, int y, SurfaceView destination, ReadOnlySpan<byte> data, int width, int height, int key) => Rle16(x, y, destination, data, width, height, key, blend: false, isRgb565: false);
    public static void BlendRle555(int x, int y, SurfaceView destination, ReadOnlySpan<byte> data, int width, int height, int key) => Rle16(x, y, destination, data, width, height, key, blend: true, isRgb565: false);
    public static void BlendRle565(int x, int y, SurfaceView destination, ReadOnlySpan<byte> data, int width, int height, int key) => Rle16(x, y, destination, data, width, height, key, blend: true, isRgb565: true);

    private static void Rle16(int x, int y, SurfaceView destination, ReadOnlySpan<byte> data, int width, int height, int key, bool blend, bool isRgb565)
    {
        Rect clip = destination.Clip;
        int pitch = destination.Pitch;
        if (width <= 0 || height <= 0 || x >= clip.Right || x + width <= clip.Left || y >= clip.Bottom || y + height <= clip.Top)
        {
            return;
        }

        bool fast = x >= clip.Left && x + width <= clip.Right;
        int row = 0;
        for (int rowIndex = 0; rowIndex < height; rowIndex++)
        {
            int length = (int)Dword(data, offset: row), end = row + length, dataPosition = row + 4, pixelX = x;
            if (y + rowIndex >= clip.Top && y + rowIndex < clip.Bottom)
            {
                int destinationLocal = ((y + rowIndex) * pitch) + (x * 2);
                if (blend && fast)
                {
                    new RleBlend { Data = data, DataPosition = dataPosition, Count = length - 4, Destination = destination, DestinationOffset = destinationLocal, Key = key, Rgb565 = isRgb565 }.Run();
                }
                else
                {
                    while (dataPosition < end)
                    {
                        int pixel = UInt16(data, offset: dataPosition);
                        dataPosition += 2;
                        if (pixel == key)
                        {
                            pixelX += UInt16(data, offset: dataPosition) / 2;
                            dataPosition += 2;
                        }
                        else
                        {
                            if (Visible(pixelX, y + rowIndex, clip))
                            {
                                int at = ((y + rowIndex) * pitch) + (pixelX * 2);
                                destination.UInt16(at, value: blend ? Half(pixel, destinationPixel: destination.UInt16(at), isRgb565) : pixel);
                            }
                            pixelX++;
                        }
                    }
                }
            }
            row = (end + 3) & ~0b11;
        }
    }

    // ImageLib's fast path tests eight encoded bytes, then handles two pairs.
    // The low blue bit is cleared on the high member of each opaque pair.
    private ref struct RleBlend
    {
        public ReadOnlySpan<byte> Data { get; init; }
        public SurfaceView Destination { get; init; }
        public int DataPosition { get; set; }
        public int Count { get; set; }
        public int DestinationOffset { get; set; }
        public int Key { get; init; }
        public bool Rgb565 { get; init; }

        private void Scalar()
        {
            int pixel = UInt16(Data, offset: DataPosition);
            DataPosition += 2;
            Count -= 2;
            if (pixel == Key)
            {
                DestinationOffset += UInt16(Data, offset: DataPosition);
                DataPosition += 2;
                Count -= 2;
            }
            else
            {
                Destination.UInt16(DestinationOffset, value: Half(pixel, destinationPixel: Destination.UInt16(DestinationOffset), isRgb565: Rgb565));
                DestinationOffset += 2;
            }
        }

        private void Pair()
        {
            Destination.UInt16(DestinationOffset, value: Half(UInt16(Data, offset: DataPosition), destinationPixel: Destination.UInt16(DestinationOffset), isRgb565: Rgb565));
            Destination.UInt16(DestinationOffset + 2, value: Half(UInt16(Data, offset: DataPosition + 2), destinationPixel: Destination.UInt16(DestinationOffset + 2), isRgb565: Rgb565, high: true));
            DataPosition += 4;
            Count -= 4;
            DestinationOffset += 4;
        }

        public void Run()
        {
            while (Count > 0)
            {
                if (Count < 8)
                {
                    Scalar();
                    continue;
                }
                if (UInt16(Data, offset: DataPosition) == Key)
                {
                    Scalar();
                    if (UInt16(Data, offset: DataPosition) == Key)
                    {
                        Scalar();
                        continue;
                    }
                }
                else if (UInt16(Data, offset: DataPosition + 2) == Key)
                {
                    Scalar();
                    Scalar();
                    Scalar();
                    continue;
                }
                else
                {
                    Pair();
                }

                if (UInt16(Data, offset: DataPosition) == Key)
                {
                    Scalar();
                }
                else if (UInt16(Data, offset: DataPosition + 2) != Key)
                {
                    Pair();
                }
                else
                {
                    Scalar();
                    Scalar();
                    while (Count > 0 && UInt16(Data, offset: DataPosition) == Key)
                    {
                        Scalar();
                    }

                    if (Count > 0)
                    {
                        Scalar();
                    }
                }
            }
        }
    }

    private static void RemapRle(Span<byte> data, int height, int key, bool toRgb565)
    {
        int row = 0;
        for (int y = 0; y < height; y++)
        {
            int end = row + (int)Dword(data, offset: row);
            for (int dataPosition = row + 4; dataPosition < end; dataPosition += 2)
            {
                int pixel = UInt16(data, offset: dataPosition);
                if (pixel == key)
                {
                    dataPosition += 2;
                }
                else
                {
                    int converted = toRgb565 ? ((pixel << 1) & Rgb565RedAndUpperGreen) | (pixel & FiveBitChannel) : ((pixel >> 1) & Rgb565RedGreenShiftedRight) | (pixel & FiveBitChannel);
                    if (converted == key)
                    {
                        converted += toRgb565 ? 1 : 0x400;
                    }

                    UInt16(data, offset: dataPosition, value: converted);
                }
            }
            row = (end + 3) & ~0b11;
        }
    }

    public static void RemapRle555To565(Span<byte> data, int height, int key) => RemapRle(data, height: height, key, toRgb565: true);
    public static void RemapRle565To555(Span<byte> data, int height, int key) => RemapRle(data, height: height, key, toRgb565: false);
    public static void ShowRle08(int x, int y, SurfaceView destination, ReadOnlySpan<byte> data, int width, int height, byte key) => Rle08(x, y, destination, data, width, height, key, palette: default, paletteMode: false);
    public static void ShowRle08To16(int x, int y, SurfaceView destination, ReadOnlySpan<byte> data, int width, int height, byte key, ReadOnlySpan<uint> palette) => Rle08(x, y, destination, data, width, height, key, palette, paletteMode: true);

    private static void Rle08(int x, int y, SurfaceView destination, ReadOnlySpan<byte> data, int width, int height, byte key, ReadOnlySpan<uint> palette, bool paletteMode)
    {
        Rect clip = destination.Clip;
        int pitch = destination.Pitch;
        int dataPosition = 0;
        for (int rowIndex = 0; rowIndex < height; rowIndex++)
        {
            dataPosition += 4;
            for (int offsetX = 0; offsetX < width;)
            {
                byte pixel = data[dataPosition++];
                if (pixel == key)
                {
                    offsetX += data[dataPosition++];
                }
                else
                {
                    // ShowRLE08 ignores the clip rectangle. The palette variant clips.
                    if (!paletteMode)
                    {
                        destination[((y + rowIndex) * pitch) + x + offsetX] = pixel;
                    }
                    else if (Visible(x + offsetX, y + rowIndex, clip))
                    {
                        destination.UInt16(((y + rowIndex) * pitch) + ((x + offsetX) * 2), value: (ushort)palette[pixel]);
                    }

                    offsetX++;
                }
            }
        }
    }

    public static void ShowBitMask16(int x, int y, SurfaceView destination, ReadOnlySpan<byte> data, int width, int height) => Mask(x, y, destination, data, width, height, shadow: false, isRgb565: false);
    public static void ShowShadow555(int x, int y, SurfaceView destination, ReadOnlySpan<byte> data, int width, int height) => Mask(x, y, destination, data, width, height, shadow: true, isRgb565: false);
    public static void ShowShadow565(int x, int y, SurfaceView destination, ReadOnlySpan<byte> data, int width, int height) => Mask(x, y, destination, data, width, height, shadow: true, isRgb565: true);

    private static void Mask(int x, int y, SurfaceView destination, ReadOnlySpan<byte> data, int width, int height, bool shadow, bool isRgb565)
    {
        if (GateSwitches.EmulateOriginalBugs)
        {
            MaskOfOriginal(x, y, destination: destination, data: data, width: width, height: height, shadow: shadow, isRgb565: isRgb565);
            return;
        }

        // deviations.md section 369. Each set bit of a visible row is written at its own pixel.
        Rect clip = destination.Clip;
        int pitch = destination.Pitch;
        int firstRow = Math.Max(0, clip.Top - y);
        int lastRow = Math.Min(height, clip.Bottom - y);
        int firstColumn = Math.Max(0, clip.Left - x);
        int lastColumn = Math.Min(width, clip.Right - x);
        if (width <= 0 || height <= 0 || firstRow >= lastRow || firstColumn >= lastColumn)
        {
            return;
        }

        int sourcePitch = ((width + 31) >> 5) * 4;
        int halfMask = isRgb565 ? Rgb565DarkHalf : Rgb555DarkHalf;
        int quarterMask = isRgb565 ? Rgb565DarkQuarter : Rgb555DarkQuarter;
        for (int row = firstRow; row < lastRow; row++)
        {
            int maskRow = row * sourcePitch;
            int destinationRow = ((y + row) * pitch) + (x * 2);
            int column = firstColumn;
            while (column < lastColumn)
            {
                int shift = column & 0b1_1111;
                int span = Math.Min(32 - shift, lastColumn - column);
                uint bits = Dword(data, offset: maskRow + ((column >> 5) * 4)) << shift;
                int wordColumn = column;
                if (span < 32)
                {
                    bits &= uint.MaxValue << (32 - span);
                }

                int walked = 0;
                while (bits != 0)
                {
                    int clear = BitOperations.LeadingZeroCount(bits);
                    walked += clear;
                    bits <<= clear;
                    int at = destinationRow + ((wordColumn + walked) * 2);
                    int pixel = shadow ? Dark(destination, at: at, halfMask, quarterMask) : 0xFFFF;
                    destination.UInt16(at, value: pixel);
                    walked++;
                    bits <<= 1;
                }

                column = wordColumn + span;
            }
        }
    }

    // The original mask loop, including the pair, the clipped tail, the skipped word, the word past the right edge and the throw.
    private static void MaskOfOriginal(int x, int y, SurfaceView destination, ReadOnlySpan<byte> data, int width, int height, bool shadow, bool isRgb565)
    {
        Rect clip = destination.Clip;
        int pitch = destination.Pitch;
        int clipLeft = clip.Left, clipRight = clip.Right, clipTop = clip.Top, clipBottom = clip.Bottom;
        if (x + width < clipLeft || x >= clipRight || clipRight <= clipLeft || y + height < clipTop || y >= clipBottom || clipBottom <= clipTop)
        {
            return;
        }

        int words = (width + 31) >> 5, sourcePitch = words * 4;
        int first = Math.Max(0, clipTop - y), last = Math.Min(height, clipBottom - y);
        bool clipped = x < clipLeft || x + width > clipRight;
        int left = 0, limit = width * 2, skip = 0;
        if (clipped)
        {
            int cut = Math.Max(0, clipLeft - x);
            left = cut & 0b1_1111;
            skip = cut >> 5;
            if (skip != 0)
            {
                words -= skip;
                limit -= skip * 64;
                x += skip * 32;
            }
            int right = x + width - (skip * 32) - clipRight;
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

        int halfMask = isRgb565 ? Rgb565DarkHalf : Rgb555DarkHalf, quarterMask = isRgb565 ? Rgb565DarkQuarter : Rgb555DarkQuarter;
        uint halfPairMask = isRgb565 ? Rgb565DarkHalfPair : Rgb555DarkHalfPair, quarterPairMask = isRgb565 ? Rgb565DarkQuarterPair : Rgb555DarkQuarterPair;
        for (int rowIndex = first; rowIndex < last; rowIndex++)
        {
            int maskPosition = (rowIndex * sourcePitch) + (skip * 4), destinationOffset = ((y + rowIndex) * pitch) + (x * 2), offset = left * 2, remaining = words;
            uint bits = Dword(data, offset: maskPosition);
            if (left != 0)
            {
                bits <<= left;
                // deviations.md section 369. The original advances here and again after the word, so the next mask word is skipped.
                maskPosition += 4;
            }
            else if (!shadow)
            {
                maskPosition += 4;
            }

            bool partial = clipped && left != 0 && remaining == 0;
            if (!partial)
            {
                int next = 64;
                do
                {
                    while (true)
                    {
                        bool set = (bits & MaskHighBit) != 0;
                        bits <<= 1;
                        if (!set)
                        {
                            if (bits == 0)
                            {
                                break;
                            }

                            offset += 2;
                            continue;
                        }
                        if (!shadow)
                        {
                            destination.UInt16(destinationOffset + offset, value: 0xFFFF);
                            offset += 2;
                            if (bits == 0)
                            {
                                break;
                            }

                            continue;
                        }
                        if (bits == 0)
                        {
                            destination.UInt16(destinationOffset + offset, value: Dark(destination, at: destinationOffset + offset, halfMask, quarterMask));
                            break;
                        }
                        bool second = (bits & MaskHighBit) != 0;
                        bits <<= 1;
                        if (second)
                        {
                            uint pixel = destination.Dword(destinationOffset + offset);
                            destination.Dword(destinationOffset + offset, value: ((pixel >> 1) & halfPairMask) + ((pixel & quarterPairMask) >> 2));
                            offset += 4;
                        }
                        else
                        {
                            int pixel = Dark(destination, at: destinationOffset + offset, halfMask, quarterMask);
                            // deviations.md section 369. The original adds 4 and then writes, so the dark pixel lands two places on.
                            offset += 4;
                            destination.UInt16(destinationOffset + offset, value: pixel);
                        }
                        if (bits == 0)
                        {
                            break;
                        }
                    }
                    if (shadow)
                    {
                        maskPosition += 4;
                    }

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

                    bits = Dword(data, offset: maskPosition);
                    if (!shadow)
                    {
                        maskPosition += 4;
                    }
                } while (true);
                if (!clipped || limit <= offset)
                {
                    continue;
                }

                bits = Dword(data, offset: maskPosition);
            }
            while (true)
            {
                bool set = (bits & MaskHighBit) != 0;
                bits <<= 1;
                if (set)
                {
                    int pixel = shadow ? Dark(destination, at: destinationOffset + offset, halfMask, quarterMask) : 0xFFFF;
                    // deviations.md section 369. A clipped shadow reads the pixel, adds 2 and then writes.
                    if (shadow)
                    {
                        offset += 2;
                    }

                    destination.UInt16(destinationOffset + offset, value: pixel);
                    if (!shadow)
                    {
                        offset += 2;
                    }
                }
                else
                {
                    offset += 2;
                }

                if (bits == 0 || limit <= offset)
                {
                    break;
                }
            }
        }
    }
}
