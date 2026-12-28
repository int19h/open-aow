using Aow.Game.World.Movement;

namespace Aow.Game.World.Map;

public partial class GameMap
{
    // HSMAP.PAS:496
    public bool CanChangeTerrain(MapObject sender, int x, int y, int mapLevel, TerrainList terrainList)
    {
        bool result = true;
        (TerrainType? Terrain, OverlayType? Overlay)[] saved = new (TerrainType?, OverlayType?)[terrainList.Count];
        MapLevel level = MapContainer.GetMapLevel(mapLevel);
        HexNumberWalkData walk = new(x, y, radius: 0);
        bool InRange() => terrainList.GetUsed(walk.HexNumber) && walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height;
        while (walk.HexNumber < terrainList.Count)
        {
            if (InRange())
            {
                // The field values before the footprint applies. A field without a terrain yet gets none back below.
                MapField field = level.GetField(walk.X, walk.Y);
                saved[walk.HexNumber] = (field.TryGetTerrain(), field.OverlayType);
                if (terrainList.GetTerrain(walk.HexNumber).Value is { } newTerrain)
                {
                    field.SetTerrain(newTerrain);
                }

                if (terrainList.GetOverlay(walk.HexNumber).Value is { } newOverlay)
                {
                    field.OverlayType = newOverlay;
                }
            }
            walk.Advance();
        }
        walk = new(x, y, radius: 0);
        try
        {
            while (walk.HexNumber < terrainList.Count && result)
            {
                if (InRange())
                {
                    result = level.GetField(walk.X, walk.Y).CanChangeTerrain(sender);
                }

                walk.Advance();
            }
        }
        finally
        {
            // The question leaves no answer in the fields, and a sprite that throws leaves none either.
            walk = new(x, y, radius: 0);
            while (walk.HexNumber < terrainList.Count)
            {
                if (InRange())
                {
                    MapField field = level.GetField(walk.X, walk.Y);
                    field.SetTerrain(saved[walk.HexNumber].Terrain);
                    field.OverlayType = saved[walk.HexNumber].Overlay;
                }

                walk.Advance();
            }
        }

        return result;
    }

    // The walks of ChangeTerrain write the new values into every field before the sprites change. A throw in between
    // leaves the hexes from the given number on with sprites of the old terrain, so their fields get the old values
    // back (deviations.md section 274).
    private static void RestoreTerrain(MapLevel mapLevel, int x, int y, int radius, int firstHexNumber, Action<MapField, int> restore)
    {
        HexNumberWalkData walk = new(x, y, radius: 0);
        while (walk.Radius <= radius)
        {
            if (walk.HexNumber >= firstHexNumber && walk.X >= 0 && walk.Y >= 0 && walk.X < mapLevel.Width && walk.Y < mapLevel.Height)
            {
                restore(mapLevel.GetField(walk.X, walk.Y), arg2: walk.HexNumber);
            }

            walk.Advance();
        }
    }
}
