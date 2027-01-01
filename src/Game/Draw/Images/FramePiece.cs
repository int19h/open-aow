// The eight images DrawFrame places from one index. The names are those places.
// TopLeft is the index itself, drawn at the top left of the area.
// TopEdge is drawn along the top, starting after TopLeft.
// TopRight is drawn at the top right.
// LeftEdge is drawn down the left side, starting under TopLeft.
// RightEdge is drawn down the right side.
// BottomLeft is drawn at the bottom left.
// BottomEdge is drawn along the bottom, starting after BottomLeft.
// BottomRight is drawn at the bottom right.
namespace Aow.Game.Draw.Images;

public static class FramePiece
{
    public const int TopLeft = 0;
    public const int TopEdge = 1;
    public const int TopRight = 2;
    public const int LeftEdge = 3;
    public const int RightEdge = 4;
    public const int BottomLeft = 5;
    public const int BottomEdge = 6;
    public const int BottomRight = 7;
}
