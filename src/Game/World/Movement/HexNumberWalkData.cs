// Translated from HSEngine.pas.
using Aow.Game.World.Map;

namespace Aow.Game.World.Movement;

// { State of a walk around a centre hexagon (InitHNWalk, WalkToNextHN): the hexagon numbers
//     ring after ring, 6 * Radius hexagons on ring Radius }
// The walk is a cursor that a loop holds in a local and moves on, so the struct is mutable.
public struct HexNumberWalkData
{
    public int Side { get; private set; }
    public int Step { get; private set; }
    public int HexNumber { get; private set; }
    public int Radius { get; private set; }
    public int X { get; private set; }
    public int Y { get; private set; }
    public int CenterX { get; internal init; }
    public int CenterY { get; internal init; }

    /// <summary>A walk that stands on the first hexagon of the ring <paramref name="radius"/>.</summary>
    internal HexNumberWalkData(int centerX, int centerY, int radius)
    {
        if (radius == 0)
        {
            HexNumber = 0;
            Side = HexGeometry.NeighborCount - 1;
        }
        else
        {
            HexNumber = HexGeometry.RadiusToHexNumber(radius);
            Side = 0;
        }

        CenterX = centerX;
        CenterY = centerY;
        Radius = radius;
        X = centerX;
        Y = centerY - radius;
        Step = 0;
    }

    /// <summary>Goes on to the next hexagon number: along the ring, and after its last hexagon to the
    /// first one of the next ring.</summary>
    internal void Advance()
    {
        HexNumber++;
        int parity = X & 1;
        int side = Side;
        Step++;
        if (Step < Radius || side != HexGeometry.NeighborCount - 1)
        {
            X += HexGeometry.HexNumberWalkTable[parity][side].X;
            Y += HexGeometry.HexNumberWalkTable[parity][side].Y;
            if (Step >= Radius)
            {
                Side = side + 1;
                Step = 0;
            }
        }
        else
        {
            Radius++;
            Side = 0;
            Step = 0;
            X = CenterX;
            Y = CenterY - Radius;
        }
    }
}
