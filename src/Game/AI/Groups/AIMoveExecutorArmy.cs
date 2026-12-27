// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Draw;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.AI.Groups;

// location, destination, transport status, transport points, player, grouped
public sealed class AIMoveExecutorArmy(CustomNode? owner) : AIMoveExecutorUnitList(owner)
{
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
    public (ArmyHexSprite? Sprite, int Selection) RetrieveArmy(int selection)
    {
        (ArmyHexSprite? sprite, int armySelection, bool isComplete) = FindArmy(selection);
        return isComplete ? (sprite, armySelection) : throw MissingUnit();
    }

    // The search ends at the first chosen unit that the army lacks. IsComplete is false then, and the selection
    // holds the units before it.
    internal (ArmyHexSprite? Sprite, int Selection, bool IsComplete) FindArmy(int selection)
    {
        int armySelection = 0;
        ArmyHexSprite? sprite = GetEngine().StrategicMap.MapContainer.GetField(Location.X, Location.Y, Location.MapLevel).GetArmyHexSprite();
        if (sprite is not null)
        {
            foreach (AIMoveExecutorUnit unit in this)
            {
                if ((selection & 1) != 0)
                {
                    int index = sprite.Army.FindChildIndex(unit.Troop);
                    if (index == -1)
                    {
                        return (sprite, armySelection, IsComplete: false);
                    }

                    armySelection = (armySelection | (1 << index)).TruncateToByte();
                }

                selection >>>= 1;
            }
        }

        return (sprite, armySelection, IsComplete: true);
    }

    internal static KeyNotFoundException MissingUnit() => new("Unit missing!");

    // AIGroup.pas:4594
    public bool WaitingForTransport() => Location == BoardingPoint;

    // AIGroup.pas:4613
    public int MovePoints(int selection)
    {
        int result = 65_535;
        foreach (AIMoveExecutorUnit unit in this)
        {
            if ((selection & 1) != 0)
            {
                if (result > unit.Troop.GetMovePoints())
                {
                    result = unit.Troop.GetMovePoints();
                }
            }

            selection >>>= 1;
        }

        return result == 65_535 ? -1 : result;
    }
}
