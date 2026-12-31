// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.AI.Groups;

// meeting point
// The executor starts this control only when it has a transporter, and the units of the executor stand on the fields that
// their entries name. So the readers of the transporter and of the army on such a field read on.
public class TransportMoveExecutorControl(CustomNode? owner) : AIMoveExecutorControl(owner)
{
    private const int TransportProcessTimeThreshold = 2;
    private const int MeetingPathMinimumLength = 4;

    // A path step with its cost, copied to the units' arrival points (see AIMoveExecutorUnit).
    private PathStep _meetingPoint;

    // AIGroup.pas:5741
    public override void CalculateMoves()
    {
        AIMoveExecutorArmyList aiMoveExecutorArmyList;
        int armyIndex;
        int timeLeft;
        int index;
        AIMoveExecutorArmy army;
        AIMoveExecutorMove? move;
        switch (_step)
        {
            case Step.PlanIdlePaths:
                aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready | AIMoveExecutorUnitStatuses.Done);
                armyIndex = 0;
                timeLeft = AIGroupControl.ProcessTimeBudget;
                while (armyIndex < aiMoveExecutorArmyList.Count && MoveControl.Status != AIMoveControlStatus.Processing && timeLeft > TransportProcessTimeThreshold)
                {
                    if (aiMoveExecutorArmyList[armyIndex].TransportStatus == AIMoveExecutorTransportStatus.Idle)
                    {
                        AIMoveControlSettings settings = new(null, done: CalculateTransportPathCallback) { Holder = CreationHolder() };
                        (ArmyHexSprite? armyHexSprite, TroopSelection selection) = aiMoveExecutorArmyList[armyIndex].RetrieveArmy(aiMoveExecutorArmyList[armyIndex].AllUnits());
                        settings.Setup(armyHexSprite!, units: selection, Executor.Destination.X, Executor.Destination.Y, mapLevel: Executor.Destination.MapLevel);
                        settings.Transporter = Executor.Transporter!.Troop;
                        settings.MoveMode = MoveModes.AI;
                        MoveControl.Reset();
                        _ = MoveControl.CanMove(settings);
                        if (MoveControl.Status != AIMoveControlStatus.Processing)
                        {
                            timeLeft = Engine.StrategicMap.AIExecutor.ProcessTimeLeft;
                        }
                    }

                    armyIndex += 1;
                }

                index = aiMoveExecutorArmyList.IndexOfTransportStatus(AIMoveExecutorTransportStatus.Idle);
                if (index == -1)
                {
                    if (!TransportDone())
                    {
                        Enter(Step.MoveArrivingArmies);
                        UpdateTransportMeetingPoint();
                    }
                    else
                    {
                        Done();
                    }
                }

                break;
            case Step.MoveArrivingArmies:
                aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready);
                index = aiMoveExecutorArmyList.IndexOfTransportStatus(AIMoveExecutorTransportStatus.Arriving);
                if (index != -1)
                {
                    PathStep location = aiMoveExecutorArmyList[index].ArrivalPoint;
                    (move, _) = CreateMove(aiMoveExecutorArmyList[index], units: aiMoveExecutorArmyList[index].AllUnits(), location.Location.X, location.Location.Y, location.Location.MapLevel, mode: CreateMoveModes.None);
                    aiMoveExecutorArmyList[index].SetTransportStatus(aiMoveExecutorArmyList[index].AllUnits(), status: AIMoveExecutorTransportStatus.Done);
                    // { The original executes queued moves only when creation returns nil. }
                    if (move is null)
                    {
                        Executor.ExecuteMoves();
                    }
                }
                else
                {
                    Enter(Step.DumpBeforeBoarding);
                }

