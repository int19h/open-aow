
using Aow.Game.AI;

using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.World.Movement;

public partial class MoveControl
{
    public void CalculatePath(MovePath path, int x, int y, int mapLevel)
    {
        DelphiAssert.Assert(_status.Contains(Statuses.Activated), message: "Assertion failure", file: @"D:\AoWDev\AoWE\inc\MoveT.PAS", line: 0x7e4f);
        path.Clear();
        if (mapLevel >= Map.MapContainer.LevelCount)
        {
            return;
        }

        SetMapL(Map.MapContainer[mapLevel]);
        MapField? currentField = MapLevel.GetField(x, y);
        int points = Settings.GetMovePoints(currentField.HexX, currentField.HexY, currentField.HexLevel);
        bool hasFailed = points == MovePoints.Unreached;
        MapField? neighbor = null;
        while (currentField is not null && (currentField.HexX != Source.X || currentField.HexY != Source.Y || currentField.HexLevel != Source.MapLevel) && !hasFailed)
        {
            _ = path.AddMapCoordinate(currentField.HexX, currentField.HexY, currentField.HexLevel);
            int cost = _movePoint(currentField, 1);
            bool found = false;
            for (int direction = 1; !found && direction <= 6; direction++)
            {
                neighbor = NeighborField(currentField, direction);
                if (Settings.GetMovePoints(neighbor.HexX, neighbor.HexY, neighbor.HexLevel) != points - cost)
                {
                    continue;
                }

                bool isSource = neighbor.HexX == Source.X && neighbor.HexY == Source.Y && neighbor.HexLevel == Source.MapLevel;
                int over = isSource || (neighbor.FieldFlags & MapField.MoveOverFlag) == 0 ? 1 : neighbor.CanMoveOver(this);
                found = over != 0 && ((currentField.FieldFlags & MapField.MoveOnFlag) == 0 || currentField.CanMoveOn(this, defaultCode: cost, moveOverCode: over) != MovePoints.Impassable);
            }
            MapField? previous;
            if (found)
            {
                // The loop above found the neighbor.
                points = Settings.GetMovePoints(neighbor!.HexX, neighbor.HexY, neighbor.HexLevel);
                previous = neighbor;
            }
            else
            {
                previous = FindSubMoveOrigin(currentField);
                if (previous is not null && path.IndexOfMapCoordinate(previous.HexX, previous.HexY, mapLevel: previous.HexLevel) == -1)
                {
                    points = Settings.GetMovePoints(previous.HexX, previous.HexY, previous.HexLevel);
                    SetMapL(previous.Owner);
                    found = true;
                }
            }
            if (previous is not null && found)
            {
                path.List[path.Count - 1] = path.List[path.Count - 1] with { MoveCost = (sbyte)(Settings.GetMovePoints(currentField.HexX, currentField.HexY, currentField.HexLevel) - points) };
            }

            currentField = previous;
            hasFailed = !found;
        }
        if (hasFailed)
        {
            path.Clear();
        }
        else if (currentField is not null && points == 0)
        {
            _ = path.AddMapCoordinate(currentField.HexX, currentField.HexY, currentField.HexLevel);
        }

        StrategicMap strategicMap = Map.Engine.StrategicMap;
        if (strategicMap.AIExecutor.Status.Contains(AIExecutorStatuses.Executing))
        {
            strategicMap.AIExecutor.UseProcessTime(path.Count);
        }
    }

    private MapField NeighborField(MapField field, int direction)
    {
        XYTableEntry delta = HexGeometry.HexNumberToXYTable[field.HexX & 1][direction];
        return field.Owner.GetField(field.HexX + delta.X, field.HexY + delta.Y);
    }

    public int CalculateMovePointLine(MapField origin, int direction, int moveOverCode)
    {
        int initialOverCode = moveOverCode;
        int count = 0, points = Settings.GetMovePoints(origin.HexX, origin.HexY, origin.HexLevel);
        MapField currentField = origin;
        bool canContinue = true;
        while (canContinue)
        {
            currentField = NeighborField(currentField, direction);
            int cost = _movePoint(currentField, moveOverCode);
            if (cost < 0)
            {
                break;
            }

            points += cost;
            int oldPoints = Settings.GetMovePoints(currentField.HexX, currentField.HexY, currentField.HexLevel);
            if (oldPoints <= points || points > MovePointsLimit)
            {
                break;
            }

            if (Mode.Contains(MoveModes.LogProcessedMapFields) && oldPoints == MovePoints.Unreached)
            {
                _ = _processedMapFields.Add(currentField);
            }

            if (currentField.HexX == Destination.X && currentField.HexY == Destination.Y && currentField.HexLevel == Destination.MapLevel)
            {
                MovePointsLimit = points;
            }

            Settings.SetMovePoints(currentField.HexX, currentField.HexY, currentField.HexLevel, movePoints: points);
            moveOverCode = (currentField.FieldFlags & MapField.MoveOverFlag) == 0 ? 1 : currentField.CanMoveOver(this);

            canContinue = moveOverCode != 0;
            if (canContinue)
            {
                count++;
            }
        }
        Map.FindEngine()?.Hooks.MoveLine?.Invoke(origin.MapCoordinate, direction, initialOverCode, count);
        return count;
    }

    public void ProcessHex(MapField field, int direction, int count)
    {
        _processedCount++;
        int over = (field.FieldFlags & MapField.MoveOverFlag) == 0 ? 1 : field.CanMoveOver(this);
        int left = s_sideDirections[direction][0], right = s_sideDirections[direction][1];
        int leftCount = CalculateMovePointLine(field, direction: left, moveOverCode: over);
        int rightCount = CalculateMovePointLine(field, direction: right, moveOverCode: over);
        // The low byte counts the steps. Adding 0xff sets bit 8 and steps the byte down, so 256 is a finished count.
        if (count.TruncateToByte() != 0)
        {
            ProcessHex(NeighborField(field, direction), direction, count: over == 2 ? count + 0xff : count - 1);
        }

        if (leftCount != 0)
        {
            ProcessHex(NeighborField(field, direction: left), direction: left, count: over == 2 ? leftCount + 0xff : leftCount - 1);
        }

        if (rightCount != 0)
        {
            ProcessHex(NeighborField(field, direction: right), direction: right, count: over == 2 ? rightCount + 0xff : rightCount - 1);
        }

        if ((count & 0b0001_0000_0000) != 0)
        {
            int opposite = OppositeDirections[direction];
            left = s_sideDirections[opposite][0];
            right = s_sideDirections[opposite][1];
            leftCount = CalculateMovePointLine(field, direction: left, moveOverCode: over);
            rightCount = CalculateMovePointLine(field, direction: right, moveOverCode: over);
            if (leftCount != 0)
            {
                ProcessHex(NeighborField(field, direction: left), direction: left, count: leftCount - 1);
            }

            if (rightCount != 0)
            {
                ProcessHex(NeighborField(field, direction: right), direction: right, count: rightCount - 1);
            }
        }
        if ((field.FieldFlags & MapField.MoveExclusiveFlag) != 0)
        {
            field.MoveExclusive(this);
        }
    }
}
