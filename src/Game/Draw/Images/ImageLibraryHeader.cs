// Translated from ImageLib.pas.
using System.Runtime.InteropServices;
using Aow.Engine.Buffers;

using Aow.Rtl;

using static Aow.Rtl.ShortStrings;

namespace Aow.Game.Draw.Images;

// { The header of an .ILB file (24 bytes). Up to version 3 the images follow it; from version 4
//     on the image index (HeaderSize to IndexEnd) is followed by the discardable image data. }
[StoredLayout]
[StructLayout(LayoutKind.Explicit, Size = ByteCount)]
public struct ImageLibraryHeader
{
    // The stored header. ImageLib.pas writes this many bytes, and the explicit layout is the same size.
    internal const int ByteCount = 24;
    [FieldOffset(0)]
    public Array5<byte> IdImage;

    public string Id
    {
        readonly get => ReadShortString(IdImage); set
        {
            Span<byte> image = IdImage;
            int length = Math.Min(value.Length, image.Length - 1);
            image[0] = (byte)length;
            Cp1252.Encode(value).AsSpan()[..length].CopyTo(image[1..]);
        }
    }

    [FieldOffset(8)]
    public float Version;
    [FieldOffset(12)]
    public int HeaderSize;
    [FieldOffset(16)]
    public int IndexEnd;
    [FieldOffset(20)]
    public int Size;
}
