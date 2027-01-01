
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.World.Map;
using Aow.Game.World.Terrain;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Combat;

internal static class TacticalTables
{
    internal const int BreathDirectionEntryCount = 12;

    private enum RangedObstacleKind
    {
        None = 0,
        UnitOrOverlay = 1,
        Wall = 2,
        ImpassableTerrain = 3,
        SourceNeighborWall = 4,
    }

    internal static int GetMeleeDirectionIndex(int x, int deltaX, int deltaY)
    {
        switch (deltaY)
        {
            case -1:
                switch (deltaX)
                {
                    case -1:
                        return 3;
                    case 0:
                        return 4;
                    case 1:
                        return 5;
                    default:
                        break;
                }

                break;
            case 0:
                switch (deltaX)
                {
                    case -1:
                        return x / 2 * 2 == x ? 3 : 2;
                    case 1:
                        return x / 2 * 2 == x ? 5 : 6;
                    default:
                        break;
                }

                break;
            case 1:
                switch (deltaX)
                {
                    case -1:
                        return 2;
                    case 0:
                        return 1;
                    case 1:
                        return 6;
                    default:
                        break;
                }

                break;
            default:
                break;
        }

        return 1;
    }

    // AoWTC.pas:566. The image initializes TCAttack to (6, 10) and TCDamage to (6, 1).
    // Ability 117 reads index 0 (CombatTE.pas:708).
    // Index 1 is message 200711. CityWall (CityWall.pas:317), CombatStructure (CombatStructure.pas:203) and CombatTerrain (CombatTerrain.pas:242) read it.
    internal static ReadOnlySpan<int> TacticalBattleAttack => [6, 10];

    internal static ReadOnlySpan<int> TacticalBattleDamage => [6, 1];

    internal static ReadOnlySpan<int> RangedAttackDirection => [0, 0, 0, 1, 0, 2, 3, 4, 5, 6, 0, 0, 0, 0, 0, 0, 0, 0];

    internal static ReadOnlySpan<int> BreathHexNumber => [1, 18, 7, 8, 36, 19, 20, 59, 60, 37, 38, 39, 2, 8, 9, 10, 21, 22, 23, 39, 40, 41, 42, 43, 3, 10, 11, 12, 24, 25, 26, 43, 44, 45, 46, 47, 4, 12, 13, 14, 27, 28, 29, 47, 48, 49, 50, 51, 5, 14, 15, 16, 30, 31, 32, 51, 52, 53, 54, 55, 6, 16, 17, 18, 33, 34, 35, 55, 56, 57, 58, 59];

    internal static ReadOnlySpan<int> BreathDirection => [1, 2, 3, 4, 5, 6, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 6, 6, 6, 6, 1];

    // AoWTC.pas:607 stores directions for hex numbers 1 to 60. Hex number 0 is the attacker's own
    // hex and has no row. A reach past four hexes has no row either, and the cone is skipped.
    internal static int? BreathAim(int hexNumber)
        => (uint)(hexNumber - 1) >= (uint)BreathDirection.Length ? null : BreathDirection[hexNumber - 1];

    // AoWTC.pas:4890 indexes BreathHN as hex number times 12. That stays inside the 72 entries
    // only for hex numbers 1 to 6, the leading cell of a cone that the aim stored.
    internal static bool TryBreathMarker(int hexNumber) => hexNumber is >= 1 and <= HexGeometry.NeighborCount;

    internal static ReadOnlySpan<int> WallMaxHitPoints => [7, 13];

