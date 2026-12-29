// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.AI.Groups;

// player, source, destination, move table, completion event, transporter, search
// limits, mode, army, selection, cycles, status, cost, path, transport locations
public class AIMoveControlSettings : EngineObject
{
    // AIGroup.pas:3841
    public AIMoveControlSettings(CustomNode? owner) : base(owner)
    {
        TransportPath = [];
        Clear();
    }

    public AIMoveControlSettings(CustomNode? owner, NotifyEvent<object>? done) : this(owner) => _done = done;

    public PlayerId? Player { get; private set; } = PlayerId.Independent;
    public MapCoordinate Source { get; private set; }
    public MapCoordinate Destination { get; private set; }

    public MovePointTable MovePointTable { get; private set; }

    private readonly NotifyEvent<object>? _done;

    internal void Complete(object sender) => _done?.Invoke(sender);

    public Troop? Transporter { get; set; }
    public int MovePointsMax { get; private set; }
    public int QuickMovePointsMax { get; private set; }
    public MoveModes MoveMode { get; set; }
    // Setup sets it before the control reads the settings.
    public ArmyHexSprite ArmyHexSprite { get; private set; } = null!;
    public TroopSelection SelectedUnits { get; private set; }
    public AIMoveControlStatus Status { get; set; }
    public int MovePoints { get; set; }
    public MovePath TransportPath { get; }

    public MapCoordinate BoardingPoint { get; internal set; }
    public MapCoordinate ArrivalPoint { get; internal set; }
    public MapCoordinate TransportSource { get; internal set; }
    public MapCoordinate TransportDestination { get; internal set; }

    // AIGroup.pas:3855
    public override void Clear()
    {
        base.Clear();
        MovePointsMax = 175;
        QuickMovePointsMax = 300;
        BoardingPoint = BoardingPoint.Cleared();
        ArrivalPoint = ArrivalPoint.Cleared();
        TransportSource = TransportSource.Cleared();
        TransportDestination = GateSwitches.EmulateOriginalBugs
            ? TransportDestination with { Y = MapCoordinate.None.Y }
            : TransportDestination.Cleared();
        MovePoints = -1;
        TransportPath.Clear();
        Destination = MapCoordinate.None;
        SelectedUnits = default;
    }

    // AIGroup.pas:3887
    public void SetSourcePosition(MapCoordinate source) => Source = source;

    public void SetSourcePosition(int x, int y, int level)
        => SetSourcePosition(new MapCoordinate((sbyte)x, (sbyte)y, (sbyte)level));

    // AIGroup.pas:3894
    public void SetDestinationPosition(MapCoordinate destination) => Destination = destination;

    public void SetDestinationPosition(int x, int y, int level)
        => SetDestinationPosition(new MapCoordinate((sbyte)x, (sbyte)y, (sbyte)level));

    // AIGroup.pas:3901
    public void Setup(ArmyHexSprite army, TroopSelection units, int x, int y, int mapLevel)
    {
        int hexLevel = army.HexLevel;
        int hexY = army.HexY;
        SetSourcePosition(army.HexX, hexY, hexLevel);
        SetDestinationPosition(x, y, mapLevel);
        ArmyHexSprite = army;
        SelectedUnits = units;
        Player = army.Army.Player;
        _ = MovePointTable;
        MovePointTable movePointTable = army.Army.CreateMovePointTable(units);
        MovePointTable = movePointTable;
    }
}
