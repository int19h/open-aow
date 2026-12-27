// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.AI.Groups;

// meeting point, adjacent armies
public class AdjacentMoveExecutorControl : AIMoveExecutorControl
{
    // AIGroup.pas:5117
    public AdjacentMoveExecutorControl(CustomNode? owner) : base(owner) => _adjacentArmies = new AdjacentArmyList(null) { Holder = CreationHolder() };

    // A path step with its cost: the meeting point is a step of a move path, and the comparison
    // with the destination covers the cost as the Delphi four-byte comparison did.
    private PathStep _meetingPoint;
    private readonly AdjacentArmyList _adjacentArmies;

    // Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
    private readonly record struct AdjacentMove(AdjacentArmy Army, int MovementHundredths)
    {
        public bool Equals(AdjacentMove other)
            => throw new NotSupportedException("AdjacentMove does not support value equality or identity hashing (issue 417).");

        public override int GetHashCode()
            => throw new NotSupportedException("AdjacentMove does not support identity hashing on the game thread (issue 417).");
    }

    // AIGroup.pas:5239
    public override void CalculateMoves()
    {
        int armyIndex;
        AIMoveExecutorArmyList aiMoveExecutorArmyList;
        AIMoveExecutorMove? move;
        byte moveResult;
        switch (_step)
        {
            case Step.PlanAdjacentPaths:
                aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready);
                armyIndex = 0;
                while (true)
                {
                    bool isAdjacentArmy = aiMoveExecutorArmyList.Count != armyIndex;
                    if (isAdjacentArmy)
                    {
                        AIMoveExecutorArmy army = aiMoveExecutorArmyList.GetArmies(armyIndex);
                        isAdjacentArmy = _adjacentArmies.IndexOfLocation(army.Location) != -1;
                    }

                    if (!isAdjacentArmy)
                    {
                        break;
                    }

                    armyIndex += 1;
                }

                if (armyIndex < aiMoveExecutorArmyList.Count)
                {
                    MoveControlSettings settings = RefCountedInitialization.Run(
                        () => new MoveControlSettings(null),
                        initialize: built => built.Holder = CreationHolder());
                    RefCountedInitialization.HandOffAndRelease(settings, handOff: () =>
                    {
                        int armySelection = default;
                        ArmyHexSprite? armyHexSprite = default;
                        try
                        {
                            (armyHexSprite, armySelection, bool isComplete) = aiMoveExecutorArmyList.GetArmies(armyIndex).FindArmy(255);
                            if (!isComplete)
                            {
                                throw AIMoveExecutorArmy.MissingUnit();
                            }
                        }
                        catch (Exception error)
                        {
                            HostLog.DebugFallback(RtlHost.Logger, error: error, location: "AdjacentMoveExecutorControl.CalculateMoves");
                        }

                        // { Original suppresses a RetrieveArmy exception, and goes on with the units found before it. }
                        // { Original uses transporter IDs as visited markers during adjacent moves. }
                        foreach (AIMoveExecutorUnit unit in aiMoveExecutorArmyList.GetArmies(armyIndex).Reverse())
                        {
                            unit.TransporterId = 0;
                        }

                        settings.Reset();
                        settings.MovePointsMax = Executor.MovePointsMax;
                        // The units of the executor stand on the field that their entries name, so the field has their army.
                        settings.SetupArmy(armyHexSprite!, selection: armySelection);
                        settings.SetDestinationPosition(Executor.Destination);
                        GetEngine().StrategicMap.MoveControl.ProcessMove(settings);
                        AdjacentArmy adjacent = new(_adjacentArmies);
                        adjacent.Path.Assign(settings.Path);
                        adjacent.Moves = armyHexSprite!.Army.Moves(armySelection);
                        adjacent.MovePoints = armyHexSprite.Army.MovePoints(armySelection);
                        adjacent.Location = aiMoveExecutorArmyList.GetArmies(armyIndex).Location;
                    });
                }
                else
                {
                    // Path.Count is a field. FindLastIndex stops at the first empty path from the end.
                    armyIndex = _adjacentArmies.FindLastIndex(static army => army.Path.Count == 0);
                    if (armyIndex < 0)
                    {
                        Enter(Step.ChooseMeetingOrSurround);
                    }
                    else
                    {
                        Enter(Step.CheckShortPaths);
                    }
                }

                break;
            case Step.ChooseMeetingOrSurround:
                // GetSlowestArmy is -1 on an empty list. The dereference of the -1 slot raises an access violation and the executor catch sets Invalidated (AIGroup.pas:6269).
                if (_adjacentArmies.GetAdjacent())
                {
                    AdjacentArmy? slowestArmy = _adjacentArmies.GetSlowestArmy();
                    if (slowestArmy is null)
                    {
                        Executor.EndOnFailure();
                    }
                    else if ((double)slowestArmy.GetMovementDays() <= 1.25 && Executor.Mode.Contains(AIMoveExecutorModes.Attack))
                    {
                        if (ExecuteSurroundMove())
                        {
                            Enter(Step.CountSurroundMoves);
                        }
                        else
                        {
                            _meetingPoint = new PathStep(Location: Executor.Destination, MoveCost: 0);
                            Enter(Step.QueueMeetingMoves);
                        }
                    }
                    else
                    {
                        _meetingPoint = new PathStep(Location: Executor.Destination, MoveCost: 0);
                        Enter(Step.QueueMeetingMoves);
                    }
                }
                else
                {
                    AdjacentArmy? slowestArmy = _adjacentArmies.GetSlowestArmy();
                    if (slowestArmy is null)
                    {
                        Executor.EndOnFailure();
                    }
                    else if ((double)slowestArmy.GetMovementDays() <= 1 && Executor.Mode.Contains(AIMoveExecutorModes.Attack))
                    {
                        Enter(ExecuteSurroundMove() ? Step.CountSurroundMoves : Step.Finish);
                    }
                    else
                    {
                        _ = ExecuteMeetingPointMove();
                        Enter(Step.Finish);
                    }
                }

                break;
            case Step.QueueMeetingMoves:
                aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready);
                aiMoveExecutorArmyList.SortOnMovePoints();
                if (aiMoveExecutorArmyList.Count != 0)
                {
                    CreateMoveModes mode;
                    if (Executor.Moves.Count == 0)
                    {
                        // GetArmies(index) is the enumerated army. TransporterId is a field.
                        // FindIndex returns -1 where the loop left the count.
                        int index = aiMoveExecutorArmyList.FindIndex(static army => army.GetUnits(0).TransporterId != 1);
                        if (index >= 0)
                        {
                            foreach (AIMoveExecutorUnit unit in aiMoveExecutorArmyList.GetArmies(index).Reverse())
                            {
                                unit.TransporterId = 1;
                            }

                            mode = Executor.Mode.Contains(AIMoveExecutorModes.Attack)
                                ? CreateMoveModes.DoNotQueue | CreateMoveModes.Surround
                                : CreateMoveModes.DoNotQueue;

                            (move, moveResult) = CreateMove(aiMoveExecutorArmyList.GetArmies(index), selection: 255, Executor.Destination.X, Executor.Destination.Y, Executor.Destination.MapLevel, mode);
                            if (move is null)
                            {
                                if (moveResult == 1)
                                {
                                    Enter(Step.Finish);
                                }
                                else
                                {
                                    if (moveResult == 3)
                                    {
                                        Executor.Status = AIMoveExecutorStatus.Failed;
                                        Enter(Step.Finish);
                                    }
                                    else
                                    {
                                        if (moveResult != 2)
                                        {
                                            Enter(Step.Finish);
                                        }
                                    }
                                }
                            }
                            else
                            {
                                move.SetOwner(Executor.Moves);
                                move.SetUnitStatus(AIMoveExecutorUnitStatus.Queued);
                                _meetingPoint = moveResult == 0 ? move.Path[0] : new PathStep(Location: Executor.Destination, MoveCost: 0);
                            }
                        }
                        else
                        {
                            Executor.ControlQueue.Add(0);
                            Enter(Step.Finish);
                        }
                    }
                    else
                    {
                        mode = _meetingPoint == new PathStep(Location: Executor.Destination, MoveCost: 0) && Executor.Mode.Contains(AIMoveExecutorModes.Attack)
                            ? CreateMoveModes.DoNotQueue | CreateMoveModes.Surround
                            : CreateMoveModes.DoNotQueue;

                        (move, moveResult) = CreateMove(aiMoveExecutorArmyList.GetArmies(0), selection: 255, _meetingPoint.Location.X, _meetingPoint.Location.Y, _meetingPoint.Location.MapLevel, mode);
                        if (move is not null)
                        {
                            if (moveResult == 0)
                            {
                                if (Executor.Moves.Count != 0)
                                {
                                    Executor.Moves.Reset();
                                }
                            }
                            else
                            {
                                move.SetOwner(Executor.Moves);
                                move.SetUnitStatus(AIMoveExecutorUnitStatus.Queued);
                            }
                        }
                        else
                        {
                            if (moveResult is 1 or 2)
                            {
                                aiMoveExecutorArmyList.GetArmies(0).SetStatus(255, status: AIMoveExecutorUnitStatus.Done);
                            }
                            else
                            {
                                if (moveResult == 3)
                                {
                                    Executor.Status = AIMoveExecutorStatus.Failed;
                                    Executor.Moves.Reset();
                                    Enter(Step.Finish);
                                }
                                else
                                {
                                    Executor.Moves.Reset();
                                    Enter(Step.Finish);
                                }
                            }
                        }
                    }
                }
                else
                {
                    Executor.ExecuteMoves();
                    Enter(Step.Finish);
                }

