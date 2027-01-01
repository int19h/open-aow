// Translated from GFXE.pas.
namespace Aow.Game.Draw;

// a 16 bit DIB section (555 or 565). _handle, _width, _height, _bits, _pitch, _pixelFormatId,
// Info, Masks
public sealed partial class Dib16Surface : Surface
{
    private int _width;
    private int _height;
    private byte[]? _bits;
    private int _pitch;
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private PixelFormat _pixelFormatId;

    // GFXE.pas:6991
    public override int Width => _width;

    // GFXE.pas:6996
    public override int Height => _height;

    // GFXE.pas:7001
    public override PixelFormat ReadPixelFormatId() => _pixelFormatId;

    public new PixelFormat PixelFormatId
    {
        get => _pixelFormatId;
        init
        {
            if (value is not PixelFormat.Rgb555 and not PixelFormat.Rgb565 and not PixelFormat.Argb1555)
            {
                throw new NotSupportedException("Pixel format");
            }

            if (_memoryLocked && value != _pixelFormatId)
            {
                throw new InvalidOperationException("Pixel format after Lock");
            }

            _pixelFormatId = value;
        }
    }
}
