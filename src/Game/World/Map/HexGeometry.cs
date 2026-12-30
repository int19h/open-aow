using System.Collections.Immutable;
using System.Diagnostics;

namespace Aow.Game.World.Map;

public static class HexGeometry
{
    // Direction numbers of the six neighbors run from 1 through this count. Hex number 0 is the center.
    internal const int NeighborCount = 6;

    // HPtoHX divides by the column and the row with an arithmetic shift, so a negative pixel rounds
    // down. HSEngine.pas line 4196. Both sizes are that power of two. A radius in hexes shifts by
    // the same amount to become pixels.
    internal const int PixelShift = 5;

    // Pixels across one hex column. HXtoHP in HSEngine.pas line 4190.
    internal const int ColumnPixels = 1 << PixelShift;

    // Pixels down one hex row. An odd column sits half a row lower. HXtoHP in HSEngine.pas line 4191.
    internal const int RowPixels = 1 << PixelShift;

    // HXtoHP adds this inset, and the pixel-to-hex conversion removes it. HSEngine.pas line 4190.
    internal const int PixelOrigin = 8;

    // The inverse of the hex count of a ring. HNtoRad leaves out the division by the side count.
    // HSEngine.pas line 3977.
    private static int RingRadiusNumerator(int hexNumber)
    {
        int halfSides = NeighborCount / 2;
        return (int)Math.Sqrt(((hexNumber - 1) * NeighborCount * 2) + (halfSides * halfSides)) + halfSides;
    }

    internal static HexPosition HVtoHex(int hAxis, int vAxis) => new(hAxis + vAxis, (vAxis - hAxis) >> 1);

    internal static int RadiusToHexNumber(int radius)
        => radius < RadiusToHexNumberTable.Length
            ? RadiusToHexNumberTable[radius]
            : ((radius - 1) * radius * (NeighborCount / 2)) + 1;

    internal static HexPosition CenterHexNumberToHex(int hexX, int hexY, int hexNumber)
    {
        (int deltaX, int deltaY) = hexNumber != 0 ? RingHexNumberToHex(hexNumber) : default;
        return new HexPosition(deltaX + hexX, (hexX & 1) != 0 && (deltaX & 1) != 0 ? deltaY + hexY + 1 : deltaY + hexY);
    }

    // The hex of a hexagon number from 1 on, seen from an even column. The number of a ring starts at the
    // top and each of the six sides has as many hexes as the radius.
    private static HexPosition RingHexNumberToHex(int hexNumber)
    {
        int radius = RingRadiusNumerator(hexNumber) / NeighborCount;
        hexNumber = hexNumber - ((radius - 1) * radius * (NeighborCount / 2)) - 1;
        int side = hexNumber / radius;
        int position = hexNumber % radius;
        return side switch
        {
            0 => HVtoHex(radius, vAxis: position - radius),
            1 => new HexPosition(radius, position - ((radius + 1) / 2)),
            2 => HVtoHex(-position, vAxis: radius),
            3 => HVtoHex(-radius, vAxis: radius - position),
            4 => new HexPosition(-radius, -position + (radius / 2)),
            5 => HVtoHex(position, vAxis: -radius),
            _ => throw new UnreachableException()
        };
    }

    internal static HexPosition TranslateHex(int fromHexX, int fromHexY, int toHexX, int toHexY, int hexX, int hexY)
    {
        int dX = toHexX - fromHexX;
        int dY = toHexY - fromHexY;
        if ((dX & 1) != 0)
        {
            if ((fromHexX & 1) != 0)
            {
                if (!((hexX & 1) != 0))
                {
                    dY -= 1;
                }
            }
            else
            {
                if ((hexX & 1) != 0)
                {
                    dY += 1;
                }
            }
        }

        return new HexPosition(hexX + dX, hexY + dY);
    }

    internal static MapCoordinate PackMapCoordinate(int x, int y, int mapLevel) => new((sbyte)x, (sbyte)y, (sbyte)mapLevel);

    internal static ReadOnlySpan<byte> InverseHexNumberTable => [0, 4, 5, 6, 1, 2, 3, 13, 14, 15, 16, 17, 18, 7, 8, 9, 10, 11, 12, 28, 29, 30, 31, 32, 33, 34, 35, 36, 19, 20, 21, 22, 23, 24, 25, 26, 27];

    internal static ReadOnlySpan<int> RadiusToHexNumberTable => [0, 1, 7, 19, 37, 61, 91, 127, 169, 217, 271];

