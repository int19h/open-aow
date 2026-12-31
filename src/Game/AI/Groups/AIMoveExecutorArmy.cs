// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.AI.Groups;

// location, destination, transport status, transport points, player, grouped
public sealed class AIMoveExecutorArmy(CustomNode? owner) : AIMoveExecutorUnitList(owner)
{
    private const int NoTroopMovePoints = 65_535;

    public MapCoordinate Location { get; private set; }

    private MapCoordinate _destination;

    public AIMoveExecutorTransportStatus TransportStatus { get; private set; }

    public MapCoordinate BoardingPoint { get; private set; }
    // A path step with its cost, see AIMoveExecutorUnit.ArrivalPoint.
    public PathStep ArrivalPoint { get; private set; }
    public MapCoordinate TransportSource { get; private set; }
    public MapCoordinate TransportDestination { get; private set; }

    public PlayerId? Player { get; private set; } = PlayerId.Independent;

    // AIGroup.pas:4527
    public void Setup(AIMoveExecutorUnit transporter)
    {
        Location = new MapCoordinate(X: transporter.Location.X, Y: transporter.Location.Y, MapLevel: transporter.Location.MapLevel);
        _destination = new MapCoordinate(X: transporter.Destination.X, Y: transporter.Destination.Y, MapLevel: transporter.Destination.MapLevel);
        Player = transporter.Troop.Player;
        TransportStatus = transporter.TransportStatus;
        BoardingPoint = transporter.BoardingPoint;
        ArrivalPoint = transporter.ArrivalPoint;
        TransportSource = transporter.TransportSource;
        TransportDestination = transporter.TransportDestination;
        _ = AddChild(transporter);
    }

    // AIGroup.pas:4547
    public bool CanAdd(AIMoveExecutorUnit unitEntry) => Location == unitEntry.Location && _destination == unitEntry.Destination && TransportStatus == unitEntry.TransportStatus && (TransportStatus == AIMoveExecutorTransportStatus.Done || (BoardingPoint == unitEntry.BoardingPoint && ArrivalPoint == unitEntry.ArrivalPoint && TransportSource == unitEntry.TransportSource && TransportDestination == unitEntry.TransportDestination));

    // AIGroup.pas:4559
    // The army on this field, and the chosen units as a selection of it. An army without one of them is a failure.
    public (ArmyHexSprite? Sprite, TroopSelection Selection) RetrieveArmy(TroopSelection units)
    {
        (ArmyHexSprite? sprite, TroopSelection armySelection, bool isComplete) = FindArmy(units);
        return isComplete ? (sprite, armySelection) : throw MissingUnit();
    }

    // The search ends at the first chosen unit that the army lacks. IsComplete is false then, and the selection
    // holds the units before it.
    internal (ArmyHexSprite? Sprite, TroopSelection Selection, bool IsComplete) FindArmy(TroopSelection units)
    {
        List<Troop> selected = [];
        ArmyHexSprite? sprite = Engine.StrategicMap.MapContainer.GetField(Location.X, Location.Y, Location.MapLevel).FindArmyHexSprite();
        if (sprite is not null)
        {
            for (int i = 0, last = Math.Min(Count, Army.MaximumUnitsPerArmy) - 1; i <= last; i++)
            {
                AIMoveExecutorUnit unit = this[i];
                if (units.Contains(unit.Troop))
                {
                    if (!sprite.Army.Units.Contains(unit.Troop))
                    {
                        return (sprite, TroopSelection.Of(sprite.Army.Units, selected: selected), IsComplete: false);
                    }

                    selected.Add(unit.Troop);
                }
            }
        }

        return (sprite, sprite is null ? default : TroopSelection.Of(sprite.Army.Units, selected: selected), IsComplete: true);
    }

    internal static KeyNotFoundException MissingUnit() => new("Unit missing!");

    // AIGroup.pas:4594
    public bool WaitingForTransport() => Location == BoardingPoint;

    // AIGroup.pas:4613
    public int MovePoints(TroopSelection units)
    {
        int result = NoTroopMovePoints;
        for (int i = 0, last = Math.Min(Count, Army.MaximumUnitsPerArmy) - 1; i <= last; i++)
        {
            AIMoveExecutorUnit unit = this[i];
            if (units.Contains(unit.Troop) && result > unit.Troop.MovePoints)
            {
                result = unit.Troop.MovePoints;
            }
        }

        return result == NoTroopMovePoints ? -1 : result;
    }
}
