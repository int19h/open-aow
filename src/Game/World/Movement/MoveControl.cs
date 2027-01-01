// Translated from AoWE.pas.
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

using Aow.Game.Draw;

using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;

using Aow.Rtl;
using Aow.Rtl.Host;

using static Aow.Rtl.DelphiAssert;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.World.Movement;

// map, status, player, mode, source, destination, map level, processed count, move limit, move
// table, processed fields, army, selection, move data, callback, field offsets, point offsets,
// gap endpoints, direct route, exploration mask, settings
public partial class MoveControl(GameMap owner)
{
    public GameMap Map { get; init; } = owner;

    private Statuses _status;

    public PlayerId? Player { get; private set; } = PlayerId.Independent;
    public MoveModes Mode { get; private set; }

    private MapCoordinate Source { get; set; }

    public MapCoordinate Destination { get; set; }

    // The level that the move works on. Activate and each submove set it, and Clear drops it. SetupMove
    // checks it with MapLevelOrNull.
    [AllowNull]
    public MapLevel MapLevel { get; set; }
    public MapLevel? MapLevelOrNull => MapLevel;

    private int _processedCount;

    public int MovePointsLimit { get; set; }

    public MovePointTable MovePointTable { get; private set; }

    // Activate takes it from the settings of the move, and only the steps of an active move read it.
    private List<MapField> _processedMapFields = null!;

    public ArmyHexSprite? ArmyHexSprite { get; private set; }
    public TroopSelection SelectedUnits { get; private set; }
    public ArmyHexSprite? TransporterArmy { get; private set; }

    // Activate chooses the cost of a step.
    private Func<MapField, int, int> _movePoint = null!;

    internal void SetMovePointHandler(Func<MapField, int, int> handler) => _movePoint = handler;

    private readonly int[][] _fieldOffsets = [new int[HexGeometry.HexNumberToXYTable[0].Length], new int[HexGeometry.HexNumberToXYTable[0].Length]];
    private readonly int[][] _pointOffsets = [new int[HexGeometry.HexNumberToXYTable[0].Length], new int[HexGeometry.HexNumberToXYTable[0].Length]];

    public MapCoordinateList GapStarts { get; init; } = [];
    public MapCoordinateList GapEnds { get; init; } = [];

    private readonly MapCoordinateList _directRoute = [];
    private int _exploredMask;

    // Activate takes them and Deactivate gives them back. Every step of a move runs in between.
    [AllowNull]
    public MoveControlSettings Settings { get; set; }

    // MoveT.PAS:474
    public virtual bool SetupMove()
    {
        _processedCount = 0;
        Settings.ClearMovePoints();
        Settings.SubMoves.Clear();
        Settings.SubMoveIndex = 0;
        Settings.Path.Clear();
        if (Mode.Contains(MoveModes.LogProcessedMapFields))
        {
            Settings.ProcessedMapFields.Clear();
            Settings.ProcessedMapFields.Capacity = 4_096;
        }

        // The original bounds Y by the width too (deviations.md section 127).
        if (!(MapLevelOrNull is not null && Source.X >= 0 && Source.X < MapLevel.Width && Source.Y >= 0 && Source.Y < (GateSwitches.EmulateOriginalBugs ? MapLevel.Width : MapLevel.Height)))
        {
            // { Preserve the original assertion diagnostic. }
            Assert(false, message: "Invalid settings (TMoveControl)", file: "D:\\AoWDev\\AoWE\\inc\\MoveT.PAS", line: 32187);
        }

        if ((Settings.Source.X != Settings.Destination.X || Settings.Source.Y != Settings.Destination.Y || Settings.Source.MapLevel != Settings.Destination.MapLevel) && (!Destination.IsPlaced || ValidLocation(Destination.X, Destination.Y, mapLevel: Destination.MapLevel)))
        {
            Settings.SetupLevel(Settings.Source.MapLevel);
            if (Settings.Destination.MapLevel != MapCoordinate.None.MapLevel)
            {
                Settings.SetupLevel(Settings.Destination.MapLevel);
            }

            if (Source.MapLevel == Destination.MapLevel && MovePointsLimit > 40 && Destination.IsPlaced)
            {
                MovePointsLimit = GetMovePointsCostFast(Source.X, Source.Y, Destination.X, Destination.Y);
                if (MovePointsLimit == MovePoints.Impassable || MovePointsLimit > Settings.MovePointsMax)
                {
                    MovePointsLimit = Settings.MovePointsMax;
                }

                Map.Engine.StrategicMap.AIExecutor.UseProcessTime(MovePointsLimit);
            }

            Settings.SetMovePoints(Source.X, Source.Y, Source.MapLevel, movePoints: 0);
            MapField field = MapLevel.GetField(Source.X, Source.Y);
            if (Mode.Contains(MoveModes.LogProcessedMapFields))
            {
                _processedMapFields.Add(field);
            }

            PathFindingStep pathFindingStep = SetupSubMove(field, origin: null);
            if ((field.FieldFlags & MapField.MoveExclusiveFlag) != 0)
            {
                field.MoveExclusive(this);
            }

            pathFindingStep.Owner = Settings.SubMoves;
            Map.Engine.StrategicMap.AIExecutor.UseProcessTime(100);
        }
        else
        {
            Settings.SetupLevel(Settings.Source.MapLevel);
            Settings.SetMovePoints(Source.X, Source.Y, Source.MapLevel, movePoints: 0);
            Settings.Status = MoveControlSettingsStatus.Processed;
        }

        return true;
    }

