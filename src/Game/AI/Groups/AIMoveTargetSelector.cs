// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.AI.Groups;

// step, targets, settings, buffer, transporter movement table, transporter, control
public sealed class AIMoveTargetSelector : EngineObject
{
    // AIGroup.pas:6375
    public AIMoveTargetSelector(CustomNode? owner) : base(owner)
    {
        _settings = RefCountedInitialization.Run(
            () => new MoveControlSettings(null),
            initialize: built => built.Holder = CreationHolder());
        try
        {
            _targets = new MoveTargetList(null) { Holder = CreationHolder() };
            _bufferedTargets = new MoveTargetList(null) { Holder = CreationHolder() };
            Units = new UnitUserList(null) { Holder = CreationHolder() };
        }
        catch
        {
            RefCountedInitialization.ReleaseOnFailure(_settings);
            throw;
        }
    }

    private Step _step;

    private bool IsDone { get; set; }

    private readonly MoveTargetList _targets;

    public AIMoveTargetSelectorStatus Status { get; private set; }

    private readonly MoveControlSettings _settings;

    public AIMoveTargetSelectorModes Mode { get; set; }

    private readonly MoveTargetList _bufferedTargets;

    private MoveTargetFoundEvent? _targetFound;

    internal void SetTargetFoundHandler(MoveTargetFoundEvent handler) => _targetFound = handler;

    private MovePointTable _transportMovePointTable;

    public MapCoordinate SourceLocation { get; internal set; }
    public AITargetInfo TargetInfo { get; internal set; } = new AITargetInfo();
    public MovePointTable MovePointTable { get; internal set; }

    public int MovePointsMax { get; set; }
    public int MovePointsMin { get; set; }

    private bool _holdsTransporterPin;
    private bool _disposed;
    private Troop? _transporter;

    public UnitUserList Units { get; }

    // Search sets it before the task runs.
    private AIGroupControl _control = null!;