    internal static ImmutableArray<ImmutableArray<XYTableEntry>> HexNumberWalkTable { get; } = [[new XYTableEntry(1, 0), new XYTableEntry(0, 1), new XYTableEntry(-1, 0), new XYTableEntry(-1, -1), new XYTableEntry(0, -1), new XYTableEntry(1, -1), new XYTableEntry(0, 0), new XYTableEntry(0, 0)], [new XYTableEntry(1, 1), new XYTableEntry(0, 1), new XYTableEntry(-1, 1), new XYTableEntry(-1, 0), new XYTableEntry(0, -1), new XYTableEntry(1, 0), new XYTableEntry(0, 0), new XYTableEntry(0, 0)]];

    internal static int HexNumberToRadius(int hexNumber)
    {
        if (hexNumber < HexNumberToRadiusTable.Length)
        {
            return HexNumberToRadiusTable[hexNumber];
        }
        else
        {
            // { the original lacks the "div 6" of InvHN and HNtoHX here }
            return RingRadiusNumerator(hexNumber);
        }
    }

    internal static HexPosition HexNumberToHex(int hexNumber)
        => hexNumber < s_hexNumberToHexTable.Length
            ? new HexPosition(s_hexNumberToHexTable[hexNumber][0], s_hexNumberToHexTable[hexNumber][1])
            : RingHexNumberToHex(hexNumber);

    internal static PixelPoint HexNumberToPixel(int hexNumber)
    {
        (int hexX, int hexY) = HexNumberToHex(hexNumber);
        (int pixelX, int pixelY) = HexToPixel(hexX, hexY);
        return new PixelPoint(pixelX - PixelOrigin, pixelY);
    }

    internal static ImmutableArray<ImmutableArray<XYTableEntry>> HexNumberToXYTable { get; } = [[new XYTableEntry(0, 0), new XYTableEntry(0, -1), new XYTableEntry(1, -1), new XYTableEntry(1, 0), new XYTableEntry(0, 1), new XYTableEntry(-1, 0), new XYTableEntry(-1, -1), new XYTableEntry(0, 0)], [new XYTableEntry(0, 0), new XYTableEntry(0, -1), new XYTableEntry(1, 0), new XYTableEntry(1, 1), new XYTableEntry(0, 1), new XYTableEntry(-1, 1), new XYTableEntry(-1, 0), new XYTableEntry(0, 0)]];

    internal static ReadOnlySpan<byte> HexNumberToRadiusTable => [0, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3];

    private static readonly ImmutableArray<ImmutableArray<int>> s_hexNumberToHexTable = [[0, 0], [0, -1], [1, -1], [1, 0], [0, 1], [-1, 0], [-1, -1], [0, -2], [1, -2], [2, -1], [2, 0], [2, 1], [1, 1], [0, 2], [-1, 1], [-2, 1], [-2, 0], [-2, -1], [-1, -2], [0, -3], [1, -3], [2, -2], [3, -2], [3, -1], [3, 0], [3, 1], [2, 2], [1, 2], [0, 3], [-1, 2], [-2, 2], [-3, 1], [-3, 0], [-3, -1], [-3, -2], [-2, -2], [-1, -3]];

    internal static HexPosition PixelToHex(int horizontal, int vertical)
    {
        int column = (horizontal - PixelOrigin) >> PixelShift;
        return new HexPosition(column, (vertical - ((column & 1) * (RowPixels / 2))) >> PixelShift);
    }

    internal static int HexToV(int x, int y) => ((x + 1) >> 1) + y;

    internal static int HexToH(int x, int y)
    {
        int difference = x - (2 * y);
        return difference == int.MinValue ? 1 << 30 : difference >> 1;
    }

    internal static int DeltaHexToRadius(int sourceX, int sourceY, int targetX, int targetY)
    {
        int deltaX = Math.Abs(sourceX - targetX);
        int deltaY = Math.Abs(sourceY - targetY);
        int result;
        if (deltaY >= deltaX)
        {
            bool isRoundedUp = (deltaX & 1) != 0 && ((!((sourceX & 1) != 0) && sourceY < targetY) || (!((targetX & 1) != 0) && targetY < sourceY));
            return isRoundedUp ? ((deltaX + 1) >>> 1) + deltaY : (deltaX >>> 1) + deltaY;
        }
        else
        {
            result = deltaX;
            int half = (deltaX + 1) >>> 1;
            if ((deltaX & 1) != 0 && ((!((sourceX & 1) != 0) && sourceY < targetY) || (!((targetX & 1) != 0) && targetY < sourceY)))
            {
                deltaY += 1;
            }

            if (deltaY > half)
            {
                result += deltaY - half;
            }
        }

        return result;
    }

