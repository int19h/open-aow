// Translated from HSEngine.pas.
using Aow.Engine;

using Aow.Rtl;

namespace Aow.Game.World.Map;

// the mouse of a map. FHSMap, FX, FY (the position in the view port in pixels, Low(Integer)
// when outside), _button, ButtonUp, ButtonDown, Moved, DoubleClicked, CaptureChanged, Capture
// (the object that gets the mouse events), FStatus, FCursor, FCursorMode, FIgnoreDown, FShift,
// FCursorVisible (and are used by the game only)
public class HexSpriteMapMouse
{

    public HexSpriteMapMouse()
    {
        OnDownStore = new();
        Reset();
    }

    internal event EventHandler? ButtonReleased;

    // Issue 326 keeps the ordered store: TargetSelectionControl.MouseDownEvent, subscribed last,
    // sets SelectedArmy.IgnoreMouseDown before SelectedArmy.MouseDownEvent reads it.
    internal EventStore OnDownStore { get; }

    internal event EventHandler ButtonPressed
    {
        add => OnDownStore.Add(value);
        remove => OnDownStore.Remove(value);
    }

    internal event EventHandler? Moved;

    internal event EventHandler? DoubleClicked;

    internal event EventHandler? CaptureChanged;

    public object? Capture { get; private set; }

    private Statuses _status;
    private int _cursor;

    // HSEngine.pas:3505

    // HSEngine.pas:3583
    public virtual bool MouseDown()
    {
        if (Capture is null && HexX != OffMap)
        {
            if (Button == MouseButton.Left)
            {
                int pixelY = PixelY;
                int pixelX = PixelX;
                HexSpriteMap.Selection.SelectLocation(pixelX, pixelY, mapLevel: HexSpriteMap.ViewMapLevel);
                return false;
            }
            else
            {
                if (Button == MouseButton.Right && !HexSpriteMap.Status.Contains(HexSpriteMapStatuses.Editting))
                {
                    HexSpriteMap.Selection.UnselectLocation();
                    return false;
                }
            }
        }

        return true;
    }

    // HSEngine.pas:3623
    public virtual bool MouseUp() => true;

    // HSEngine.pas:3646
    public virtual bool MouseMove() => true;

    // HSEngine.pas:3667
    public virtual bool MouseDoubleClick() => true;

    // HSEngine.pas:3600
    // { Down and Up set FX twice when the position is outside (an original slip for FY). }
    public virtual void Down(MouseButton button, ShiftStates shift, int viewX, int viewY)
    {
        if (!IgnoreDown)
        {
            if (viewX >= 0 && viewY >= 0)
            {
                X = viewX;
                Y = viewY;
            }
            else
            {
                X = int.MinValue;
                X = int.MinValue;
            }

            Button = button;
            Shift = shift;
            if (MouseDown())
            {
                OnDownStore.Raise(this, e: EventArgs.Empty);
            }
        }
        else
        {
            IgnoreDown = false;
        }
    }