                break;
            case Step.Finish:
                Done();
                break;
            case Step.CheckShortPaths:
                if (Executor.Mode.Contains(AIMoveExecutorModes.Attack))
                {
                    // Path.Count is a field. FindLastIndex stops at the first path of length 2 from the end.
                    armyIndex = _adjacentArmies.FindLastIndex(static army => army.Path.Count == 2);
                    if (armyIndex >= 0)
                    {
                        Enter(Step.CountSurroundMoves);
                    }
                    else
                    {
                        Executor.Status = AIMoveExecutorStatus.Failed;
                        Enter(Step.Finish);
                    }
                }
                else
                {
                    Executor.Status = AIMoveExecutorStatus.Failed;
                    Enter(Step.Finish);
                }

                break;
            case Step.CountSurroundMoves:
                armyIndex = 0;
                int ready = 0;
                int failed = 0;
                aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready | AIMoveExecutorUnitStatuses.Done);
                while (aiMoveExecutorArmyList.Count != armyIndex)
                {
                    (_, moveResult) = CreateMove(aiMoveExecutorArmyList.GetArmies(armyIndex), selection: 255, Executor.Destination.X, Executor.Destination.Y, Executor.Destination.MapLevel, mode: CreateMoveModes.DoNotQueue | CreateMoveModes.Surround);
                    bool isNearDestination = moveResult != 0;
                    if (!isNearDestination)
                    {
                        AIMoveExecutorArmy armyForY = aiMoveExecutorArmyList.GetArmies(armyIndex);
                        AIMoveExecutorArmy armyForX = aiMoveExecutorArmyList.GetArmies(armyIndex);
                        isNearDestination = HexGeometry.DeltaHexToRadius(Executor.Destination.X, Executor.Destination.Y, armyForX.Location.X, armyForY.Location.Y) == 1 && aiMoveExecutorArmyList.GetArmies(armyIndex).Location.MapLevel == Executor.Destination.MapLevel;
                    }

                    bool canMove = isNearDestination;
                    if (canMove)
                    {
                        ready += 1;
                    }
                    else
                    {
                        failed += 1;
                    }

                    armyIndex += 1;
                }

                if (ready > 4 || failed == 0)
                {
                    armyIndex = 0;
                    move = null;
                    aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready | AIMoveExecutorUnitStatuses.Done);
                    while (move is null && aiMoveExecutorArmyList.Count != armyIndex)
                    {
                        (move, _) = CreateMove(aiMoveExecutorArmyList.GetArmies(armyIndex), selection: 255, Executor.Destination.X, Executor.Destination.Y, Executor.Destination.MapLevel, mode: CreateMoveModes.None);
                        if (move is not null)
                        {
                            Executor.ExecuteMoves();
                        }

                        armyIndex += 1;
                    }
                }

                Done();
                break;
            default:
                break;
        }
    }

    // AIGroup.pas:5129
    public bool ExecuteSurroundMove()
    {
        bool result = true;
        AIMoveExecutorArmyList armies = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready | AIMoveExecutorUnitStatuses.Done);
        List<AdjacentMove> sorted = [];
        int moveIndex = 0;
        int last = _adjacentArmies.Count - 1;
        for (; moveIndex <= last; moveIndex += 1)
        {
            float movementDays = _adjacentArmies.GetAdjacentArmies(moveIndex).GetMovementDays();
            sorted.Add(new AdjacentMove(_adjacentArmies.GetAdjacentArmies(moveIndex), MovementHundredths: Round((double)movementDays * 100)));
        }

        sorted.SortDelphiDescending(key: move => move.MovementHundredths);
        _ = sorted[0].Army.Path[1];
        moveIndex = 0;
        while (result && moveIndex < sorted.Count)
        {
            int index = armies.IndexOfLocation(sorted[moveIndex].Army.Location);
            if (index != -1)
            {
                AIMoveExecutorArmy army = armies.GetArmies(index);
                if (army.Location.MapLevel == Executor.Destination.MapLevel && HexGeometry.DeltaHexToRadius(army.Location.X, army.Location.Y, Executor.Destination.X, Executor.Destination.Y) > 1)
                {
                    int moveResult = CreateMove(army, selection: 255, Executor.Destination.X, Executor.Destination.Y, Executor.Destination.MapLevel, mode: CreateMoveModes.SurroundNearest).MoveResult;
                    result = moveResult is not 0 and not 3;
                }
            }

            moveIndex += 1;
        }

        if (Executor.Moves.Count != 0)
        {
            if (result)
            {
                Executor.ExecuteMoves();
            }
            else
            {
                Executor.Moves.Reset();
            }
        }
        return result;
    }

    // AIGroup.pas:5170
    public MapCoordinate CalculateMeetingPoint()
    {
        AIMoveExecutorArmyList armies = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready | AIMoveExecutorUnitStatuses.Done);
        MapCoordinate result = MapCoordinate.None;
        AdjacentArmy? slowestArmy = _adjacentArmies.GetSlowestArmy();
        if (slowestArmy != null)
        {
            if ((double)slowestArmy.GetMovementDays() > 1 || !Executor.Mode.Contains(AIMoveExecutorModes.Attack))
            {
                int movePoints = slowestArmy.MovePoints;
                if (Executor.Mode.Contains(AIMoveExecutorModes.Attack))
                {
                    int reserve = Round(movePoints * 0.75);
                    if (reserve > slowestArmy.Path.GetMovePoints() - movePoints)
                    {
                        movePoints = slowestArmy.Path.GetMovePoints() - reserve;
                    }
                }

                AdjacentArmy adjacent = slowestArmy;
                int index = armies.IndexOfLocation(slowestArmy.Location);
                if (index != -1)
                {
                    AIMoveExecutorArmy army = armies.GetArmies(index);
                    int position = adjacent.Path.MovePointsToPosition(movePoints);
                    while (true)
                    {
                        bool isBlocked = position > 1;
                        if (isBlocked)
                        {
                            PathStep stepForY = adjacent.Path[position];
                            PathStep stepForLevel = adjacent.Path[position];
                            isBlocked = CanMoveTo(army, selection: 255, adjacent.Path[position].Location.X, stepForY.Location.Y, stepForLevel.Location.MapLevel) != 255;
                        }

                        if (!isBlocked)
                        {
                            break;
                        }

                        position -= 1;
                    }

                    result = slowestArmy.Path[position].Location;
                }
            }
        }

        return result;
    }

    // AIGroup.pas:5206
    public bool ExecuteMeetingPointMove()
    {
        bool result = true;
        MapCoordinate meetingPoint = CalculateMeetingPoint();
        if (meetingPoint == MapCoordinate.None)
        {
            MapCoordinate location = Executor.Destination;
            meetingPoint = new MapCoordinate(location.X, location.Y, location.MapLevel);
        }

        AIMoveExecutorArmyList armies = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready);
        List<AdjacentMove> sorted = [];
        for (int i = 0, last = _adjacentArmies.Count - 1; i <= last; i++)
        {
            float movementDays = _adjacentArmies.GetAdjacentArmies(i).GetMovementDays();
            sorted.Add(new AdjacentMove(_adjacentArmies.GetAdjacentArmies(i), MovementHundredths: Round((double)movementDays * 100)));
        }

        sorted.SortDelphiDescending(key: move => move.MovementHundredths);
        for (int i = 0, last = sorted.Count - 1; i <= last; i++)
        {
            int index = armies.IndexOfLocation(sorted[i].Army.Location);
            if (index != -1)
            {
                int moveResult = CreateMove(armies.GetArmies(index), selection: 255, meetingPoint.X, meetingPoint.Y, meetingPoint.MapLevel, mode: CreateMoveModes.None).MoveResult;
                if (moveResult == 0)
                {
                    result = false;
                }
            }
        }

        if (Executor.Moves.Count != 0)
        {
            Executor.ExecuteMoves();
        }
        return result;
    }

    private Step _step;

    private void Enter(Step step)
    {
        _step = step;
        ClearDone();
    }

    protected internal override void Restart() => Enter(Step.PlanAdjacentPaths);

    private enum Step
    {
        PlanAdjacentPaths,
        ChooseMeetingOrSurround,
        QueueMeetingMoves,
        Finish,
        CheckShortPaths,
        CountSurroundMoves,
    }
}
