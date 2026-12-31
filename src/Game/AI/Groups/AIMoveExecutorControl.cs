// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.AI.Groups;

// move control, executer, state
public partial class AIMoveExecutorControl : EngineObject
{
    // AIGroup.pas:4726
    public AIMoveExecutorControl(CustomNode? owner) : base(owner)
    {
        AIMoveControl moveControl = new(null);
        try
        {
            moveControl.Holder = CreationHolder();
        }
        catch
        {
            moveControl.Dispose();
            throw;
        }

        MoveControl = moveControl;
    }

    public AIMoveControl MoveControl { get; }

    // A free hexagon beside the destination and the move points that reach it. AIGroup.pas:4738
    // kept the pair in a TDoubleItemList, the location packed into column A. The list sorts with
    // the same quicksort on the points, so the order of equal points is the original's.
    private readonly record struct SurroundCandidate(MapCoordinate Location, int MovePoints);

    // The executor sets itself when it activates the control.
    public AIMoveExecutor Executor { get; private set; } = null!;
    public bool IsDone { get; private set; }

    protected void ClearDone() => IsDone = false;

    protected void MarkDone() => IsDone = true;

    // The machine returns to its first step. A start after done clears the mark.
    protected internal virtual void Restart() => ClearDone();

    // AIGroup.pas:4732
    public override void Dispose()
    {
        MoveControl.Dispose();
        base.Dispose();
    }

    // AIGroup.pas:4738
    public virtual (AIMoveExecutorMove?, AIMoveResult MoveResult) CreateMove(AIMoveExecutorArmy army, TroopSelection units, int x, int y, int mapLevel, CreateMoveModes mode)
    {
        AIMoveExecutorMove? move = null;
        // The units of the executor stand on the field that their entries name, so the field has their army.
        (ArmyHexSprite? armyHexSprite, TroopSelection armySelection) = army.RetrieveArmy(units);
        AIMoveResult moveResult = AIMoveResult.CanMove;
        using MoveControlSettings settings = new(null) { Holder = CreationHolder() };
        int points;
        if (mode.Contains(CreateMoveModes.SurroundNearest))
        {
            settings.MovePointsMax = army.MovePoints(army.AllUnits());
            settings.SetupArmy(armyHexSprite!, units: armySelection);
            Engine.StrategicMap.MoveControl.ProcessMove(settings);
            MapLevel level = Engine.StrategicMap.MapContainer[mapLevel];
            List<SurroundCandidate> candidates = [];
            HexNumberWalkData walk = new(x, y, radius: 1);
            while (walk.Radius <= 1)
            {
                if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
                {
                    points = settings.GetMovePoints(walk.X, walk.Y, mapLevel);
                    MapField mapField = Engine.StrategicMap.MapContainer.GetField(walk.X, walk.Y, mapLevel);
                    if (points != MovePoints.Unreached && (mapField.GetPlayer() is null || mapField.GetPlayer() == army.Player))
                    {
                        if (CanMoveTo(army, units, walk.X.TruncateToSByte(), walk.Y.TruncateToSByte(), mapLevel).SameUnits(units))
                        {
                            candidates.Add(new SurroundCandidate(Location: new MapCoordinate((sbyte)walk.X, (sbyte)walk.Y, (sbyte)mapLevel), MovePoints: points));
                        }
                    }
                }

                walk.Advance();
            }

            if (candidates.Count != 0)
            {
                candidates.SortDelphiAscending(candidate => candidate.MovePoints);
                MapCoordinate location = candidates[0].Location;
                x = location.X;
                y = location.Y;
                mapLevel = location.MapLevel;
                Engine.StrategicMap.MoveControl.CalculatePath(settings, settings.Path, x, y, mapLevel: mapLevel);
            }
        }
        else
        {
            settings.MovePointsMax = Executor.MovePointsMax;
            settings.SetupArmy(armyHexSprite!, units: armySelection);
            settings.SetDestinationPosition(x, y, mapLevel);
            Engine.StrategicMap.MoveControl.ProcessMove(settings);
        }
        if (settings.Path.Count != 0)
        {
            points = armyHexSprite!.Army.MovePoints(armySelection);
            int position = settings.Path.MovePointsToPosition(points);
            if (!mode.Contains(CreateMoveModes.Surround) && settings.Path[position].Location.X == Executor.Destination.X && settings.Path[position].Location.Y == Executor.Destination.Y && settings.Path[position].Location.MapLevel == Executor.Destination.MapLevel)
            {
                army.SetMoveResult(units, moveResult: AIMoveResult.AtDestination);
            }

            moveResult = position == 0 ? AIMoveResult.AtDestination : AIMoveResult.CanMove;

            if (mode.Contains(CreateMoveModes.Surround) && position == 0)
            {
                position += 1;
            }

            if (position < settings.Path.Count - 1)
            {
                while (true)
                {
                    bool isBlocked = position != settings.Path.Count - 1;
                    if (isBlocked)
                    {
                        PathStep stepForY = settings.Path[position];
                        PathStep stepForLevel = settings.Path[position];
                        isBlocked = !CanMoveTo(army, units, settings.Path[position].Location.X, stepForY.Location.Y, stepForLevel.Location.MapLevel).SameUnits(units);
                    }

                    if (!isBlocked)
                    {
                        break;
                    }

                    position += 1;
                    if (moveResult == AIMoveResult.AtDestination)
                    {
                        moveResult = AIMoveResult.Blocked;
                    }
                }

                if (position < settings.Path.Count - 1)
                {
                    move = new AIMoveExecutorMove(null) { Holder = CreationHolder() };
                    move.AddUnits(army, selection: units);
                    for (int i = position, last = settings.Path.Count - 1; i <= last; i++)
                    {
                        PathStep step = settings.Path[i];
                        _ = move.Path.Add(step);
                    }

                    move.MovePoints = points;
                    move.Moves = armyHexSprite.Army.Moves(armySelection);
                    move.Source = new MapCoordinate(armyHexSprite.HexX, armyHexSprite.HexY, armyHexSprite.HexLevel);
                    move.Destination = new MapCoordinate((sbyte)x, (sbyte)y, (sbyte)mapLevel);
                    if (!mode.Contains(CreateMoveModes.DoNotQueue))
                    {
                        move.SetOwner(Executor.Moves);
                        move.SetUnitStatus(AIMoveExecutorUnitStatus.Queued);
                    }
                }
            }
        }
        else
        {
            moveResult = army.Location.X == x && army.Location.Y == y && army.Location.MapLevel == mapLevel ? AIMoveResult.AtDestination : AIMoveResult.NoPath;

            if (Executor.Destination.X == settings.Source.X && Executor.Destination.Y == settings.Source.Y && Executor.Destination.MapLevel == settings.Source.MapLevel)
            {
                army.SetMoveResult(units, moveResult: AIMoveResult.AtDestination);
                army.SetStatus(units, status: AIMoveExecutorUnitStatus.Done);
            }
        }

        return (move, moveResult);
    }