    // AIGroup.pas:6384
    // A second call returns. The child lists null their storage on the first call, and a repeat Clear reads that null.
    public override void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SetTransporter(null);
        _ = _settings.Release();
        _targets.Dispose();
        _bufferedTargets.Dispose();
        Units.Dispose();
        base.Dispose();
    }

    // AIGroup.pas:6393
    public void SetTransporter(Troop? transporter)
    {
        if (ReferenceEquals(_transporter, transporter))
        {
            return;
        }

        if (_transporter is not null)
        {
            Troop outgoing = _transporter;
            bool hadPin = _holdsTransporterPin;
            _holdsTransporterPin = false;
            _transporter = null;
            if (outgoing.IsDisposed)
            {
                if (hadPin)
                {
                    outgoing.DropDisposedHolderPin();
                }
            }
            else if (!hadPin || !outgoing.ReleaseHolderPin())
            {
                _ = outgoing.Release();
            }
        }

        if (transporter is not null)
        {
            _ = transporter.AddRef();
            _transporter = transporter;
            _holdsTransporterPin = transporter.AddHolderPin();
        }
    }

    // AIGroup.pas:6403
    public void Reset()
    {
        Enter(Step.PrepareSearch);
        Status = AIMoveTargetSelectorStatus.Idle;
        _targetFound = null;
        MovePointTable movePointTable = MovePointTable;
        movePointTable.Fill(-1);
        MovePointTable = movePointTable;
        TargetInfo = new AITargetInfo();
        AITargetInfo targetInfo = TargetInfo;
        targetInfo.Player = null;
        TargetInfo = targetInfo;
        MovePointsMax = 250;
        MovePointsMin = 100;
        SetTransporter(null);
        SourceLocation = MapCoordinate.None;
        _targets.Clear();
        Mode = AIMoveTargetSelectorModes.None;
        Units.Clear();
    }

    // AIGroup.pas:6421
    public bool SetupArmy(ArmyHexSprite army, int selection)
    {
        Reset();
        MapCoordinate mapCoordinate = army.MapCoordinate;
        SourceLocation = mapCoordinate;
        Units.AddUnits(army.Army.Units, selection);
        AITargetInfo targetInfo = TargetInfo;
        targetInfo.Player = army.Army.Player;
        TargetInfo = targetInfo;
        if (TargetInfo.Player == PlayerId.Independent)
        {
            AITargetInfo targetInfo2 = TargetInfo;
            targetInfo2.IndependentRelation = (sbyte)army.Army.IndependentRelation;
            TargetInfo = targetInfo2;
        }

        _ = MovePointTable;
        MovePointTable movePointTable = army.Army.CreateMovePointTable(selection);
        MovePointTable = movePointTable;
        return true;
    }

    // AIGroup.pas:6432
    public void SetupTransport(Troop transporter, bool resetSettings)
    {
        if (resetSettings)
        {
            Reset();
        }

        SetTransporter(transporter);
        MovePointsMax = 0;
    }

    // AIGroup.pas:6439
    public void Done()
    {
        MarkDone();
        Status = AIMoveTargetSelectorStatus.Done;
    }

    // AIGroup.pas:6445
    public void TriggerTargetFound(MoveTarget target)
    {
        if (_targetFound is not null)
        {
            bool searchDone = false;
            _targetFound(target, ref searchDone);
            if (searchDone)
            {
                Done();
            }
        }
    }

    // AIGroup.pas:6456
    public bool ProcessBufferedTargets()
    {
        if (_bufferedTargets.Count != 0)
        {
            TriggerTargetFound(_bufferedTargets.GetTarget(0));
            MoveTarget target = _bufferedTargets.GetTarget(0);
            _ = _targets.AddChild(target);
            MoveTarget removedTarget = _bufferedTargets.GetTarget(0);
            _ = _bufferedTargets.RemoveChild(removedTarget);
        }

        return _bufferedTargets.Count != 0 && !IsDone;
    }

    // AIGroup.pas:6467
    public bool ProcessBufferedTransportTargets()
    {
        if (_transporter is null || _transporter.IsDisposed || _transporter.IsRetired)
        {
            SetTransporter(null);
            Done();
            return false;
        }

        if (_bufferedTargets.Count != 0)
        {
            List<int> gaps = [];
            MoveTarget target = _bufferedTargets.GetTarget(0);
            MapCoordinate transporterLocation = _transporter.GetLocation();
            int locationX = transporterLocation.X;
            int locationY = transporterLocation.Y;
            int locationMapLevel = transporterLocation.MapLevel;
            MapCoordinate location = new((sbyte)locationX, (sbyte)locationY, (sbyte)locationMapLevel);
            bool isValid;
            if (ListMovementGaps(GetEngine().StrategicMap, path: target.MovePath, table: MovePointTable, starts: gaps, ends: null) != 0)
            {
                _settings.Reset();
                _settings.Player = TargetInfo.Player;
                _settings.Mode |= MoveModes.LogProcessedMapFields | MoveModes.AI;
                _settings.SetSourcePosition(location);

                _settings.MovePointsMax = MovePointsMax;
                _settings.MovePointTable = _transportMovePointTable;
                int gapIndex = gaps.Count;
                isValid = true;
                while (gapIndex != 0 && isValid)
                {
                    gapIndex -= 1;
                    _settings.ResetState();
                    int positionForLevel = gaps[gapIndex];
                    PathStep stepForLevel = target.MovePath[positionForLevel];
                    int positionForY = gaps[gapIndex];
                    PathStep stepForY = target.MovePath[positionForY];
                    int positionForX = gaps[gapIndex];
                    PathStep stepForX = target.MovePath[positionForX];
                    _settings.SetDestinationPosition(stepForX.Location.X, stepForY.Location.Y, stepForLevel.Location.MapLevel);
                    isValid = GetEngine().StrategicMap.MoveControl.CanMove(_settings, mode: CanMoveModes.Fast) != -1;
                }
            }
            else
            {
                isValid = true;
            }

            if (isValid)
            {
                TriggerTargetFound(target);
                _ = _targets.AddChild(target);
            }

            _ = _bufferedTargets.RemoveChild(target);
        }

        return _bufferedTargets.Count != 0 && !IsDone;
    }

    // AIGroup.pas:6514
    public bool ProcessStates()
    {
        bool mustYield = false;
        AITargetData data;
        bool found;
        int fieldIndex;
        MoveControlSettings settings;
        MapField? field;
        MoveTarget target;
        switch (_step)
        {
            case Step.PrepareSearch:
                if (MovePointsMax != 0)
                {
                    _bufferedTargets.Clear();
                    _settings.Reset();
                    _settings.Player = TargetInfo.Player;
                    _settings.Mode |= MoveModes.LogProcessedMapFields | MoveModes.AI;
                    _settings.SetSourcePosition(SourceLocation);

                    _settings.MovePointsMax = MovePointsMax;
                    _settings.MovePointTable = MovePointTable;
                    _ = _settings.Units.AddUnits(Units.Units);
                    Enter(Step.WalkMoveFields);
                }
                else
                {
                    Enter(Step.PrepareTransportSearch);
                }

                mustYield = false;
                break;
            case Step.WalkMoveFields:
                _ = GetEngine().StrategicMap.MoveControl.Activate(_settings);
                bool processing = true;
                try
                {
                    while (GetEngine().StrategicMap.AIExecutor.ProcessTimeLeft > 0 && processing)
                    {
                        processing = GetEngine().StrategicMap.MoveControl.Process();
                    }
                }
                finally
                {
                    GetEngine().StrategicMap.MoveControl.Deactivate();
                }

                mustYield = processing;
                if (_settings.Status != MoveControlSettingsStatus.Processing)
                {
                    Enter(Step.CollectTargets);
                }

                break;
            case Step.CollectTargets:
                settings = _settings;
                found = false;
                fieldIndex = settings.ProcessedMapFields.Count;
                while (fieldIndex > 0 && !found)
                {
                    fieldIndex -= 1;
                    // The index is below the count, and the move control lists only fields.
                    field = settings.ProcessedMapFields.List[fieldIndex]!;
                    if (field.HasAITarget)
                    {
                        MapCoordinate mapCoordinate = field.MapCoordinate;
                        if (_targets.IndexOfMapCoordinate(mapCoordinate) == -1 && field.GetAITarget(_control, info: TargetInfo, out data))
                        {
                            bool mustStore = false;
                            target = RefCountedInitialization.Run(
                                () => new MoveTarget(null),
                                initialize: built =>
                                {
                                    built.Holder = CreationHolder();
                                    MapCoordinate fieldMapCoordinate = field.MapCoordinate;
                                    built.Location = fieldMapCoordinate;
                                    built.MovePoints = settings.GetMovePoints(field.HexX, field.HexY, field.HexLevel);
                                    built.TransporterId = -1;
                                    built.Data = data;
                                    if (Mode.Contains(AIMoveTargetSelectorModes.CreateMovePaths))
                                    {
                                        built.MovePath = [];
                                        GetEngine().StrategicMap.MoveControl.CalculatePath(_settings, path: built.MovePath, field.HexX, field.HexY, L: field.HexLevel);
                                        mustStore = built.MovePath.Count != 0;
                                    }
                                    else
                                    {
                                        mustStore = true;
                                    }
                                });
                            RefCountedInitialization.HandOffAndRelease(target, handOff: () =>
                            {
                                if (mustStore)
                                {
                                    _ = _bufferedTargets.AddChild(target);
                                }
                            });
                            found = true;
                        }
                    }

                    settings.ProcessedMapFields.Delete(fieldIndex);
                }

                if (_settings.ProcessedMapFields.Count == 0)
                {
                    _bufferedTargets.SortOnMovePoints();
                    Enter(Step.PublishTargets);
                }

                mustYield = false;
                break;
            case Step.PublishTargets:
                if (!ProcessBufferedTargets() && !IsDone && _step == Step.PublishTargets)
                {
                    Enter(Step.PrepareTransportSearch);
                }

                mustYield = false;
                break;
            case Step.PrepareTransportSearch:
                if (_transporter is { IsDisposed: true } or { IsRetired: true })
                {
                    SetTransporter(null);
                }

                if (MovePointsMin > 0 && _transporter is not null)
                {
                    _bufferedTargets.Clear();
                    _settings.Reset();
                    _settings.Player = TargetInfo.Player;
                    _settings.Mode |= MoveModes.LogProcessedMapFields | MoveModes.AI | MoveModes.AvoidArmies;
                    _settings.SetSourcePosition(SourceLocation);

                    _settings.MovePointsMax = MovePointsMin;
                    _settings.MovePointTable = MovePointTable;
                    _ = _settings.Units.AddUnits(Units.Units);
                    _transporter.CreateMovePointTable(out _transportMovePointTable);
                    for (int terrain = 0; terrain <= 15; terrain++)
                    {
                        for (int overlay = -1; overlay <= 11; overlay++)
                        {
                            if (_settings.MovePointTable[terrain][overlay - MovementTables.FirstOverlay] == -1 && _transportMovePointTable[terrain][overlay - MovementTables.FirstOverlay] != -1)
                            {
                                MovePointTable movePointTable = _settings.MovePointTable;
                                movePointTable[terrain][overlay - MovementTables.FirstOverlay] = 8;
                                _settings.MovePointTable = movePointTable;
                            }
                        }
                    }

                    Enter(Step.WalkTransportFields);
                }
                else
                {
                    Done();
                }

                mustYield = false;
                break;
            case Step.WalkTransportFields:
                _ = GetEngine().StrategicMap.MoveControl.Activate(_settings);
                try
                {
                    while (GetEngine().StrategicMap.MoveControl.Process() && GetEngine().StrategicMap.AIExecutor.ProcessTimeLeft > 0)
                    {
                    }
                }
                finally
                {
                    GetEngine().StrategicMap.MoveControl.Deactivate();
                }

                if (_settings.Status != MoveControlSettingsStatus.Processing)
                {
                    Enter(Step.CollectTransportTargets);
                }

                break;
            case Step.CollectTransportTargets:
                if (_transporter is null || _transporter.IsDisposed || _transporter.IsRetired)
                {
                    SetTransporter(null);
                    Done();
                    mustYield = false;
                    break;
                }

                settings = _settings;
                found = false;
                fieldIndex = settings.ProcessedMapFields.Count;
                while (fieldIndex > 0 && !found)
                {
                    fieldIndex -= 1;
                    // The index is below the count, and the move control lists only fields.
                    field = settings.ProcessedMapFields.List[fieldIndex]!;
                    if (field.HasAITarget)
                    {
                        MapCoordinate mapCoordinate = field.MapCoordinate;
                        if (_targets.IndexOfMapCoordinate(mapCoordinate) == -1 && field.GetAITarget(_control, info: TargetInfo, out data) && MovePointTable.CostOf(field.TerrainNumber, overlayIndex: field.OverlayType.ToOriginal() - MovementTables.FirstOverlay) >= 0)
                        {
                            target = RefCountedInitialization.Run(
                                () => new MoveTarget(null),
                                initialize: built =>
                                {
                                    built.Holder = CreationHolder();
                                    MapCoordinate fieldMapCoordinate = field.MapCoordinate;
                                    built.Location = fieldMapCoordinate;
                                    built.MovePoints = settings.GetMovePoints(field.HexX, field.HexY, field.HexLevel);
                                    built.TransporterId = _transporter.UnitId;
                                    built.Data = data;
                                    built.MovePath = [];
                                    GetEngine().StrategicMap.MoveControl.CalculatePath(_settings, path: built.MovePath, field.HexX, field.HexY, L: field.HexLevel);
                                });
                            RefCountedInitialization.HandOffAndRelease(target, handOff: () => _ = _bufferedTargets.AddChild(target));
                            found = true;
                        }
                    }

                    settings.ProcessedMapFields.Delete(fieldIndex);
                }

                if (_settings.ProcessedMapFields.Count == 0)
                {
                    _bufferedTargets.SortOnMovePoints();
                    Enter(Step.PublishTransportTargets);
                }

                mustYield = false;
                break;
            case Step.PublishTransportTargets:
                if (!ProcessBufferedTransportTargets() && !IsDone && _step == Step.PublishTransportTargets)
                {
                    Done();
                }

                break;
            default:
                break;
        }

        return mustYield;
    }

    // AIGroup.pas:6677
    public bool Process()
    {
        try
        {
            bool mustYield = false;
            while (!mustYield && !IsDone && GetEngine().StrategicMap.AIExecutor.ProcessTimeLeft > 0)
            {
                mustYield = ProcessStates();
            }
        }
        catch (Exception error)
        {
            HostLog.DebugFallback(RtlHost.Logger, error: error, location: "AIMoveTargetSelector.Process");
            MarkDone();
        }

        return !IsDone;
    }

    // AIGroup.pas:6690
    public bool Search(AIGroupControl control)
    {
        if (_transporter is { IsDisposed: true } or { IsRetired: true })
        {
            SetTransporter(null);
        }

        if (TargetInfo.Player is not null && _targetFound is not null && SourceLocation != MapCoordinate.None && (MovePointsMax > 0 || (MovePointsMin > 0 && _transporter is not null)))
        {
            Enter(MovePointsMax > 0 ? Step.PrepareSearch : Step.PrepareTransportSearch);
            _control = control;
            Status = AIMoveTargetSelectorStatus.Searching;
            return true;
        }
        else
        {
            return false;
        }
    }

    private static int ListMovementGaps(StrategicMap map, MovePath path, MovePointTable table, List<int> starts, List<int>? ends)
    {
        int index = path.Count - 1;
        int gapCount = 0;
        bool isInGap = false;
        while (index > 1)
        {
            index--;
            MapCoordinate locationForLevel = path[index].Location;
            MapCoordinate locationForY = path[index].Location;
            MapCoordinate locationForX = path[index].Location;
            MapField field = map.MapContainer.GetField(locationForX.X, locationForY.Y, locationForLevel.MapLevel);
            if (table.CostOf(field.TerrainNumber, overlayIndex: field.OverlayType.ToOriginal() - MovementTables.FirstOverlay) == -1)
            {
                if (!isInGap)
                {
                    gapCount++;
                    starts?.Add(index);
                    isInGap = true;
                }
            }
            else if (isInGap)
            {
                ends?.Add(index);
                isInGap = false;
            }
        }
        if (isInGap)
        {
            ends?.Add(1);
        }
        return gapCount;
    }

    public delegate void MoveTargetFoundEvent(MoveTarget target, ref bool searchDone);

    internal void BeginCollectTransportTargets() => Enter(Step.CollectTransportTargets);

    private void Enter(Step step)
    {
        _step = step;
        IsDone = false;
    }

    private void MarkDone() => IsDone = true;

    private enum Step
    {
        PrepareSearch,
        WalkMoveFields,
        CollectTargets,
        PublishTargets,
        PrepareTransportSearch,
        WalkTransportFields,
        CollectTransportTargets,
        PublishTransportTargets,
    }
}

public enum AIMoveTargetSelectorStatus : byte
{
    Idle = 0, Searching = 1, Done = 2, Failed = 3, Invalidated = 4
}
