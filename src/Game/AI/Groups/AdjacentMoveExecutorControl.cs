// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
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
    private const double MeetingTimeFactor = 1.25;
    private const int ReadyArmyLimit = 4;
    private const double MeetingPointMovePointFactor = 0.75;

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
        AIMoveResult moveResult;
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
                        AIMoveExecutorArmy army = aiMoveExecutorArmyList[armyIndex];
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
                    using MoveControlSettings settings = new(null) { Holder = CreationHolder() };
                    TroopSelection armySelection = default;
                    ArmyHexSprite? armyHexSprite = default;
                    try
                    {
                        (armyHexSprite, armySelection, bool isComplete) = aiMoveExecutorArmyList[armyIndex].FindArmy(aiMoveExecutorArmyList[armyIndex].AllUnits());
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
                    foreach (AIMoveExecutorUnit unit in aiMoveExecutorArmyList[armyIndex].Reverse())
                    {
                        unit.IsVisited = false;
                    }

                    settings.Reset();
                    settings.MovePointsMax = Executor.MovePointsMax;
                    // The units of the executor stand on the field that their entries name, so the field has their army.
                    settings.SetupArmy(armyHexSprite!, units: armySelection);
                    settings.SetDestinationPosition(Executor.Destination);
                    Engine.StrategicMap.MoveControl.ProcessMove(settings);
                    AdjacentArmy adjacent = new(_adjacentArmies);
                    adjacent.Path.Assign(settings.Path);
                    adjacent.Moves = armyHexSprite!.Army.Moves(armySelection);
                    adjacent.MovePoints = armyHexSprite.Army.MovePoints(armySelection);
                    adjacent.Location = aiMoveExecutorArmyList[armyIndex].Location;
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
                if (_adjacentArmies.HasAdjacentArmies())
                {
                    AdjacentArmy? slowestArmy = _adjacentArmies.GetSlowestArmy();
                    if (slowestArmy is null)
                    {
                        Executor.EndOnFailure();
                    }
                    else if ((double)slowestArmy.GetMovementDays() <= MeetingTimeFactor && Executor.Mode.Contains(AIMoveExecutorModes.Attack))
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
                        // this[index] is the enumerated army.
                        // FindIndex returns -1 where the loop left the count.
                        int index = aiMoveExecutorArmyList.FindIndex(static army => !army[0].IsVisited);
                        if (index >= 0)
                        {
                            foreach (AIMoveExecutorUnit unit in aiMoveExecutorArmyList[index].Reverse())
                            {
                                unit.IsVisited = true;
                            }

                            mode = Executor.Mode.Contains(AIMoveExecutorModes.Attack)
                                ? CreateMoveModes.DoNotQueue | CreateMoveModes.Surround
                                : CreateMoveModes.DoNotQueue;

                            (move, moveResult) = CreateMove(aiMoveExecutorArmyList[index], units: aiMoveExecutorArmyList[index].AllUnits(), Executor.Destination.X, Executor.Destination.Y, Executor.Destination.MapLevel, mode);
                            if (move is null)
                            {
                                if (moveResult == AIMoveResult.Blocked)
                                {
                                    Enter(Step.Finish);
                                }
                                else
                                {
                                    if (moveResult == AIMoveResult.NoPath)
                                    {
                                        Executor.Status = AIMoveExecutorStatus.Failed;
                                        Enter(Step.Finish);
                                    }
                                    else
                                    {
                                        if (moveResult != AIMoveResult.AtDestination)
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
                                _meetingPoint = moveResult == AIMoveResult.CanMove ? move.Path[0] : new PathStep(Location: Executor.Destination, MoveCost: 0);
                            }
                        }
                        else
                        {
                            Executor.ControlQueue.Add(AIMoveExecutorControlKind.Default);
                            Enter(Step.Finish);
                        }
                    }
                    else
                    {
                        mode = _meetingPoint == new PathStep(Location: Executor.Destination, MoveCost: 0) && Executor.Mode.Contains(AIMoveExecutorModes.Attack)
                            ? CreateMoveModes.DoNotQueue | CreateMoveModes.Surround
                            : CreateMoveModes.DoNotQueue;

                        (move, moveResult) = CreateMove(aiMoveExecutorArmyList[0], units: aiMoveExecutorArmyList[0].AllUnits(), _meetingPoint.Location.X, _meetingPoint.Location.Y, _meetingPoint.Location.MapLevel, mode);
                        if (move is not null)
                        {
                            if (moveResult == AIMoveResult.CanMove)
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
                            if (moveResult is AIMoveResult.Blocked or AIMoveResult.AtDestination)
                            {
                                aiMoveExecutorArmyList[0].SetStatus(aiMoveExecutorArmyList[0].AllUnits(), status: AIMoveExecutorUnitStatus.Done);
                            }
                            else
                            {
                                if (moveResult == AIMoveResult.NoPath)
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
                    (_, moveResult) = CreateMove(aiMoveExecutorArmyList[armyIndex], units: aiMoveExecutorArmyList[armyIndex].AllUnits(), Executor.Destination.X, Executor.Destination.Y, Executor.Destination.MapLevel, mode: CreateMoveModes.DoNotQueue | CreateMoveModes.Surround);
                    bool isNearDestination = moveResult != AIMoveResult.CanMove;
                    if (!isNearDestination)
                    {
                        AIMoveExecutorArmy armyForY = aiMoveExecutorArmyList[armyIndex];
                        AIMoveExecutorArmy armyForX = aiMoveExecutorArmyList[armyIndex];
                        isNearDestination = HexGeometry.DeltaHexToRadius(Executor.Destination.X, Executor.Destination.Y, armyForX.Location.X, armyForY.Location.Y) == 1 && aiMoveExecutorArmyList[armyIndex].Location.MapLevel == Executor.Destination.MapLevel;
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

                if (ready > ReadyArmyLimit || failed == 0)
                {
                    armyIndex = 0;
                    move = null;
                    aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready | AIMoveExecutorUnitStatuses.Done);
                    while (move is null && aiMoveExecutorArmyList.Count != armyIndex)
                    {
                        (move, _) = CreateMove(aiMoveExecutorArmyList[armyIndex], units: aiMoveExecutorArmyList[armyIndex].AllUnits(), Executor.Destination.X, Executor.Destination.Y, Executor.Destination.MapLevel, mode: CreateMoveModes.None);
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
            float movementDays = _adjacentArmies[moveIndex].GetMovementDays();
            sorted.Add(new AdjacentMove(_adjacentArmies[moveIndex], MovementHundredths: Round((double)movementDays * 100)));
        }

        sorted.SortDelphiDescending(key: move => move.MovementHundredths);
        _ = sorted[0].Army.Path[1];
        moveIndex = 0;
        while (result && moveIndex < sorted.Count)
        {
            int index = armies.IndexOfLocation(sorted[moveIndex].Army.Location);
            if (index != -1)
            {
                AIMoveExecutorArmy army = armies[index];
                if (army.Location.MapLevel == Executor.Destination.MapLevel && HexGeometry.DeltaHexToRadius(army.Location.X, army.Location.Y, Executor.Destination.X, Executor.Destination.Y) > 1)
                {
                    AIMoveResult moveResult = CreateMove(army, units: army.AllUnits(), Executor.Destination.X, Executor.Destination.Y, Executor.Destination.MapLevel, mode: CreateMoveModes.SurroundNearest).MoveResult;
                    result = moveResult is not AIMoveResult.CanMove and not AIMoveResult.NoPath;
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
                    int reserve = Round(movePoints * MeetingPointMovePointFactor);
                    if (reserve > slowestArmy.Path.GetMovePoints() - movePoints)
                    {
                        movePoints = slowestArmy.Path.GetMovePoints() - reserve;
                    }
                }

                AdjacentArmy adjacent = slowestArmy;
                int index = armies.IndexOfLocation(slowestArmy.Location);
                if (index != -1)
                {
                    AIMoveExecutorArmy army = armies[index];
                    int position = adjacent.Path.MovePointsToPosition(movePoints);
                    while (true)
                    {
                        bool isBlocked = position > 1;
                        if (isBlocked)
                        {
                            PathStep stepForY = adjacent.Path[position];
                            PathStep stepForLevel = adjacent.Path[position];
                            isBlocked = !CanMoveTo(army, units: army.AllUnits(), adjacent.Path[position].Location.X, stepForY.Location.Y, stepForLevel.Location.MapLevel).SameUnits(army.AllUnits());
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
            float movementDays = _adjacentArmies[i].GetMovementDays();
            sorted.Add(new AdjacentMove(_adjacentArmies[i], MovementHundredths: Round((double)movementDays * 100)));
        }

        sorted.SortDelphiDescending(key: move => move.MovementHundredths);
        for (int i = 0, last = sorted.Count - 1; i <= last; i++)
        {
            int index = armies.IndexOfLocation(sorted[i].Army.Location);
            if (index != -1)
            {
                AIMoveResult moveResult = CreateMove(armies[index], units: armies[index].AllUnits(), meetingPoint.X, meetingPoint.Y, meetingPoint.MapLevel, mode: CreateMoveModes.None).MoveResult;
                if (moveResult == AIMoveResult.CanMove)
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