                break;
            case Step.DumpBeforeBoarding:
                aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready | AIMoveExecutorUnitStatuses.Done);
                index = aiMoveExecutorArmyList.IndexOfTransportStatus(AIMoveExecutorTransportStatus.Boarding);
                bool isAtBoardingPoint = index != -1;
                if (isAtBoardingPoint)
                {
                    AIMoveExecutorArmy boardingArmy = aiMoveExecutorArmyList[index];
                    isAtBoardingPoint = boardingArmy.TransportSource == Executor.Transporter!.Location;
                }

                if (isAtBoardingPoint)
                {
                    // AIGroup.pas TTransportMEC.CalculateMoves, Delphi state 2, this DumpBeforeBoarding step. TimeLeft starts at 5 and the loop keeps TimeLeft > 2.
                    // The loop does not lower TimeLeft, so the guard stays true.
                    armyIndex = 0;
                    timeLeft = AIGroupControl.ProcessTimeBudget;
                    while (armyIndex < aiMoveExecutorArmyList.Count && MoveControl.Status != AIMoveControlStatus.Processing && timeLeft > TransportProcessTimeThreshold)
                    {
                        if (aiMoveExecutorArmyList[armyIndex].TransportStatus == AIMoveExecutorTransportStatus.Dumping)
                        {
                            DumpTransportUnits(aiMoveExecutorArmyList[armyIndex]);
                        }

                        armyIndex += 1;
                    }

                    index = aiMoveExecutorArmyList.IndexOfTransportStatus(AIMoveExecutorTransportStatus.Dumping);
                    if (index == -1)
                    {
                        if (!TransportDone())
                        {
                            Enter(Step.MoveTransportedArmy);
                        }
                        else
                        {
                            Done();
                        }
                    }
                }
                else
                {
                    Enter(Step.MoveTransportedArmy);
                }

                break;
            case Step.MoveTransportedArmy:
                aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready);
                index = aiMoveExecutorArmyList.IndexOfTransportStatus(AIMoveExecutorTransportStatus.Transporting);
                bool isAtDestination = index != -1;
                if (isAtDestination)
                {
                    AIMoveExecutorArmy transportedArmy = aiMoveExecutorArmyList[index];
                    AIMoveExecutorArmy armiesArmies = aiMoveExecutorArmyList[index];
                    isAtDestination = transportedArmy.TransportDestination == armiesArmies.Location;
                }

                if (isAtDestination)
                {
                    AIMoveExecutorArmyList transporters = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready | AIMoveExecutorUnitStatuses.Done);
                    armyIndex = 0;
                    while (armyIndex != transporters.Count)
                    {
                        bool canUnload = transporters[armyIndex].TransportStatus == AIMoveExecutorTransportStatus.Done;
                        if (canUnload)
                        {
                            AIMoveExecutorArmy armyForY = transporters[armyIndex];
                            AIMoveExecutorArmy armyForLevel = transporters[armyIndex];
                            AIMoveExecutorArmy armyForX = transporters[armyIndex];
                            canUnload = CanMoveTo(aiMoveExecutorArmyList[index], units: aiMoveExecutorArmyList[index].AllUnits(), armyForX.Location.X, armyForY.Location.Y, armyForLevel.Location.MapLevel).SameUnits(aiMoveExecutorArmyList[index].AllUnits());
                        }

                        if (canUnload)
                        {
                            break;
                        }

                        armyIndex += 1;
                    }

                    if (armyIndex != transporters.Count)
                    {
                        AIMoveExecutorArmy? aiMoveExecutorArmy = transporters[armyIndex];
                        AIMoveExecutorArmy armyForY = transporters[armyIndex];
                        AIMoveExecutorArmy armyForLevel = transporters[armyIndex];
                        AIMoveExecutorArmy armyForX = transporters[armyIndex];
                        (move, _) = CreateMove(aiMoveExecutorArmyList[index], units: aiMoveExecutorArmyList[index].AllUnits(), armyForX.Location.X, armyForY.Location.Y, armyForLevel.Location.MapLevel, mode: CreateMoveModes.None);
                    }
                    else
                    {
                        PathStep location = aiMoveExecutorArmyList[index].ArrivalPoint;
                        (move, _) = CreateMove(aiMoveExecutorArmyList[index], units: aiMoveExecutorArmyList[index].AllUnits(), location.Location.X, location.Location.Y, location.Location.MapLevel, mode: CreateMoveModes.None);
                    }

                    if (move is null)
                    {
                        aiMoveExecutorArmyList[index].SetStatus(aiMoveExecutorArmyList[index].AllUnits(), status: AIMoveExecutorUnitStatus.Done);
                        Executor.Transporter!.Status = AIMoveExecutorUnitStatus.Done;
                    }
                    else
                    {
                        aiMoveExecutorArmyList[index].SetTransportStatus(aiMoveExecutorArmyList[index].AllUnits(), status: AIMoveExecutorTransportStatus.Done);
                        Executor.ExecuteMoves();
                    }
                }

                Enter(Step.MoveTransporterToDestination);
                break;
            case Step.MoveTransporterToDestination:
                if (Executor.Transporter!.Status == AIMoveExecutorUnitStatus.Ready)
                {
                    aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready | AIMoveExecutorUnitStatuses.Done);
                    index = aiMoveExecutorArmyList.IndexOfTransportStatus(AIMoveExecutorTransportStatus.Transporting);
                    if (index != -1)
                    {
                        MapCoordinate location = aiMoveExecutorArmyList[index].TransportDestination;
                        move = CreateTransporterMove(location.X, location.Y, mapLevel: location.MapLevel, queue: true);

                        if (move is null)
                        {
                            aiMoveExecutorArmyList[index].SetStatus(aiMoveExecutorArmyList[index].AllUnits(), status: AIMoveExecutorUnitStatus.Done);
                            Executor.Transporter!.Status = AIMoveExecutorUnitStatus.Done;
                        }
                    }
                }

                Enter(Step.MoveBoardersToPoint);
                break;
            case Step.MoveBoardersToPoint:
                aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready);
                armyIndex = 0;
                timeLeft = AIGroupControl.ProcessTimeBudget;
                while (timeLeft > TransportProcessTimeThreshold && armyIndex != aiMoveExecutorArmyList.Count)
                {
                    if (aiMoveExecutorArmyList[armyIndex].TransportStatus == AIMoveExecutorTransportStatus.Boarding)
                    {
                        army = aiMoveExecutorArmyList[armyIndex];
                        if (army.BoardingPoint.IsPlaced && army.Location != army.BoardingPoint)
                        {
                            (move, _) = CreateMove(aiMoveExecutorArmyList[armyIndex], units: aiMoveExecutorArmyList[armyIndex].AllUnits(), army.BoardingPoint.X, army.BoardingPoint.Y, army.BoardingPoint.MapLevel, mode: CreateMoveModes.None);
                            if (move is null)
                            {
                                army.SetStatus(army.AllUnits(), status: AIMoveExecutorUnitStatus.Done);
                            }

                            timeLeft = Engine.StrategicMap.AIExecutor.ProcessTimeLeft;
                        }
                    }

                    armyIndex += 1;
                }

                if (armyIndex == aiMoveExecutorArmyList.Count)
                {
                    Enter(Step.MoveTransporterToSource);
                }

                break;
            case Step.MoveTransporterToSource:
                if (Executor.Transporter!.Status == AIMoveExecutorUnitStatus.Ready)
                {
                    aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready | AIMoveExecutorUnitStatuses.Queued | AIMoveExecutorUnitStatuses.Done);
                    index = aiMoveExecutorArmyList.IndexOfTransportStatus(AIMoveExecutorTransportStatus.Boarding);
                    if (index != -1)
                    {
                        AIMoveExecutorArmy aiMoveExecutorArmy = aiMoveExecutorArmyList[index];
                        if (Executor.Transporter!.Location != aiMoveExecutorArmy.TransportSource)
                        {
                            move = CreateTransporterMove(aiMoveExecutorArmy.TransportSource.X, aiMoveExecutorArmy.TransportSource.Y, mapLevel: aiMoveExecutorArmy.TransportSource.MapLevel, queue: true);
                            if (move is null)
                            {
                                Executor.Transporter!.Status = AIMoveExecutorUnitStatus.Done;
                            }
                        }
                    }
                }

                Enter(Step.LoadWaitingBoarders);
                break;
            case Step.LoadWaitingBoarders:
                if (Executor.Transporter!.Status == AIMoveExecutorUnitStatus.Ready)
                {
                    aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready | AIMoveExecutorUnitStatuses.Queued | AIMoveExecutorUnitStatuses.Done);
                    index = aiMoveExecutorArmyList.IndexOfTransportStatus(AIMoveExecutorTransportStatus.Boarding);
                    if (index != -1)
                    {
                        army = aiMoveExecutorArmyList[index];
                        if (army.WaitingForTransport() && Executor.Transporter!.Location == army.TransportSource)
                        {
                            TroopSelection selection = CanMoveTo(aiMoveExecutorArmyList[index], units: aiMoveExecutorArmyList[index].AllUnits(), army.TransportSource.X, army.TransportSource.Y, army.TransportSource.MapLevel);
                            if (!selection.IsEmpty)
                            {
                                (move, _) = CreateMove(aiMoveExecutorArmyList[index], units: selection, army.TransportSource.X, army.TransportSource.Y, army.TransportSource.MapLevel, mode: CreateMoveModes.None);
                                if (move is null)
                                {
                                    Executor.Transporter!.Status = AIMoveExecutorUnitStatus.Done;
                                }
                                else
                                {
                                    aiMoveExecutorArmyList[index].SetTransportStatus(selection, status: AIMoveExecutorTransportStatus.Transporting);
                                }
                            }
                            else
                            {
                                Executor.Transporter!.Status = AIMoveExecutorUnitStatus.Done;
                            }
                        }
                    }
                }

                Enter(Step.RunQueuedMoves);
                break;
            case Step.RunQueuedMoves:
                if (Executor.Moves.Count == 0)
                {
                    Done();
                }
                else
                {
                    Enter(Step.MoveArrivingArmies);
                    Executor.ExecuteMoves();
                }

                break;
            default:
                break;
        }
    }

    // AIGroup.pas:5543
    public override void Done()
    {
        if (!TransportDone())
        {
            Executor.Status = AIMoveExecutorStatus.OutOfMovePoints;
        }

        for (int i = Executor.Units.Count - 1; i >= 0; i--)
        {
            AIMoveExecutorUnit unit = Executor.Units[i];
            if (unit.TransportStatus is AIMoveExecutorTransportStatus.Guarding or AIMoveExecutorTransportStatus.Dumped)
            {
                Executor.Units[i].Dispose();
            }
        }

        MarkDone();
    }

    // AIGroup.pas:5465
    public AIMoveExecutorMove? CreateTransporterMove(int x, int y, int mapLevel, bool queue)
    {
        AIMoveExecutorMove? move = null;
        AIMoveExecutorArmy army = new(null)
        {
            Holder = CreationHolder()
        };
        army.Setup(Executor.Transporter!);
        for (int i = 0, last = Executor.Units.Count - 1; i <= last; i++)
        {
            AIMoveExecutorUnit unitEntry = Executor.Units[i];
            if (unitEntry.Location == Executor.Transporter!.Location)
            {
                _ = army.AddChild(unitEntry);
            }
        }

        AIMoveExecutorUnit transporter = Executor.Transporter!;
        ArmyHexSprite? armyHexSprite = Engine.StrategicMap.MapContainer.GetField(transporter.Location.X, transporter.Location.Y, transporter.Location.MapLevel).FindArmyHexSprite();

        using MoveControlSettings settings = new(null) { Holder = CreationHolder() };
        settings.SetupArmy(armyHexSprite!, units: TroopSelection.All(armyHexSprite!.Army));
        settings.SetDestinationPosition(x, y, mapLevel);
        Engine.StrategicMap.MoveControl.ProcessMove(settings);
        if (settings.Path.Count != 0)
        {
            int movePoints = armyHexSprite!.Army.MovePoints(TroopSelection.All(armyHexSprite!.Army));
            int position = settings.Path.MovePointsToPosition(movePoints);
            if (position < settings.Path.Count - 1)
            {
                while (true)
                {
                    bool isBlocked = position != settings.Path.Count - 1;
                    if (isBlocked)
                    {
                        PathStep stepForY = settings.Path[position];
                        PathStep stepForLevel = settings.Path[position];
                        isBlocked = !CanMoveTo(army, units: army.AllUnits(), settings.Path[position].Location.X, stepForY.Location.Y, stepForLevel.Location.MapLevel).SameUnits(army.AllUnits());
                    }

                    if (!isBlocked)
                    {
                        break;
                    }

                    position += 1;
                }

                if (position < settings.Path.Count - 1)
                {
                    move = new AIMoveExecutorMove(null) { Holder = CreationHolder() };
                    move.AddUnits(army, selection: army.AllUnits());
                    for (int i = position, last = settings.Path.Count - 1; i <= last; i++)
                    {
                        PathStep step = settings.Path[i];
                        _ = move.Path.Add(step);
                    }

                    move.MovePoints = movePoints;
                    move.Moves = armyHexSprite.Army.Moves(TroopSelection.All(armyHexSprite!.Army));
                    move.Source = new MapCoordinate(armyHexSprite.HexX, armyHexSprite.HexY, armyHexSprite.HexLevel);
                    move.Destination = new MapCoordinate((sbyte)x, (sbyte)y, (sbyte)mapLevel);
                    if (queue)
                    {
                        move.Owner = Executor.Moves;
                        move.SetUnitStatus(AIMoveExecutorUnitStatus.Queued);
                    }
                }
            }
        }

        return move;
    }

    // AIGroup.pas:5525
    // GetUnits(i) is the enumerated unit. TransportStatus is a field. An empty list stays done.
    // FindLastIndex keeps the backward walk. A static predicate allocates nothing.
    public bool TransportDone() => Executor.Units.FindLastIndex(static unit => unit.TransportStatus is not (>= AIMoveExecutorTransportStatus.Arriving and <= AIMoveExecutorTransportStatus.Done)) < 0;

    /// <summary>The transporting units and the others among the first eight entries.</summary>
    internal static (TroopSelection Transporting, TroopSelection Others) SplitTransportingUnits(AIMoveExecutorArmy army)
    {
        List<Troop> transporting = [];
        List<Troop> others = [];
        for (int i = 0; i < army.Count; i++)
        {
            if (army[i].Troop.IsTransporting())
            {
                transporting.Add(army[i].Troop);
            }
            else
            {
                others.Add(army[i].Troop);
            }
        }

        TroopSelection allUnits = army.AllUnits();
        return (TroopSelection.Of(allUnits, selected: transporting), TroopSelection.Of(allUnits, selected: others));
    }

    // AIGroup.pas:5553
    public void DumpTransportUnits(AIMoveExecutorArmy army)
    {
        (TroopSelection transportingSelection, TroopSelection othersSelection) = SplitTransportingUnits(army);
        int index;
        TroopSelection selection;
        ArmyHexSprite? armyHexSprite;
        MapField? field;
        bool found;
        if (!transportingSelection.IsEmpty)
        {
            (armyHexSprite, selection) = army.RetrieveArmy(transportingSelection);
            using MoveControlSettings settings = new(null) { Holder = CreationHolder() };
            settings.SetupArmy(armyHexSprite!, units: selection);
            settings.MovePointsMax = armyHexSprite!.Army.Moves(selection);
            settings.Mode |= MoveModes.LogProcessedMapFields;
            Engine.StrategicMap.MoveControl.ProcessMove(settings);
            List<MapField> fields = settings.ProcessedMapFields;
            found = false;
            index = 0;
            field = null;
            while (!found && index != fields.Count)
            {
                // The index is below the count, and the move control lists only fields.
                field = fields[index];
                if (army.Location.X != field.HexX || army.Location.Y != field.HexY || army.Location.MapLevel != field.HexLevel)
                {
                    found = CanMoveTo(army, units: transportingSelection, field.HexX, field.HexY, field.HexLevel).SameUnits(transportingSelection);
                }

                if (!found)
                {
                    index += 1;
                }
            }

            if (found)
            {
                // The loop above left the field that it found.
                (AIMoveExecutorMove? move, _) = CreateMove(army, units: transportingSelection, field!.HexX, field.HexY, field.HexLevel, mode: CreateMoveModes.None);
                if (move is not null)
                {
                    Executor.ExecuteMoves();
                    army.SetStatus(transportingSelection, status: AIMoveExecutorUnitStatus.Done);
                    army.SetTransportStatus(transportingSelection, status: AIMoveExecutorTransportStatus.Dumped);
                }
                else
                {
                    Executor.Status = AIMoveExecutorStatus.OutOfMovePoints;
                }
            }
            else
            {
                army.SetTransportStatus(transportingSelection, status: AIMoveExecutorTransportStatus.Guarding);
            }
        }

        if (transportingSelection.IsEmpty && !othersSelection.IsEmpty)
        {
            (armyHexSprite, selection) = army.RetrieveArmy(othersSelection);
            using MoveControlSettings settings = new(null) { Holder = CreationHolder() };
            settings.SetupArmy(armyHexSprite!, units: selection);
            settings.MovePointsMax = armyHexSprite!.Army.Moves(selection);
            settings.Mode |= MoveModes.LogProcessedMapFields;
            Engine.StrategicMap.MoveControl.ProcessMove(settings);
            field = null;
            List<MapField> otherFields = settings.ProcessedMapFields;
            found = false;
            index = 0;
            while (!found && index != otherFields.Count)
            {
                // The index is below the count, and the move control lists only fields.
                field = otherFields[index];
                if (army.Location.X != field.HexX || army.Location.Y != field.HexY || army.Location.MapLevel != field.HexLevel)
                {
                    found = CanMoveTo(army, units: othersSelection, field.HexX, field.HexY, field.HexLevel).SameUnits(othersSelection);
                }

                if (!found)
                {
                    index += 1;
                }
            }

            if (found)
            {
                // The loop above left the field that it found.
                (AIMoveExecutorMove? move, _) = CreateMove(army, units: othersSelection, field!.HexX, field.HexY, field.HexLevel, mode: CreateMoveModes.None);
                if (move is not null)
                {
                    Executor.ExecuteMoves();
                    army.SetStatus(othersSelection, status: AIMoveExecutorUnitStatus.Done);
                    army.SetTransportStatus(othersSelection, status: AIMoveExecutorTransportStatus.Dumped);
                }
                else
                {
                    Executor.Status = AIMoveExecutorStatus.OutOfMovePoints;
                }
            }
            else
            {
                army.SetTransportStatus(othersSelection, status: AIMoveExecutorTransportStatus.Guarding);
            }
        }
    }

    // AIGroup.pas:5638
    public void UpdateTransportMeetingPoint()
    {
        // { Addressability survives elimination of this assignment. }
        bool found = false;
        if ((Executor.Mode & (AIMoveExecutorModes.Adjacent | AIMoveExecutorModes.Attack)) != AIMoveExecutorModes.None)
        {
            AIMoveExecutorArmyList aiMoveExecutorArmyList = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready);
            int index = aiMoveExecutorArmyList.Count;
            while (!found && index != 0)
            {
                index -= 1;
                AIMoveExecutorArmy army = aiMoveExecutorArmyList[index];
                found = army.TransportStatus is AIMoveExecutorTransportStatus.Boarding or AIMoveExecutorTransportStatus.Transporting;
                if (found)
                {
                    _meetingPoint = aiMoveExecutorArmyList[index].ArrivalPoint;
                }
            }

            if (!found)
            {
                index = aiMoveExecutorArmyList.Count;
            }

            while (!found && index != 0)
            {
                index -= 1;
                AIMoveExecutorArmy army = aiMoveExecutorArmyList[index];
                found = army.TransportStatus is AIMoveExecutorTransportStatus.Arriving or AIMoveExecutorTransportStatus.Done;
                if (found)
                {
                    _meetingPoint = new PathStep(Location: aiMoveExecutorArmyList[index].Location, MoveCost: 0);
                }
            }

            if (found)
            {
                using MoveControlSettings settings = new(null) { Holder = CreationHolder() };
                (ArmyHexSprite? armyHexSprite, TroopSelection selection) = aiMoveExecutorArmyList[index].RetrieveArmy(aiMoveExecutorArmyList[index].AllUnits());
                settings.SetupArmy(armyHexSprite!, units: selection);
                settings.SetSourcePosition(_meetingPoint.Location);
                settings.SetDestinationPosition(Executor.Destination);
                Engine.StrategicMap.MoveControl.ProcessMove(settings);
                if (settings.Path.Count > MeetingPathMinimumLength)
                {
                    _meetingPoint = settings.Path[^2];
                }

                foreach (AIMoveExecutorArmy army in aiMoveExecutorArmyList)
                {
                    if (army.TransportStatus is (>= AIMoveExecutorTransportStatus.Boarding and <= AIMoveExecutorTransportStatus.Arriving) or AIMoveExecutorTransportStatus.Done)
                    {
                        foreach (AIMoveExecutorUnit unit in army)
                        {
                            unit.ArrivalPoint = _meetingPoint;
                        }
                    }
                }
            }
        }

        if (!found)
        {
            // The location is reset and the cost stays, as the Delphi component writes left the flag byte.
            _meetingPoint = _meetingPoint with { Location = MapCoordinate.None };
        }
    }

    // AIGroup.pas:5691
    public void CalculateTransportPathCallback(object sender)
    {
        AIMoveExecutorArmyList armies = Executor.CreateArmies(AIMoveExecutorUnitStatuses.Ready);
        int index = armies.IndexOf(MoveControl.Settings.ArmyHexSprite, units: MoveControl.Settings.SelectedUnits);
        AIMoveExecutorArmy? army = index != -1 ? armies[index] : null;

        if (army is not null && MoveControl.Settings.MovePoints != -1)
        {
            if (MoveControl.Settings.BoardingPoint.IsPlaced)
            {
                AIMoveControlSettings aiMoveControlSettings = MoveControl.Settings;
                index = aiMoveControlSettings.TransportPath.IndexOfMapCoordinate(aiMoveControlSettings.BoardingPoint.X, aiMoveControlSettings.BoardingPoint.Y, mapLevel: aiMoveControlSettings.BoardingPoint.MapLevel);
                while (true)
                {
                    bool isBlocked = index != aiMoveControlSettings.TransportPath.Count - 1;
                    if (isBlocked)
                    {
                        PathStep stepForY = aiMoveControlSettings.TransportPath[index];
                        PathStep stepForLevel = aiMoveControlSettings.TransportPath[index];
                        isBlocked = !CanMoveTo(army, units: army.AllUnits(), aiMoveControlSettings.TransportPath[index].Location.X, stepForY.Location.Y, stepForLevel.Location.MapLevel).SameUnits(army.AllUnits());
                    }

                    if (!isBlocked)
                    {
                        break;
                    }

                    index += 1;
                }

                aiMoveControlSettings.BoardingPoint = aiMoveControlSettings.TransportPath[index].Location;
                index = aiMoveControlSettings.TransportPath.IndexOfMapCoordinate(aiMoveControlSettings.ArrivalPoint.X, aiMoveControlSettings.ArrivalPoint.Y, mapLevel: aiMoveControlSettings.ArrivalPoint.MapLevel);
                while (true)
                {
                    bool isBlocked = index != 0;
                    if (isBlocked)
                    {
                        PathStep stepForY = aiMoveControlSettings.TransportPath[index];
                        PathStep stepForLevel = aiMoveControlSettings.TransportPath[index];
                        isBlocked = !CanMoveTo(army, units: army.AllUnits(), aiMoveControlSettings.TransportPath[index].Location.X, stepForY.Location.Y, stepForLevel.Location.MapLevel).SameUnits(army.AllUnits());
                    }

                    if (!isBlocked)
                    {
                        break;
                    }

                    index -= 1;
                }

                aiMoveControlSettings.ArrivalPoint = aiMoveControlSettings.TransportPath[index].Location;
                foreach (AIMoveExecutorUnit unitEntry in army)
                {
                    AIMoveExecutorUnit armyUnit = unitEntry;
                    unitEntry.TransportStatus = armyUnit.Location == Executor.Transporter!.Location
                        ? AIMoveExecutorTransportStatus.Transporting
                        : AIMoveExecutorTransportStatus.Boarding;

                    unitEntry.BoardingPoint = MoveControl.Settings.BoardingPoint;
                    unitEntry.ArrivalPoint = new PathStep(Location: MoveControl.Settings.ArrivalPoint, MoveCost: 0);
                    unitEntry.TransportSource = MoveControl.Settings.TransportSource;
                    unitEntry.TransportDestination = MoveControl.Settings.TransportDestination;
                }
            }
            else
            {
                foreach (AIMoveExecutorUnit unit in army)
                {
                    unit.TransportStatus = AIMoveExecutorTransportStatus.Arriving;
                }
            }
        }
        else
        {
            Executor.Status = AIMoveExecutorStatus.Failed;
        }
    }

    private Step _step;

    private void Enter(Step step)
    {
        _step = step;
        ClearDone();
    }

    protected internal override void Restart() => Enter(Step.PlanIdlePaths);

    private enum Step
    {
        PlanIdlePaths,
        MoveArrivingArmies,
        DumpBeforeBoarding,
        MoveTransportedArmy,
        MoveTransporterToDestination,
        MoveBoardersToPoint,
        MoveTransporterToSource,
        LoadWaitingBoarders,
        RunQueuedMoves,
    }
}
