
namespace Aow.Game.Draw;

public sealed partial class DataSurface
{
    public override SurfaceLock Lock()
        => SurfaceLock.Ready(MemorySurfaces.Describe(_width, height: _height, Pitch, format: _pixelFormatId, bits: Data, _palette));
}