    // HSEngine.pas:3628
    public virtual void Up(MouseButton button, ShiftStates shift, int viewX, int viewY)
    {
        if (viewX >= 0 && viewY >= 0)
        {
            X = viewX;
            Y = viewY;
        }
        else
        {
            X = int.MinValue;
            X = int.MinValue;
        }

        Button = button;
        Shift = shift;
        if (MouseUp())
        {
            EventHandler? handlers = ButtonReleased;
            EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(ButtonReleased));
            handlers?.Invoke(this, e: EventArgs.Empty);
        }
    }

    // HSEngine.pas:3651
    public virtual void Move(ShiftStates shift, int viewX, int viewY)
    {
        // Port extension: a view wider or taller than the map takes scene points past MaxXhp or MaxYhp.
        // GetXhp and GetYhp still test the map coordinates.
        if (viewX >= 0 && viewY >= 0 && viewX <= Math.Max(HexSpriteMap.MaxPixelX, HexSpriteMap.ViewWidth) && viewY <= Math.Max(HexSpriteMap.MaxPixelY, HexSpriteMap.ViewHeight))
        {
            X = viewX;
            Y = viewY;
        }
        else
        {
            X = int.MinValue;
            Y = int.MinValue;
        }

        if (MouseMove())
        {
            Moved?.Invoke(this, e: EventArgs.Empty);
        }
    }

    // HSEngine.pas:3672
    public virtual void DoubleClick()
    {
        if (PixelX != int.MinValue)
        {
            if (MouseDoubleClick())
            {
                EventHandler? handlers = DoubleClicked;
                EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(DoubleClicked));
                handlers?.Invoke(this, e: EventArgs.Empty);
            }
        }
    }

    // HSEngine.pas:3496
    public void Reset()
    {
        X = int.MinValue;
        Y = int.MinValue;
        Shift = ShiftStates.None;
        _cursor = 0;
        SetCapture(null);
    }

    // HSEngine.pas:3515
    public int PixelX
    {
        get
        {
            int result;
            if (X != int.MinValue)
            {
                result = HexSpriteMap.ViewPixelX + X;
                if (result > HexSpriteMap.MaxPixelX || result < 0)
                {
                    return int.MinValue;
                }
            }
            else
            {
                return int.MinValue;
            }

            return result;
        }
    }

    // HSEngine.pas:3527
    public int PixelY
    {
        get
        {
            int result;
            if (Y != int.MinValue)
            {
                result = HexSpriteMap.ViewPixelY + Y;
                if (result > HexSpriteMap.MaxPixelY || result < 0)
                {
                    return int.MinValue;
                }
            }
            else
            {
                return int.MinValue;
            }

            return result;
        }
    }

    /// <summary>
    /// The column or the row of a mouse that is outside the map in that direction. Each direction has its own
    /// answer: in the half row above an odd column the column is on the map and the row is not. The rules of a
    /// battle also measure distances to that row (AoWTC.pas:2996), so it is a place and not a missing value.
    /// </summary>
    public const int OffMap = -1;

    /// <summary>The hexagon under the mouse, or null when the mouse is off the map in one direction or both.</summary>
    public (int X, int Y)? Hex => HexX is var x and not OffMap && HexY is var y and not OffMap ? (x, y) : null;

    // HSEngine.pas:3540
    // { Both GetXhx and GetYhx test the result against the width and the height of the map. }
    public int HexX
    {
        get
        {
            int result;
            if (X != int.MinValue)
            {
                (result, _) = HexGeometry.PixelToHex(HexSpriteMap.ViewPixelX + X, vertical: 0);
                if (result < 0 || HexSpriteMap.MapContainer.Width <= result || HexSpriteMap.MapContainer.Height <= result)
                {
                    result = OffMap;
                }
            }
            else
            {
                result = OffMap;
            }

            return result;
        }
    }

    // HSEngine.pas:3555
    public int HexY
    {
        get
        {
            int result;
            if (Y != int.MinValue)
            {
                (_, result) = HexGeometry.PixelToHex(HexSpriteMap.ViewPixelX + X, vertical: HexSpriteMap.ViewPixelY + Y);
                if (result < 0 || HexSpriteMap.MapContainer.Width <= result || HexSpriteMap.MapContainer.Height <= result)
                {
                    result = OffMap;
                }
            }
            else
            {
                result = OffMap;
            }

            return result;
        }
    }

    // HSEngine.pas:3570
    public void SetCapture(object? capture)
    {
        if (!_status.Contains(Statuses.ChangingCapture) && capture != Capture)
        {
            _status |= Statuses.ChangingCapture;
            try
            {
                Capture = capture;
                if (capture is null)
                {
                    _cursor = 0;
                }

                EventHandler? handlers = CaptureChanged;
                EventChecks.AtMostOneHandler(handlers, owner: this, eventName: nameof(CaptureChanged));
                handlers?.Invoke(this, e: EventArgs.Empty);
            }
            finally
            {
                _status &= ~Statuses.ChangingCapture;
            }
        }
    }

    // The map sets it when it creates its mouse.
    public GameMap HexSpriteMap { get; internal set; } = null!;
    public int X { get; private set; }
    public int Y { get; private set; }
    public MouseButton Button { get; private set; }
    public ShiftStates Shift { get; private set; }

    // HSEngine.pas:3505, HSEngine.pas:3510
    public virtual int Cursor { get => _cursor; set => _cursor = value; }

    /// <summary>
    /// A captured selector sets the cursor image itself. UpdateCursor leaves this mode alone.
    /// Structur.PAS line 4063 stores it as $100.
    /// </summary>
    public const int OwnedCursor = 0x100;

    /// <summary>The pointer is over a place the player can select. UpdateCursor animates it. AoWHSMap.PAS line 2486.</summary>
    public const int SelectableCursor = 0x101;

    /// <summary>The pointer is over an enemy the unit can attack. UpdateCursor animates it. AoWHSMap.PAS line 2487.</summary>
    public const int AttackCursor = 0x102;

    /// <summary>The pointer is over an independent party the unit can talk to. UpdateCursor animates it. Army.PAS line 3984.</summary>
    public const int NegotiateCursor = 0x103;

    public int CursorMode { get; set; }
    public bool IgnoreDown { get; private set; }
    public bool CursorVisible { get; set; }

    [Flags]
    public enum Statuses : byte
    {
        None = 0,
        ChangingCapture = 1 << 0,
    }
}