    // MoveT.PAS:1515
    public virtual void ProcessMove(MoveControlSettings settings)
    {
        if (settings.Source.X != settings.Destination.X || settings.Source.Y != settings.Destination.Y || settings.Source.MapLevel != settings.Destination.MapLevel)
        {
            if (Activate(settings))
            {
                try
                {
                    Assert(settings.Engine.Demo || settings.Status != MoveControlSettingsStatus.Processed, message: "", file: "MoveT.PAS", line: 1541);
                    do
                    {
                    }
                    while (!!Process());
                    if (Destination.IsPlaced)
                    {
                        CalculatePath(settings.Path, Destination.X, Destination.Y, Destination.MapLevel);
                        if (settings.Path.Count == 0)
                        {
                            settings.Status = MoveControlSettingsStatus.Failed;
                        }
                    }
                }
                finally
                {
                    Deactivate();
                }
            }
        }
        else
        {
            settings.Path.Clear();
            _ = settings.Path.AddMapCoordinate(settings.Source.X, settings.Source.Y, settings.Source.MapLevel);
            settings.Status = MoveControlSettingsStatus.Processed;
        }
    }

    // MoveT.PAS:299
    public int DefaultMoveOnMovePointProc(MapField mapField, int moveOverCode)
    {
        int overlay = mapField.OverlayType.ToOriginal();
        int points = MovePointTable.CostOf(mapField.TerrainNumber, overlayIndex: overlay - MovementTables.FirstOverlay);
        if ((mapField.FieldFlags & MapField.MoveOnFlag) != 0)
        {
            points = mapField.CanMoveOn(this, defaultCode: points, moveOverCode);
        }

        return points;
    }

    // MoveT.PAS:308
    public MapField? FindSubMoveOrigin(MapField mapField)
    {
        int best = MovePoints.Unreached;
        MapField? result = null;
        int i = 0;
        MoveControlSettings settings = Settings;
        while (i < settings.SubMoves.Count)
        {
            PathFindingStep pathFindingStep = settings.SubMoves[i];
            if (mapField.HexX == pathFindingStep.Location.X && mapField.HexY == pathFindingStep.Location.Y && mapField.HexLevel == pathFindingStep.Location.MapLevel)
            {
                int points = settings.GetMovePoints(pathFindingStep.Origin.X, pathFindingStep.Origin.Y, pathFindingStep.Origin.MapLevel);
                if (points <= best)
                {
                    // { After pushing L, the original stack slot holds Self, not Result. }
                    result = Map.MapContainer.GetField(pathFindingStep.Origin.X, pathFindingStep.Origin.Y, pathFindingStep.Origin.MapLevel);
                    best = points;
                }
            }

            i += 1;
        }

        return result;
    }

