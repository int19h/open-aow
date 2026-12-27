// Translated from AoWE.pas.
using Aow.Engine;

using Aow.Rtl;

namespace Aow.Game.World.Map;

// selection rectangle, events
public class GameMapMouse : HexSpriteMapMouse
{
    public GameMapMouse() : base() => ResetRectangleSelection();

    public Rect SelectionRectangle { get; private set; }

    public event EventHandler? RectangleSelected;

    // AoWHSMap.PAS:1057
    public override void Dispose()
    {
        base.Dispose();
        RectangleSelected = null;
    }

    // AoWHSMap.PAS:1123
    public override void Down(MouseButton button, ShiftStates shift, int viewX, int viewY)
    {
        base.Down(button, shift, viewX, viewY);
        if (Capture is null && !HexSpriteMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            StartRectangleSelection(HexSpriteMap.ViewPixelX + viewX - 2, HexSpriteMap.ViewPixelY + viewY - 3);
        }
    }

    // AoWHSMap.PAS:1130
    public override void Up(MouseButton button, ShiftStates shift, int viewX, int viewY)
    {
        base.Up(button, shift, viewX, viewY);
        if (Capture is null && SelectionRectangle.Left != -1)
        {
            if (viewX != -1 && viewY != -1)
            {
                StopRectangleSelection(HexSpriteMap.ViewPixelX + viewX - 2, HexSpriteMap.ViewPixelY + viewY - 3);
            }
            else
            {
                ResetRectangleSelection();
            }
        }
    }

    // AoWHSMap.PAS:1141
    public override void Move(ShiftStates shift, int viewX, int viewY)
    {
        base.Move(shift, viewX, viewY);
        if (Capture is null)
        {
            UpdateRectangleSelection(HexSpriteMap.ViewPixelX + viewX - 2, HexSpriteMap.ViewPixelY + viewY - 3);
        }
    }

    // AoWHSMap.PAS:1063
    public void ResetRectangleSelection()
    {
        Rect rectangleForLeft = SelectionRectangle;
        rectangleForLeft.Left = -1;
        SelectionRectangle = rectangleForLeft;
        Rect rectangleForTop = SelectionRectangle;
        rectangleForTop.Top = -1;
        SelectionRectangle = rectangleForTop;
        Rect rectangleForRight = SelectionRectangle;
        rectangleForRight.Right = -1;
        SelectionRectangle = rectangleForRight;
        Rect rectangleForBottom = SelectionRectangle;
        rectangleForBottom.Bottom = -1;
        SelectionRectangle = rectangleForBottom;
    }

    // AoWHSMap.PAS:1071
    public bool SelectingRectangle => SelectionRectangle.Left != -1 && (SelectionRectangle.Left != SelectionRectangle.Right || SelectionRectangle.Top != SelectionRectangle.Bottom);

    // AoWHSMap.PAS:1079
    public void StartRectangleSelection(int pixelX, int pixelY)
    {
        Rect rectangleForLeft = SelectionRectangle;
        rectangleForLeft.Left = pixelX;
        SelectionRectangle = rectangleForLeft;
        Rect rectangleForTop = SelectionRectangle;
        rectangleForTop.Top = pixelY;
        SelectionRectangle = rectangleForTop;
        Rect rectangleForRight = SelectionRectangle;
        rectangleForRight.Right = pixelX;
        SelectionRectangle = rectangleForRight;
        Rect rectangleForBottom = SelectionRectangle;
        rectangleForBottom.Bottom = pixelY;
        SelectionRectangle = rectangleForBottom;
    }

    // AoWHSMap.PAS:1087
    public void UpdateRectangleSelection(int pixelX, int pixelY)
    {
        if (Button == MouseButton.Left)
        {
            if (pixelX > 0 && pixelY > 0)
            {
                if (pixelX < SelectionRectangle.Left - 800)
                {
                    pixelX = SelectionRectangle.Left - 800;
                }

                if (pixelX > SelectionRectangle.Left + 800)
                {
                    pixelX = SelectionRectangle.Left + 800;
                }

                if (pixelY < SelectionRectangle.Top - 600)
                {
                    pixelY = SelectionRectangle.Top - 600;
                }

                if (pixelY > SelectionRectangle.Top + 600)
                {
                    pixelY = SelectionRectangle.Top + 600;
                }

                Rect rectangleForRight = SelectionRectangle;
                rectangleForRight.Right = pixelX;
                SelectionRectangle = rectangleForRight;
                Rect rectangleForBottom = SelectionRectangle;
                rectangleForBottom.Bottom = pixelY;
                SelectionRectangle = rectangleForBottom;
            }
        }
        else
        {
            ResetRectangleSelection();
        }
    }

    // AoWHSMap.PAS:1104
    public void StopRectangleSelection(int pixelX, int pixelY)
    {
        Rect normalizedRectangle = default;
        Rect rectangleForRight = SelectionRectangle;
        rectangleForRight.Right = pixelX;
        SelectionRectangle = rectangleForRight;
        Rect rectangleForBottom = SelectionRectangle;
        rectangleForBottom.Bottom = pixelY;
        SelectionRectangle = rectangleForBottom;
        normalizedRectangle.Left = SelectionRectangle.Left < SelectionRectangle.Right ? SelectionRectangle.Left : SelectionRectangle.Right;

        normalizedRectangle.Right = SelectionRectangle.Right > SelectionRectangle.Left ? SelectionRectangle.Right : SelectionRectangle.Left;

        normalizedRectangle.Top = SelectionRectangle.Top < SelectionRectangle.Bottom ? SelectionRectangle.Top : SelectionRectangle.Bottom;

        normalizedRectangle.Bottom = SelectionRectangle.Bottom > SelectionRectangle.Top ? SelectionRectangle.Bottom : SelectionRectangle.Top;

        SelectionRectangle = normalizedRectangle;
        EventHandler? handlers = RectangleSelected;
        EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(RectangleSelected));
        handlers?.Invoke(this, e: EventArgs.Empty);
        ResetRectangleSelection();
    }
}