    internal static void MakeAbilityPath(CombatSideIndex side, AbilityId? ability, SpellId? spell, int sourceX, int sourceY, int targetX, int targetY, Point3DList path, List<RangedObstacle> obstacles, GameEngine engine)
    {
        RangedPathKind pathKind = CombatKind.Resolve(ability, spell: spell, engine: engine).RangedPathKind;
        switch (pathKind)
        {
            case RangedPathKind.Straight25:
                MakeRangedPath(side, speed: 25, arc: 0, unusedHeight: 50, sourceX, sourceY, targetX, targetY, 0, 0, includeUnits: true, path, obstacles, engine: engine);
                break;
            case RangedPathKind.Arc100:
                MakeRangedPath(side, speed: 50, arc: 100, unusedHeight: 50, sourceX, sourceY, targetX, targetY, 0, 0, includeUnits: true, path, obstacles, engine: engine);
                break;
            case RangedPathKind.Arc20:
                MakeRangedPath(side, speed: 50, arc: 20, unusedHeight: 50, sourceX, sourceY, targetX, targetY, 0, 0, includeUnits: true, path, obstacles, engine: engine);
                break;
            case RangedPathKind.Arc35:
                MakeRangedPath(side, speed: 50, arc: 35, unusedHeight: 50, sourceX, sourceY, targetX, targetY, 0, 0, includeUnits: true, path, obstacles, engine: engine);
                break;
            case RangedPathKind.TargetOnly:
                path.Add(new Point3D());
                (int x, int y) = HexGeometry.HexToPixel(targetX, targetY);
                path[0].X = x + 12;
                path[0].Y = y + 12;
                obstacles.Clear();
                break;
            case RangedPathKind.Straight25ClearObstacles:
                MakeRangedPath(side, speed: 25, arc: 0, unusedHeight: 50, sourceX, sourceY, targetX, targetY, 0, 0, includeUnits: true, path, obstacles, engine: engine);
                obstacles.Clear();
                break;
            case RangedPathKind.Arc50:
            default:
                MakeRangedPath(side, speed: 50, arc: 50, unusedHeight: 50, sourceX, sourceY, targetX, targetY, 0, 0, includeUnits: true, path, obstacles, engine: engine);
                break;
        }
    }