    // MoveT.PAS:430
    public bool ValidLocation(int x, int y, int mapLevel)
    {
        MapField field = Map.MapContainer.GetField(x, y, mapLevel);
        return _movePoint(field, 1) >= 0;
    }

    // MoveT.PAS:437
    public void ExecuteExternalMove(MapField source, MapField target, int movePoints)
    {
        int canMoveOver = source.CanMoveOver(this);
        int points = _movePoint(target, canMoveOver);
        if (points >= 0)
        {
            Settings.SetupLevel(target.HexLevel);
            if (movePoints == -1)
            {
                points += Settings.GetMovePoints(source.HexX, source.HexY, source.HexLevel);
            }
            else
            {
                points = Settings.GetMovePoints(source.HexX, source.HexY, source.HexLevel) + movePoints;
            }

            int previous = Settings.GetMovePoints(target.HexX, target.HexY, target.HexLevel);
            if (points < previous && points <= MovePointsLimit)
            {
                MapCoordinate mapCoordinate = target.MapCoordinate;
                int index = Settings.SubMoves.IndexOfMapCoordinate(mapCoordinate);
                if (index > Settings.SubMoveIndex)
                {
                    Settings.SubMoves.Delete(index);
                }

                if (Mode.Contains(MoveModes.LogProcessedMapFields) && previous == MovePoints.Unreached)
                {
                    _processedMapFields.Add(target);
                }

                Settings.SetMovePoints(target.HexX, target.HexY, target.HexLevel, movePoints: points);
                if (target.HexX == Destination.X && target.HexY == Destination.Y && target.HexLevel == Destination.MapLevel)
                {
                    MovePointsLimit = points;
                }

                PathFindingStep pathFindingStep;
                if ((target.FieldFlags & MapField.MoveOverFlag) == 0 || target.CanMoveOver(this) != 0)
                {
                    pathFindingStep = SetupSubMove(target, origin: source);
                    if ((target.FieldFlags & MapField.MoveExclusiveFlag) != 0)
                    {
                        target.MoveExclusive(this);
                    }

                    pathFindingStep.Owner = Settings.SubMoves;
                }
                else
                {
                    pathFindingStep = new PathFindingStep(null) { Holder = Map };
                    MapCoordinate targetMapCoordinate = target.MapCoordinate;
                    pathFindingStep.Location = targetMapCoordinate;
                    MapCoordinate sourceMapCoordinate = source.MapCoordinate;
                    pathFindingStep.Origin = sourceMapCoordinate;
                    pathFindingStep.Owner = Settings.SubMoves;
                }
            }
        }
    }

    // MoveT.PAS:1257
    public PathFindingStep SetupSubMove(MapField mapField, MapField? origin)
    {
        PathFindingStep pathFindingStep = new(null) { Holder = Map };
        MapCoordinate mapCoordinate = mapField.MapCoordinate;
        pathFindingStep.Location = mapCoordinate;
        int overCode;
        if (origin is not null)
        {
            MapCoordinate originMapCoordinate = origin.MapCoordinate;
            pathFindingStep.Origin = originMapCoordinate;
            overCode = (mapField.FieldFlags & MapField.MoveOverFlag) == 0 ? 1 : mapField.CanMoveOver(this);
        }
        else
        {
            overCode = 1;
        }

        if (overCode != 0)
        {
            int direction;
            if (Settings.Destination.IsPlaced)
            {
                direction = HexGeometry.DeltaHexToHexDirection(mapField.HexX, mapField.HexY, Settings.Destination.X, Settings.Destination.Y);
                if (direction == 0)
                {
                    direction = 1;
                }
            }
            else
            {
                direction = 1;
            }

            int count;
            int hexDirection;
            for (int i = 0; i < s_oddDirections[direction - 1].Length; i++)
            {
                hexDirection = s_oddDirections[direction - 1][i];
                count = CalculateMovePointLine(mapField, direction: hexDirection, moveOverCode: overCode);
                if (count != 0)
                {
                    pathFindingStep.AddMovePointLine(hexDirection, count);
                }
            }

            for (int i = 0; i < s_evenDirections[direction - 1].Length; i++)
            {
                hexDirection = s_evenDirections[direction - 1][i];
                count = CalculateMovePointLine(mapField, direction: hexDirection, moveOverCode: overCode);
                if (count != 0)
                {
                    pathFindingStep.AddMovePointLine(hexDirection, count);
                }
            }
        }

        return pathFindingStep;
    }

