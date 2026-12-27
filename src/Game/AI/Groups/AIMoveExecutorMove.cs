// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.AI.Groups;

// units, path, points, moves, source, destination
public sealed class AIMoveExecutorMove(CustomNode? owner) : AIMoveExecutorUnitList(owner)
{
    public MovePath Path { get; } = [];
    public int MovePoints { get; set; }
    public int Moves { get; set; }
    public MapCoordinate Source { get; set; }
    public MapCoordinate Destination { get; set; }

    // AIGroup.pas:4460
    public void AddUnits(AIMoveExecutorUnitList units, int selection)
    {
        for (int i = 0, last = units.Count - 1; i <= last; i++)
        {
            if ((selection & 1) != 0)
            {
                _ = AddChild(units.GetUnits(i));
            }

            selection >>>= 1;
        }
    }

    // AIGroup.pas:4476
    public void SetUnitStatus(AIMoveExecutorUnitStatus status)
    {
        foreach (AIMoveExecutorUnit unit in this.Reverse())
        {
            unit.Status = status;
        }
    }

    // AIGroup.pas:4484
    // The army on the source field with the units of this move as a selection, and null for a field without an army.
    public (ArmyHexSprite Sprite, int Selection)? RetrieveArmy()
    {
        ArmyHexSprite? sprite = GetEngine().StrategicMap.MapContainer.GetField(Source.X, Source.Y, Source.MapLevel).GetArmyHexSprite();
        if (sprite is null)
        {
            return null;
        }

        int selection = 0;
        foreach (AIMoveExecutorUnit unit in this.Reverse())
        {
            int index = sprite.Army.FindChildIndex(unit.Troop);
            selection = index != -1 ? (selection | (1 << index)).TruncateToByte() : throw AIMoveExecutorArmy.MissingUnit();
        }

        return (sprite, selection);
    }
}
