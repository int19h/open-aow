using Aow.Game.Combat;

using Aow.Game.World.Map;

using Aow.Game.World.Terrain;

using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Draw;

internal static class EffectPaths
{
    // Degrees in one turn. Arcs, swarms and the picture draws use this bound.
    internal const int FullCircleDegrees = 360;

    internal static void MakeLinePath(int startX, int startY, int endX, int endY, int steps, Point3DList list)
    {
        if (steps < 2)
        {
            steps = 2;
        }

        for (int step = 0; step <= steps - 1; step++)
        {
            Point3D point = new();
            list.Add(point);
            point.X = startX + ((endX - startX) * step / (steps - 1));
            point.Y = startY + ((endY - startY) * step / (steps - 1));
        }
    }

    internal static void MakeSwarmPath(int step, int radius, int phase, int angle, int x, int y, SwarmDirection direction, Point3DList list)
    {
        int total = 0;
        do
        {
            float radians = (float)((double)(angle * Math.PI) / 180);
            int phaseAngle = (phase + angle) % 180;
            float pointRadius = phaseAngle switch
            {
                >= 0 and <= 89 => (float)((double)((double)((double)phaseAngle / 90 * ((double)phaseAngle / 90)) * radius) + radius),
                _ => (float)((double)((double)((double)(180 - phaseAngle) / 90 * ((double)(180 - phaseAngle) / 90)) * radius) + radius),
            };
            Point3D point = new()
            {
                X = Round((double)Math.Sin(radians) * pointRadius) + x,
                Y = Round((double)Math.Cos(radians) * pointRadius) + y
            };
            list.Add(point);
            switch (direction)
            {
                case SwarmDirection.Forward:
                    angle += step;
                    if (angle >= FullCircleDegrees)
                    {
                        angle -= FullCircleDegrees;
                    }

                    break;
                case SwarmDirection.Backward:
                    angle -= step;
                    // { sic: tests 360 instead of 0, so the angle is never wrapped back }
                    if (angle < FullCircleDegrees)
                    {
                        angle += FullCircleDegrees;
                    }

                    break;
                default:
                    break;
            }

            total += step;
        }
        while (!(total >= FullCircleDegrees));
    }

    internal static void MakeLightningPath(int startX, int startY, int endX, int endY, Point3DList list, GameEngine engine)
    {
        int previousX = startX;
        int previousY = startY;
        float angle = GetAngle(startX, startY, endX, endY);
        float segmentAngle = angle;
        int length = Round(Math.Sqrt(((endX - startX) * (endX - startX)) + ((endY - startY) * (endY - startY))));
        int distance = 0;
        int segmentLength = engine.Random.Next(15) + 5;
        while (distance + segmentLength < length)
        {
            // The jitter changes the projected segment, the loop count and the later draw count.
            segmentAngle = (double)segmentAngle > angle ? (float)((double)angle - double.DegreesToRadians(engine.Random.Next(40) + 40)) : (float)((double)angle + double.DegreesToRadians(engine.Random.Next(40) + 40));

            double lineCosine = Math.Cos(angle);
            double segmentCosine = Math.Cos(segmentAngle);
            int nextX = startX - Round((double)lineCosine * distance) - Round((double)segmentCosine * segmentLength);
            double lineSine = Math.Sin(angle);
            double segmentSine = Math.Sin(segmentAngle);
            int nextY = startY - Round((double)lineSine * distance) - Round((double)segmentSine * segmentLength);
            MakeLinePath(previousX, previousY, nextX, nextY, steps: segmentLength, list);
            previousX = nextX;
            previousY = nextY;
            segmentLength = Math.Abs(Round((double)Math.Cos((double)segmentAngle - angle) * segmentLength));
            distance += segmentLength;
            segmentLength = engine.Random.Next(15) + 5;
        }

        MakeLinePath(previousX, previousY, endX, endY, steps: length - distance, list);
        int count = list.Count;
        list[count - 1].Z = 1;
    }

