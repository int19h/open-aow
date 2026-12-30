using Aow.Game.World.Map;

namespace Aow.Game.World.Movement;

public partial class MoveControl
{
    // One of the two ways round a gap: the field that it reached, the direction of its next look, the points so
    // far, the move over the last field, and if it still goes on and found the end of a gap.
    private readonly record struct WayRound(MapField Field, int Direction, int Points, int Over, bool IsActive, bool IsFound)
    {
        // Equals and GetHashCode throw so no comparison takes an identity hash of the field on the game thread (issue 417).
        public bool Equals(WayRound other)
            => throw new NotSupportedException("WayRound does not support value equality or identity hashing (issue 417).");

        public override int GetHashCode()
            => throw new NotSupportedException("WayRound does not support identity hashing on the game thread (issue 417).");
    }

    // MoveT.PAS:1687. Resolve native field offsets through hex neighbors.
    // The cost of the way round the gap, and the gap at whose end the way comes back to the direct route.
    public (int Points, int GapIndex) CalculateTurnAroundMovePoints(int gapIndex)
    {
        MapCoordinate start = GapStarts[gapIndex];
        MapField startField = MapLevel.GetField(start.X, start.Y);
        WayRound begin = new(startField, Direction: start.MapLevel, Points: 0, Over: startField.CanMoveOver(this), IsActive: true, IsFound: false);
        WayRound right = begin;
        WayRound left = begin;
        bool done = false;
        int index = gapIndex;
        while (!done)
        {
            if (right.IsActive)
            {
                right = Step(isRight: true, way: right, isOtherActive: left.IsActive);
            }

            if (left.IsActive)
            {
                left = Step(isRight: false, way: left, isOtherActive: right.IsActive);
            }
        }
        return (left.IsFound ? left.Points : right.IsFound ? right.Points : MovePoints.Impassable, index);

        WayRound Step(bool isRight, WayRound way, bool isOtherActive)
        {
            (MapField currentField, int direction, int total, int over, bool isActive, bool found) = way;
            int attempts = 0, points, nextOver;
            MapField next;
            do
            {
                next = NeighborField(currentField, direction);
                points = _movePoint(next, over);
                nextOver = 1;
                if (points >= 0 && (next.FieldFlags & MapField.MoveOverFlag) != 0 &&
                    (next.HexX != Destination.X || next.HexY != Destination.Y))
                {
                    nextOver = next.CanMoveOver(this);
                    if (nextOver == 0)
                    {
                        points = MovePoints.Impassable;
                    }
                }
                direction += isRight ? 1 : -1;
                if (direction > HexGeometry.NeighborCount)
                {
                    direction = 1;
                }

                if (direction == 0)
                {
                    direction = HexGeometry.NeighborCount;
                }

                attempts++;
            } while (points < 0 && attempts <= HexGeometry.NeighborCount);
            direction += (isRight ? -1 : 1) * (over == 2 ? HexGeometry.NeighborCount / 2 : 2);
            if (direction <= 0)
            {
                direction += HexGeometry.NeighborCount;
            }

            if (direction > HexGeometry.NeighborCount)
            {
                direction -= HexGeometry.NeighborCount;
            }

            over = nextOver == 2 ? 2 : 1;
            total += points;
            currentField = next;
            if ((isRight ? total <= MovePointsLimit : total < MovePointsLimit) && points >= 0)
            {
                int end = GapEnds.IndexOfXY(currentField.HexX, currentField.HexY);
                if (end != -1 && end >= index)
                {
                    index = end;
                    found = true;
                    done = true;
                    isActive = false;
                }
                if (currentField.HexX == start.X && currentField.HexY == start.Y)
                {
                    isActive = false;
                    if (!isOtherActive)
                    {
                        done = true;
                    }
                }
            }
            else
            {
                isActive = false;
                if (!isOtherActive)
                {
                    done = true;
                }
            }

            return new WayRound(currentField, direction, Points: total, over, isActive, IsFound: found);
        }
    }
}