    internal static int HexToRadius(int hexX, int hexY)
    {
        int deltaX = Math.Abs(hexX);
        int deltaY = Math.Abs(hexY);
        int result;
        if (deltaY >= deltaX)
        {
            bool isRoundedUp = (deltaX & 1) != 0 && (hexY > 0 || (!((hexX & 1) != 0) && hexY < 0));
            return isRoundedUp ? ((deltaX + 1) >>> 1) + deltaY : (deltaX >>> 1) + deltaY;
        }
        else
        {
            result = deltaX;
            int half = (deltaX + 1) >>> 1;
            if ((deltaX & 1) != 0 && (hexY > 0 || (!((hexX & 1) != 0) && hexY < 0)))
            {
                deltaY += 1;
            }

            if (deltaY > half)
            {
                result += deltaY - half;
            }
        }

        return result;
    }

    internal static (int HAxis, int VAxis) HexToHV(int hexX, int hexY)
        => (HexToH(hexX, hexY), HexToV(hexX, hexY));

    internal static int HexToHexNumber(int hexX, int hexY)
    {
        int radius = HexToRadius(hexX, hexY);
        if (radius != 0)
        {
            (int hAxis, int vAxis) = HexToHV(hexX, hexY);
            int side;
            int position;
            if (radius == hAxis)
            {
                side = 0;
                position = vAxis + radius;
            }
            else
            {
                if (radius == vAxis)
                {
                    side = 2;
                    position = -hAxis;
                }
                else
                {
                    if (-radius == hAxis)
                    {
                        side = 3;
                        position = -vAxis + radius;
                    }
                    else
                    {
                        if (-radius == vAxis)
                        {
                            side = 5;
                            position = hAxis;
                        }
                        else
                        {
                            if (radius == hexX)
                            {
                                side = 1;
                                position = ((hexX + 1) / 2) + hexY;
                            }
                            else
                            {
                                if (radius == -hexX)
                                {
                                    side = 4;
                                    position = -hexY - (hexX / 2);
                                }
                                else
                                {
                                    throw new ArithmeticException("arithemetic error!");
                                }
                            }
                        }
                    }
                }
            }

            return position + ((radius - 1) * radius * (NeighborCount / 2)) + 1 + (side * radius);
        }
        else
        {
            return 0;
        }
    }

    internal static int DeltaHexToHexNumber(int sourceX, int sourceY, int targetX, int targetY)
    {
        (targetX, targetY) = TranslateHex(sourceX, sourceY, 0, 0, targetX, targetY);
        return HexToHexNumber(targetX, targetY);
    }

    internal static int DeltaHexToHexNumberFast(int sourceX, int sourceY, int targetX, int targetY)
    {
        return sourceX == targetX
            ? targetY < sourceY ? 1 : targetY > sourceY ? 4 : 0
            : !((sourceX & 1) != 0) ? targetX < sourceX ? targetY < sourceY ? 6 : 5 : targetY < sourceY ? 2 : 3 : targetX < sourceX ? targetY > sourceY ? 5 : 6 : targetY > sourceY ? 3 : 2;
    }

    internal static PixelPoint HexToPixel(int hexX, int hexY)
        => new((hexX * ColumnPixels) + PixelOrigin, (hexY * RowPixels) + ((hexX & 1) * (RowPixels / 2)));

    internal static int HexToHexDirection(int hexX, int hexY)
    {
        int hAxis = HexToH(hexX, hexY);
        return hAxis > 0
            ? hexX < 0 ? 6 : HexToV(hexX, hexY) < 0 ? 1 : 2
            : hAxis < 0 ? hexX > 0 ? 3 : HexToV(hexX, hexY) > 0 ? 4 : 5 : hexX < 0 ? 6 : hexX > 0 ? 3 : 0;
    }

    internal static int DeltaHexToHexDirection(int sourceX, int sourceY, int targetX, int targetY)
    {
        targetX -= sourceX;
        targetY -= sourceY;
        if ((targetX & 1) != 0 && (sourceX & 1) != 0)
        {
            targetY -= 1;
        }

        return HexToHexDirection(targetX, targetY);
    }
}