    // MoveT.PAS:1295
    public bool ProcessSubMove(PathFindingStep pathFindingStep)
    {
        if (pathFindingStep.MovePointLines.Count != 0)
        {
            Settings.SetupLevel(pathFindingStep.Location.MapLevel);
            SetMapL(Map.MapContainer[pathFindingStep.Location.MapLevel]);
            int direction = pathFindingStep.MovePointLines[0].Direction;
            int count = pathFindingStep.MovePointLines[0].Count;
            (int x, int y) = HexGeometry.CenterHexNumberToHex(pathFindingStep.Location.X, pathFindingStep.Location.Y, hexNumber: direction);
            pathFindingStep.MovePointLines.RemoveAt(0);
            int processed = _processedCount;
            ProcessHex(MapLevel.GetField(x, y), direction, count: count - 1);
            processed = _processedCount - processed;
            Map.Engine.StrategicMap.AIExecutor.UseProcessTime(Round((double)((double)processed / 430) * 1_000));
        }

        return pathFindingStep.MovePointLines.Count == 0;
    }

    // MoveT.PAS:1315
    public bool Process()
    {
        Assert(_status.Contains(Statuses.Activated), message: "", file: "MoveT.PAS", line: 1339);
        switch (Settings.Status)
        {
            case MoveControlSettingsStatus.Idle:
                _ = SetupMove();
                Settings.Status = MoveControlSettingsStatus.Processing;
                break;
            case MoveControlSettingsStatus.Processing:
                int count = Settings.SubMoves.Count;
                if (Settings.SubMoveIndex < count)
                {
                    if (ProcessSubMove(Settings.SubMoves[Settings.SubMoveIndex]))
                    {
                        Settings.SubMoveIndex += 1;
                    }
                }

                int fSubMovesCount = Settings.SubMoves.Count;
                if (Settings.SubMoveIndex >= fSubMovesCount)
                {
                    Settings.Status = MoveControlSettingsStatus.Processed;
                }

                break;
            case MoveControlSettingsStatus.Processed:
            case MoveControlSettingsStatus.Failed:
            default:
                break;
        }

        return Settings.Status is not MoveControlSettingsStatus.Processed and not MoveControlSettingsStatus.Failed;
    }

    // MoveT.PAS:1436
    public void CalculatePath(MoveControlSettings settings, MovePath path, int x, int y, int mapLevel)
    {
        _ = Activate(settings);
        try
        {
            CalculatePath(path, x, y, mapLevel);
        }
        finally
        {
            Deactivate();
        }
    }

    // MoveT.PAS:1443
    public int ExploredOnlyMoveOnMovePointProc(MapField mapField, int moveOverCode)
    {
        int points;
        if ((mapField.FieldFlags & _exploredMask) != 0)
        {
            points = MovePointTable.CostOf(mapField.TerrainNumber, overlayIndex: mapField.OverlayType.ToOriginal() - MovementTables.FirstOverlay);
            if ((mapField.FieldFlags & MapField.MoveOnFlag) != 0)
            {
                points = mapField.CanMoveOn(this, defaultCode: points, moveOverCode);
            }
        }
        else
        {
            points = MovePoints.Impassable;
        }

        return points;
    }