    [SuppressMessage("Style", "IDE0060:Remove unused parameter", Justification = "The Delphi signature keeps unusedHeight on purpose.")]
    internal static void MakeRangedPath(CombatSideIndex side, int speed, int arc, int unusedHeight, int sourceX, int sourceY, int targetX, int targetY, int offsetX, int offsetY, bool includeUnits, Point3DList path, List<RangedObstacle> obstacles, GameEngine engine)
    {
        path.Clear();
        obstacles.Clear();
        (int x, int y) = HexGeometry.HexToPixel(sourceX, sourceY);
        (int lastX, int lastY) = HexGeometry.HexToPixel(targetX, targetY);
        x += 13;
        y += 13;
        lastX = lastX + 13 + offsetX;
        lastY = lastY + 13 + offsetY;
        int pathIndex = 0;
        int hexSpanX = Math.Abs(targetX - sourceX);
        int hexSpanY = Math.Abs(targetY - sourceY);
        int steps = (hexSpanX + hexSpanY) * 100 / speed;
        if (steps < 2)
        {
            steps = 2;
        }

        Point3D? point;
        while (pathIndex <= steps)
        {
            point = new Point3D();
            path.Add(point);
            point.X = ((lastX - x) * pathIndex / steps) + x;
            point.Y = ((lastY - y) * pathIndex / steps) + y;
            int midpoint = steps / 2;
            int rise = pathIndex > midpoint ? steps - pathIndex + 1 : pathIndex == midpoint ? pathIndex : pathIndex + 1;

            if (arc == 0)
            {
                point.Z = 0;
            }
            else
            {
                float height = rise * steps * arc / 10;
                point.Z = Round(Math.Sqrt(height)) - (steps * 10 / arc);
            }

            pathIndex += 1;
        }

        lastX = 0;
        lastY = 0;
        point = path[0];
        (int startX, int startY) = HexGeometry.PixelToHex(point.X, vertical: point.Y);
        int count = path.Count;
        point = path[count - 1];
        (int endX, int endY) = HexGeometry.PixelToHex(point.X, vertical: point.Y);
        pathIndex = 0;
        int last = path.Count - 1;
        for (; pathIndex <= last; pathIndex += 1)
        {
            point = path[pathIndex];
            (x, y) = HexGeometry.PixelToHex(point.X, vertical: point.Y);
            if ((x != startX || y != startY) && (x != endX || y != endY))
            {
                int distanceFromStart = 0;
                RangedObstacleKind obstacleKind = RangedObstacleKind.None;
                CombatMap combatMap = engine.CombatMap;
                if (combatMap.MapContainer.MapLevels[0].Field[x, y].TerrainNumber == TerrainType.Border.ToOriginal())
                {
                    obstacleKind = RangedObstacleKind.ImpassableTerrain;
                }
                else
                {
                    if (combatMap.MapContainer.MapLevels[0].Field[x, y].TerrainNumber == TerrainType.Earth.ToOriginal())
                    {
                        obstacleKind = RangedObstacleKind.ImpassableTerrain;
                    }
                    else
                    {
                        distanceFromStart = HexGeometry.DeltaHexToRadius(x, y, startX, startY);
                        TacticalBattleUnitHexSprite? unitHexSprite = !includeUnits
                            ? null
                            : combatMap.MapContainer.MapLevels[0].Field[x, y].FindOwnedChild<TacticalBattleUnitHexSprite>(TacticalBattleUnitHexSprite.ClassId);

                        CityWall? wall = combatMap.MapContainer.MapLevels[0].Field[x, y].FindOwnedChild<CityWall>(CityWall.ClassId);
                        if (wall is null && side == CombatSideIndex.Attacker)
                        {
                            wall = combatMap.MapContainer.MapLevels[0].Field[x, y].FindOwnedChild(CombatStructure.ClassId) as CityWall;
                        }

                        if (distanceFromStart == 1)
                        {
                            if (unitHexSprite is not null && unitHexSprite.Unit.Side != side)
                            {
                                obstacleKind = RangedObstacleKind.UnitOrOverlay;
                            }

                            if (wall is not null && wall.HitPoints > 0 && side == CombatSideIndex.Attacker)
                            {
                                obstacleKind = RangedObstacleKind.SourceNeighborWall;
                            }
                        }
                        else
                        {
                            if (distanceFromStart > 1)
                            {
                                if (unitHexSprite is not null)
                                {
                                    obstacleKind = RangedObstacleKind.UnitOrOverlay;
                                }

                                if (wall is null)
                                {
                                    if (combatMap.MapContainer.MapLevels[0].Field[x, y].OverlayType == OverlayType.Obstacle)
                                    {
                                        obstacleKind = RangedObstacleKind.UnitOrOverlay;
                                    }
                                }
                                else
                                {
                                    if (wall.HitPoints > 0)
                                    {
                                        if (distanceFromStart > 2)
                                        {
                                            obstacleKind = RangedObstacleKind.Wall;
                                        }
                                        else
                                        {
                                            wall = null;
                                            int neighborHexNumber = 1;
                                            while (wall is null && neighborHexNumber <= HexGeometry.NeighborCount)
                                            {
                                                (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(startX, startY, hexNumber: neighborHexNumber);
                                                wall = combatMap.MapContainer.MapLevels[0].Field[hexX, hexY].FindOwnedChild<CityWall>(CityWall.ClassId) ?? combatMap.MapContainer.MapLevels[0].Field[hexX, hexY].FindOwnedChild(CombatStructure.ClassId) as CityWall;
                                                neighborHexNumber += 1;
                                            }

                                            if (wall is null)
                                            {
                                                obstacleKind = RangedObstacleKind.Wall;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }

                if (obstacleKind != RangedObstacleKind.None)
                {
                    int chance;
                    switch (obstacleKind)
                    {
                        case RangedObstacleKind.UnitOrOverlay:
                            (int pixelX, int pixelY) = HexGeometry.HexToPixel(x, y);
                            int alongX = point.X + 11 - pixelX;
                            if (alongX > 23)
                            {
                                alongX = 47 - alongX;
                            }

                            int alongY = point.Y + 3 - pixelY;
                            if (alongY > 15)
                            {
                                alongY = 31 - alongY;
                            }

                            chance = (alongX + alongY - point.Z) * 2;
                            break;
                        case RangedObstacleKind.Wall:
                            chance = 200 - (point.Z * 3);
                            break;
                        case RangedObstacleKind.ImpassableTerrain:
                            chance = 100;
                            break;
                        case RangedObstacleKind.SourceNeighborWall:
                            chance = 50;
                            break;
                        case RangedObstacleKind.None:
                        default:
                            chance = distanceFromStart;
                            break;
                    }

                    if (chance > 0)
                    {
                        RangedObstacle? obstacle;
                        bool addedObstacle = false;
                        if (x != lastX || y != lastY)
                        {
                            obstacle = new RangedObstacle
                            {
                                PathIndex = pathIndex
                            };
                            obstacles.Add(obstacle);
                            lastX = x;
                            lastY = y;
                            addedObstacle = true;
                        }
                        else
                        {
                            // The list is not empty here, and it has no empty slot.
                            obstacle = obstacles[^1];
                            if (obstacleKind == RangedObstacleKind.Wall && obstacle.Chance < chance)
                            {
                                obstacle.Chance = chance;
                            }
                        }

                        if (addedObstacle || obstacleKind is not RangedObstacleKind.Wall and not RangedObstacleKind.SourceNeighborWall)
                        {
                            obstacle.Chance += chance;
                        }

                        if (obstacle.Chance > 100)
                        {
                            obstacle.Chance = 100;
                        }
                    }
                }
            }
        }
    }
}
