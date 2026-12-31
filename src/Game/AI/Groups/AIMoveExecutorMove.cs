// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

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
    public void AddUnits(AIMoveExecutorUnitList units, TroopSelection selection)
    {
        for (int i = 0, last = Math.Min(units.Count, Army.MaximumUnitsPerArmy) - 1; i <= last; i++)
        {
            if (selection.Contains(units[i].Troop))
            {
                _ = AddChild(units[i]);
            }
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
    public (ArmyHexSprite Sprite, TroopSelection Selection)? RetrieveArmy()
    {
        ArmyHexSprite? sprite = Engine.StrategicMap.MapContainer.GetField(Source.X, Source.Y, Source.MapLevel).FindArmyHexSprite();
        if (sprite is null)
        {
            return null;
        }

        List<Troop> selected = [];
        foreach (AIMoveExecutorUnit unit in this.Reverse())
        {
            if (sprite.Army.FindChildIndex(unit.Troop) == -1)
            {
                throw AIMoveExecutorArmy.MissingUnit();
            }

            selected.Add(unit.Troop);
        }

        return (sprite, TroopSelection.Of(sprite.Army.Units, selected: selected));
    }
}