    // AIGroup.pas:4854
    public virtual TroopSelection CanMoveTo(AIMoveExecutorArmy army, TroopSelection units, int x, int y, int mapLevel)
    {
        int unitCount = 0;
        int transporterCount = 0;
        int capacity = Army.MaximumUnitsPerArmy;
        bool isAllowed = true;
        MapField mapField = Engine.StrategicMap.MapContainer.GetField(x, y, mapLevel);
        ArmyHexSprite? armyHexSprite = mapField.FindArmyHexSprite();
        TroopSelection result = default;
        int position;
        if (armyHexSprite is not null && armyHexSprite.Army.Player == army.Player)
        {
            Army existingArmy = armyHexSprite.Army;
            position = 0;
            int last = existingArmy.Units.Count - 1;
            for (; position <= last; position += 1)
            {
                Troop? troop = armyHexSprite.Army.Units[position];
                int index = Executor.Units.IndexOfUnit(troop);
                if (index == -1 || Executor.Units[index].Status != AIMoveExecutorUnitStatus.Queued)
                {
                    unitCount += 1;
                    if (troop.IsTransporter())
                    {
                        transporterCount += 1;
                        if (troop.GetTransportCapacity() + 1 < capacity)
                        {
                            capacity = troop.GetTransportCapacity() + 1;
                        }
                    }
                }
            }
        }
        else
        {
            if ((Executor.Destination.X != x || Executor.Destination.Y != y || Executor.Destination.MapLevel != mapLevel) && mapField.GetPlayer() is not null && mapField.GetPlayer() != army.Player)
            {
                isAllowed = false;
            }
        }

        if (isAllowed)
        {
            position = 0;
            int last = Executor.Moves.Count - 1;
            AIMoveExecutorUnit? transporter;
            for (; position <= last; position += 1)
            {
                AIMoveExecutorMove move = Executor.Moves[position];
                if (move.Path[0].Location.X == x && move.Path[0].Location.Y == y && move.Path[0].Location.MapLevel == mapLevel)
                {
                    unitCount += move.Count;
                    transporter = move.Transporter(move.AllUnits());
                    if (transporter is not null)
                    {
                        transporterCount += 1;
                        if (transporter.Troop.GetTransportCapacity() + 1 < capacity)
                        {
                            capacity = transporter.Troop.GetTransportCapacity() + 1;
                        }
                    }
                }
            }

            transporter = army.Transporter(units);
            if (transporter is null || transporterCount == 0)
            {
                if (transporter is not null)
                {
                    if (transporter.Troop.GetTransportCapacity() + 1 < capacity)
                    {
                        capacity = transporter.Troop.GetTransportCapacity() + 1;
                    }
                }

                int excess = units.Count + unitCount - capacity;
                if (excess > 0)
                {
                    if (transporter is null)
                    {
                        result = units;
                        while (excess > 0 && !result.IsEmpty)
                        {
                            result = TroopSelection.Of(result, selected: result.Take(result.Count - 1));
                            excess -= 1;
                        }
                    }
                    else
                    {
                        result = default;
                    }
                }
                else
                {
                    result = units;
                }
            }
            else
            {
                result = default;
            }
        }

        return isAllowed ? result : default;
    }

    // AIGroup.pas:4952
    public virtual void CalculateMoves() => Done();

    // AIGroup.pas:4942
    public virtual void Activate(AIMoveExecutor executor)
    {
        Executor = executor;
        Restart();
    }

    // AIGroup.pas:4948
    public virtual void Deactivate()
    {
    }

    // AIGroup.pas:4957
    public virtual void Done() => MarkDone();

    // AIGroup.pas:4962
    public virtual bool Process()
    {
        int timeLeft = AIGroupControl.ProcessTimeBudget;
        if (MoveControl.Status == AIMoveControlStatus.Processing)
        {
            _ = MoveControl.Process();
        }

        while (MoveControl.Status != AIMoveControlStatus.Processing && timeLeft > 0 && Executor.Status == AIMoveExecutorStatus.Busy && Executor.IsRunningControls && !IsDone)
        {
            CalculateMoves();
            timeLeft = Engine.StrategicMap.AIExecutor.ProcessTimeLeft;
        }

        return !IsDone;
    }
}