    // MoveT.PAS:1504
    public void Deactivate()
    {
        if (_status.Contains(Statuses.Activated))
        {
            _status &= ~Statuses.Activated;
            if (Settings.Status == MoveControlSettingsStatus.Processing)
            {
                Settings.MovePointsLimit = MovePointsLimit;
            }

            Settings = null;

            // Only an active search asks the fields about its army. The control lives as long as the map, and the army
            // can die in the battle that the move leads to.
            ArmyHexSprite = null;
            SelectedUnits = default;
            TransporterArmy = null;
        }
    }

    // MoveT.PAS:1559
    public int CanMove(MoveControlSettings settings, CanMoveModes mode)
    {
        int points;
        if (settings.Source.X != settings.Destination.X || settings.Source.Y != settings.Destination.Y || settings.Source.MapLevel != settings.Destination.MapLevel)
        {
            settings.ResetState();
            if (Activate(settings))
            {
                points = MovePoints.Impassable;
                try
                {
                    if (!Destination.IsPlaced || ValidLocation(Destination.X, Destination.Y, mapLevel: Destination.MapLevel))
                    {
                        if (Source.MapLevel == Destination.MapLevel && mode.Contains(CanMoveModes.Fast))
                        {
                            points = GetMovePointsCostFast(Source.X, Source.Y, Destination.X, Destination.Y);
                        }

                        if (points == MovePoints.Impassable && mode.Contains(CanMoveModes.Exact))
                        {
                            do
                            {
                            }
                            while (!!Process());
                            points = Settings.GetMovePoints(Destination.X, Destination.Y, Destination.MapLevel);
                            if (points == MovePoints.Unreached)
                            {
                                points = MovePoints.Impassable;
                            }
                        }
                    }
                }
                finally
                {
                    Deactivate();
                }
            }
            else
            {
                points = MovePoints.Impassable;
            }
        }
        else
        {
            points = 0;
        }

        return points;
    }

    // MoveT.PAS:1589
    public bool ValidPath(MoveControlSettings settings, MovePath path)
    {
        bool valid = true;
        int i = path.Count - 2;
        int points = 0;
        settings.MovePointsMax = path.PositionToMovePoints(0);
        ProcessMove(settings);
        while (i > 0 && valid)
        {
            points += path[i].MoveCost;
            PathStep stepForLevel = path[i];
            PathStep pathItem = path[i];
            valid = points == settings.GetMovePoints(path[i].Location.X, pathItem.Location.Y, stepForLevel.Location.MapLevel);
            i -= 1;
        }

        return valid;
    }

