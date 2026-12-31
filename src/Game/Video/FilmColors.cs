namespace Aow.Game.Video;

/// <summary>Turns a decoded picture into the 555 format of the back surface. The picture has one color
/// for four by four pixels, in the brightness and color difference values of digital television
/// (ITU-R BT.601), halved to seven bits.</summary>
internal static class FilmColors
{
    // Brightness times 1.164 plus the largest color difference stays inside these bounds.
    private const int Lowest = -320;
    private const int Highest = 640;

    // The values of black and of no color in eight bits.
    private const int Black = 16;
    private const int NoColor = 128;

    // What one step of the brightness or of a color difference adds to a channel of 0 to 255 (BT.601).
    private const double BrightnessScale = 1.164;
    private const double RedOfRedScale = 1.596;
    private const double GreenOfRedScale = -0.813;
    private const double GreenOfBlueScale = -0.391;
    private const double BlueOfBlueScale = 2.018;

    private static readonly short[] s_brightness = CreateScaled(static value => BrightnessScale * ((value * 2) - Black));
    private static readonly short[] s_redOfRed = CreateScaled(static value => RedOfRedScale * ((value * 2) - NoColor));
    private static readonly short[] s_greenOfRed = CreateScaled(static value => GreenOfRedScale * ((value * 2) - NoColor));
    private static readonly short[] s_greenOfBlue = CreateScaled(static value => GreenOfBlueScale * ((value * 2) - NoColor));
    private static readonly short[] s_blueOfBlue = CreateScaled(static value => BlueOfBlueScale * ((value * 2) - NoColor));

    // The upper five bits of a value that is first brought into 0 to 255. The game's own 24-bit pictures
    // lose their low bits the same way (PixelRemap).
    private static readonly byte[] s_fiveBits = CreateFiveBits();

    public static void ConvertRow(ReadOnlySpan<byte> luma, ReadOnlySpan<byte> blue, ReadOnlySpan<byte> red, Span<ushort> pixels)
    {
        ReadOnlySpan<short> brightness = s_brightness;
        ReadOnlySpan<byte> fiveBits = s_fiveBits;
        for (int x = 0; x < luma.Length; x += Indeo3Decoder.ColorSquareSize)
        {
            (int blueValue, int redValue) = (blue[x >> Indeo3Decoder.ColorShift], red[x >> Indeo3Decoder.ColorShift]);
            int redPart = s_redOfRed[redValue] - Lowest;
            int greenPart = s_greenOfRed[redValue] + s_greenOfBlue[blueValue] - Lowest;
            int bluePart = s_blueOfBlue[blueValue] - Lowest;
            ReadOnlySpan<byte> four = luma.Slice(x, length: Indeo3Decoder.ColorSquareSize);
            Span<ushort> target = pixels.Slice(x, length: Indeo3Decoder.ColorSquareSize);
            for (int i = 0; i < four.Length; i++)
            {
                int light = brightness[four[i]];
                target[i] = (ushort)((fiveBits[light + redPart] << 10) | (fiveBits[light + greenPart] << 5) | fiveBits[light + bluePart]);
            }
        }
    }

    private static short[] CreateScaled(Func<int, double> scale)
    {
        short[] values = new short[Indeo3Decoder.PixelValueCount];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = (short)Math.Round(scale(i));
        }

        return values;
    }

    private static byte[] CreateFiveBits()
    {
        byte[] values = new byte[Highest - Lowest];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = (byte)(Math.Clamp(i + Lowest, 0, 255) >> 3);
        }

        return values;
    }
}