    internal static void MakeArcPath(int x, int y, int angle, float z, float speed, float verticalSpeed, float gravity, Point3DList list)
    {
        float arcX = x;
        float arcY = y;
        float deltaX = (float)((double)Math.Cos(angle) * speed);
        float deltaY = (float)((double)Math.Sin(angle) * speed);
        if ((double)gravity > 0)
        {
            while ((double)z >= 0)
            {
                Point3D point = new()
                {
                    X = Round(arcX),
                    Y = Round(arcY),
                    Z = Round(z)
                };
                list.Add(point);
                arcX = (float)((double)arcX + deltaX);
                arcY = (float)((double)arcY + deltaY);
                verticalSpeed = (float)((double)verticalSpeed - gravity);
                z = (float)((double)z + verticalSpeed);
            }
        }
    }

    internal static void MakeArcPathXY(int startX, int startY, int endX, int endY, int stepSize, int height, Point3DList list)
    {
        int step = 0;
        int deltaX = Math.Abs(endX - startX);
        int deltaY = Math.Abs(endY - startY);
        int steps = (deltaX + deltaY) / stepSize;
        if (steps < 2)
        {
            steps = 2;
        }

        while (step <= steps)
        {
            Point3D point = new();
            list.Add(point);
            point.X = startX + ((endX - startX) * step / steps);
            point.Y = startY + ((endY - startY) * step / steps);
            double pi = Math.PI;
            point.Z = Round((double)Math.Sin((double)(step * pi) / steps) * height);
            step += 1;
        }
    }

    internal static float GetAngle(int startX, int startY, int endX, int endY)
    {
        float result = startX == endX ? (float)(Math.PI / 2) : (float)Math.Atan((double)(endY - startY) / (endX - startX));
        if (endX > startX)
        {
            return (float)((double)result + Math.PI);
        }
        else
        {
            if (startY < endY && endX == startX)
            {
                return (float)((double)result + Math.PI);
            }
        }

        return result;
    }

    internal static void CreateFire(int chance, int hexX, int hexY, GameEngine engine)
    {
        CombatMap combatMap = engine.CombatMap;
        if (combatMap.MapContainer[0].GetField(hexX, hexY).TerrainNumber != TerrainType.Border.ToOriginal())
        {
            if (combatMap.MapContainer[0].GetField(hexX, hexY).FindOwnedChild(CombatFire.ClassId) is null)
            {
                if (engine.StrategicMap.Random(100) < chance)
                {
                    bool canBurn = false;
                    if (engine.CombatMap.MapContainer[0].GetField(hexX, hexY).GetDecorationType() is 9 or 1 or 2 or 3)
                    {
                        canBurn = true;
                    }
                    else
                    {
                        CombatMap engineCombatMap = engine.CombatMap;
                        CombatImageLibraryTerrain? terrain = engineCombatMap.MapContainer[0].GetField(hexX, hexY).FindOwnedChild<CombatImageLibraryTerrain>(CombatImageLibraryTerrain.ClassId);
                        if (terrain is not null)
                        {
                            if (terrain.BurnValue > 0)
                            {
                                canBurn = true;
                            }
                        }

                        CityWall? wall = engineCombatMap.MapContainer[0].GetField(hexX, hexY).FindOwnedChild<CityWall>(CityWall.ClassId);
                        if (wall is not null)
                        {
                            if (wall.WallType == (int)WallType.Wood)
                            {
                                if (wall.HitPoints > 0)
                                {
                                    canBurn = true;
                                }
                            }
                        }
                    }

                    if (canBurn)
                    {
                        CombatFire fire = new(null) { Holder = engine };
                        if (!engine.CombatMap.PlaceHex(fire, hexX, hexY, mapLevel: 0))
                        {
                            fire.Dispose();
                        }
                    }
                }
            }
        }
    }
}
