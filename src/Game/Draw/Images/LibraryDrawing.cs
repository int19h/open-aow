
using Aow.Graphics;
using Aow.Rtl;

namespace Aow.Game.Draw.Images;

internal static class LibraryDrawing
{
    internal static void BlitLibraryImage(Canvas canvas, LibraryImage? image, Rect rectangle, BlitMode mode, int scaleX, int scaleY, Color backgroundColor, Color color, bool selected, ref readonly Rect drawRectangle)
        /* TODO: Implement Windows.SetStretchBltMode in the platform or editor service. */
        => throw new NotImplementedException();

    internal static void WriteStringToStream(string text, Stream stream)
    {
        int byteCount = text.Length;
        stream.Write(Bytes.Of(ref byteCount));
        stream.Write(Cp1252.Encode(text).AsSpan()[..byteCount]);
    }

    internal static string ReadStringFromStream(Stream stream)
    {
        int byteCount = default;
        stream.ReadExactly(Bytes.Of(ref byteCount));
        if (byteCount < 0)
        {
            throw new ArgumentOutOfRangeException(paramName: null, message: "Negative string length");
        }

        byte[] buffer = new byte[byteCount];
        stream.ReadExactly(buffer);
        return Cp1252.Decode(buffer);
    }
}