    // MoveT.PAS:1608
    public void CalculateGaps(int sourceX, int sourceY, int destinationX, int destinationY)
    {
        bool clear = true;
        GapStarts.Count = 0;
        GapEnds.Count = 0;
        _directRoute.Count = 0;
        int overCode = 1;
        _ = _directRoute.AddMapCoordinate(sourceX.TruncateToSByte(), sourceY.TruncateToSByte(), 0);
        int x = 0;
        int y = 0;
        int direction = 0;
        while (sourceX != destinationX || sourceY != destinationY)
        {
            if (sourceX == destinationX)
            {
                if (sourceY > destinationY)
                {
                    direction = 1;
                    x = sourceX;
                    y = sourceY - 1;
                }
                else
                {
                    if (sourceY < destinationY)
                    {
                        direction = 4;
                        x = sourceX;
                        y = sourceY + 1;
                    }
                }
            }
            else
            {
                if ((sourceX & 1) == 0)
                {
                    if (sourceX > destinationX)
                    {
                        if (sourceY > destinationY)
                        {
                            direction = 6;
                            x = sourceX - 1;
                            y = sourceY - 1;
                        }
                        else
                        {
                            direction = 5;
                            x = sourceX - 1;
                            y = sourceY;
                        }
                    }
                    else
                    {
                        if (sourceY > destinationY)
                        {
                            direction = 2;
                            x = sourceX + 1;
                            y = sourceY - 1;
                        }
                        else
                        {
                            direction = 3;
                            x = sourceX + 1;
                            y = sourceY;
                        }
                    }
                }
                else
                {
                    if (sourceX > destinationX)
                    {
                        if (sourceY < destinationY)
                        {
                            direction = 5;
                            x = sourceX - 1;
                            y = sourceY + 1;
                        }
                        else
                        {
                            direction = 6;
                            x = sourceX - 1;
                            y = sourceY;
                        }
                    }
                    else
                    {
                        if (sourceY < destinationY)
                        {
                            direction = 3;
                            x = sourceX + 1;
                            y = sourceY + 1;
                        }
                        else
                        {
                            direction = 2;
                            x = sourceX + 1;
                            y = sourceY;
                        }
                    }
                }
            }

            MapField field = MapLevel.GetField(x, y);
            int points = _movePoint(field, overCode);
            if (points >= 0)
            {
                if ((field.FieldFlags & MapField.MoveOverFlag) != 0 && (x != destinationX || y != destinationY))
                {
                    overCode = field.CanMoveOver(this);
                    if (overCode == 0)
                    {
                        points = MovePoints.Impassable;
                        overCode = 1;
                    }
                }
                else
                {
                    overCode = 1;
                }
            }

            if (points < 0)
            {
                if (clear)
                {
                    _ = GapStarts.AddMapCoordinate(sourceX.TruncateToSByte(), sourceY.TruncateToSByte(), direction.TruncateToSByte());
                    clear = false;
                    overCode = 1;
                }
            }
            else
            {
                if (!clear)
                {
                    _ = GapEnds.AddMapCoordinate(x.TruncateToSByte(), y.TruncateToSByte(), -1);
                    clear = true;
                }
            }

            sourceX = x;
            sourceY = y;
            _ = _directRoute.AddMapCoordinate(sourceX.TruncateToSByte(), sourceY.TruncateToSByte(), points.TruncateToSByte());
        }

        if (!clear)
        {
            _ = GapEnds.AddMapCoordinate(destinationX.TruncateToSByte(), destinationY.TruncateToSByte(), -1);
        }
    }

    // MoveT.PAS:1815
    public int GetMovePointsCostFast(int sourceX, int sourceY, int destinationX, int destinationY)
    {
        int i = 1;
        int points = 0;
        CalculateGaps(sourceX, sourceY, destinationX, destinationY);
        while (i < _directRoute.Count && points != MovePoints.Impassable)
        {
            int cost = _directRoute[i].MapLevel;
            if (cost < 0)
            {
                MapCoordinate routeCoordinateForY = _directRoute[i - 1];
                MapCoordinate fDirectRouteItem = _directRoute[i - 1];
                int gapIndex = GapStarts.IndexOfXY(fDirectRouteItem.X, routeCoordinateForY.Y);
                (cost, gapIndex) = CalculateTurnAroundMovePoints(gapIndex);
                if (cost != MovePoints.Impassable)
                {
                    points += cost;
                    MapCoordinate fGapEndsItem = GapEnds[gapIndex];
                    MapCoordinate gapEndForX = GapEnds[gapIndex];
                    i = _directRoute.IndexOfXY(gapEndForX.X, fGapEndsItem.Y);
                }
                else
                {
                    points = MovePoints.Impassable;
                }
            }
            else
            {
                points += cost;
            }

            i += 1;
        }

        return points;
    }

    private static ReadOnlySpan<int> OppositeDirections => [0, 4, 5, 6, 1, 2, 3];

    private static readonly ImmutableArray<ImmutableArray<int>> s_sideDirections = [[-1, -1], [6, 2], [1, 3], [2, 4], [3, 5], [4, 6], [5, 1]];
    private static readonly ImmutableArray<ImmutableArray<byte>> s_oddDirections = [[1, 3, 5], [3, 1, 5], [3, 5, 1], [5, 3, 1], [5, 1, 3], [1, 5, 3]];
    private static readonly ImmutableArray<ImmutableArray<byte>> s_evenDirections = [[2, 4, 6], [4, 2, 6], [4, 6, 2], [6, 4, 2], [6, 2, 4], [2, 6, 4]];

    [Flags]
    public enum Statuses : byte
    {
        None = 0,
        Activated = 1 << 0,
    }
}
