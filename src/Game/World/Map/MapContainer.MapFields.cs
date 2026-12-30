
using Aow.Game.Draw;

namespace Aow.Game.World.Map;

public partial class MapContainer
{
    public MapField GetField(int x, int y, int level) => this[level].GetField(x, y);
    public MapField GetFieldMapCoordinate(MapCoordinate location) => GetField(location.X, location.Y, location.MapLevel);

    public void RemoveHexSprite(int x, int y, int level, HexSprite sprite)
    {
        if (this[level].GetField(x, y).RemoveHexSprite(sprite) != -1 && sprite.Level <= MapField.StaticSpriteLevel)
        {
            Map.InvalidateStaticScene(x, y, level);
        }
    }

    public void InsertHexSprite(int x, int y, int level, HexSprite sprite, int hexNumber)
    {
        _ = this[level].GetField(x, y).AddHexSprite(sprite, hexNumber);
        if (sprite.Level <= MapField.StaticSpriteLevel)
        {
            Map.InvalidateStaticScene(x, y, level);
        }
    }
}
