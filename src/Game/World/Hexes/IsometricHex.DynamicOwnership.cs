using Aow.Game.Draw;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.World.Hexes;

public partial class IsometricHex
{
    protected void UpdateTransitionCore(Type peer, bool isWater, Action<int, int>? shore = null)
    {
        OpenSides = 0;
        Sides &= (TextureVariantCount - 1) << TextureShift;
        MapField? ownerField = Owner;
        MapLevel level = ownerField.Owner;
        HexNumberWalkData walk = new(ownerField.HexX, ownerField.HexY, radius: 1);
        while (walk.HexNumber <= HexGeometry.NeighborCount)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                MapField neighbour = level.GetField(walk.X, walk.Y);
                // A neighbour without a terrain yet reads -1, as the original reads it, in play too (a dead tree
                // regrowing changes the terrain beside such a field).
                int neighbourTerrainNumber = neighbour.TerrainNumber;
                HexSprite? sprite = neighbour.FindOwnedHexSprite(peer);
                bool hasPeer = sprite is not null;
                sprite ??= neighbour.FindOwnedHexSprite(typeof(BorderHex));
                if (sprite is null)
                {
                    OpenSides |= (byte)(1 << (walk.HexNumber - 1));
                    if (isWater)
                    {
                        // A water hexagon passes its shore handler.
                        TerrainType? neighbourGround = neighbour.TryGetTerrain();
                        shore!(walk.HexNumber, neighbourGround is TerrainType.Snow ? 40 : neighbourGround is TerrainType.Wasteland ? 80 : 0);
                    }
                }
                else if ((!isWater || hasPeer) && neighbourTerrainNumber != GetTerrain(0).ToOriginal())
                {
                    Sides |= (byte)(1 << (walk.HexNumber - 1));
                }
            }
            walk.Advance();
        }
        if (isWater || OpenSides != 0)
        {
            Dynamic ??= new DynamicIsometricHex(this);
        }
        else if (Dynamic is not null)
        {
            ReleaseDynamic();
            Sides = (PresentationRandom.Draw(TextureVariantCount) << TextureShift).TruncateToByte();
            // A hexagon changes on the map that the engine runs.
            Resource.Engine.HexSpriteMap!.InvalidateStaticScene(ownerField.HexX, ownerField.HexY, ownerField.HexLevel);
        }
    }
}
