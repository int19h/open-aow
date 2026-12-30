// Translated from AoWTC.pas.
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.World.Map;

namespace Aow.Game.Combat;

// Positions: the unit positions, eight per army position, each with the direction the unit faces
public sealed class UnitPositionControl(CustomNode? owner) : EngineObject(owner), IEditorDropTarget
{
    internal const int PositionCount = 8;

    // AoWTC.pas:4990. The border test reads the stored terrain number, and -1 is not the border.
    public void EditDropAfterChildren(EditorDrop drop)
    {
        int mapLevel = drop.Level;
        (int x, int y) = HexGeometry.PixelToHex(drop.PixelX, vertical: drop.PixelY);
        CombatMap combatMap = Engine.CombatMap;
        if (combatMap.MapContainer.GetField(x, y, mapLevel).TerrainNumber != TerrainType.Border.ToOriginal())
        {
            if (combatMap.MapContainer.GetField(x, y, mapLevel).FindOwnedChild<UnitPositionHexSprite>(UnitPositionHexSprite.ClassId) is null)
            {
                UnitPositionHexSprite hexSprite = new(null) { Holder = CreationHolder() };
                if (!combatMap.PlaceHex(hexSprite, x, y, mapLevel: mapLevel))
                {
                    hexSprite.Dispose();
                }
            }
        }
    }

    public DefaultItemList<UnitPosition> Positions { get; } = new() { Default = UnitPosition.None };

    // AoWTC.pas:4950
    public UnitPosition GetUnitPosition(int position, int index)
    {
        int slot = (position * PositionCount) + index;
        return slot < Positions.Count ? Positions[slot] : UnitPosition.None;
    }

    // AoWTC.pas:4963
    public void SetUnitPosition(int position, int index, UnitPosition unitPosition)
    {
        if (position < Battle.PartyPositionCount && index < PositionCount)
        {
            Positions[(position * PositionCount) + index] = unitPosition;
        }
    }

    // AoWTC.pas:4969
    // The free place for a unit: the given one, else the first one of its group, else the first one of all. IsFree is
    // false when every place is taken, and the place is then the one where the search ended.
    public (sbyte Position, sbyte Index, bool IsFree) ValidatePosition(sbyte position, sbyte index)
    {
        bool result = !Positions[(position * PositionCount) + index].Location.IsPlaced;
        if (!result)
        {
            index = 0;
            while (Positions[(position * PositionCount) + index].Location.IsPlaced && index != PositionCount)
            {
                index = (sbyte)(index + 1);
            }

            result = index != PositionCount;
        }

        if (!result)
        {
            position = 0;
            while (!result && position < Battle.PartyPositionCount)
            {
                while (Positions[(position * PositionCount) + index].Location.IsPlaced && index != PositionCount)
                {
                    index = (sbyte)(index + 1);
                }

                result = index != PositionCount;
                if (!result)
                {
                    index = 0;
                    position = (sbyte)(position + 1);
                }
            }
        }

        return (position, index, IsFree: result);
    }
}
