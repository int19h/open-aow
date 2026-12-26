// Translated from AOWWinManager.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;

using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.UI.Controls;

// { The WindowManager unit of aowInt.dpl: TAOWWinManager, the root of a screen of AoW windows. It
//   owns the windows (its children, sorted by priority), draws the background and foreground
//   textures and the windows into the display surface, keeps the dirty rectangles of the whole
//   screen and passes the mouse and keyboard input to the windows from the top down. }
// Fields: _foregroundTexture, _backgroundTexture, _overlayPriority (windows below it get no
// input), NewOverlayPriority (applied by Draw), _borderLeft, _borderTop, _borderRight,
// FBorderBottom, FOldCursor (the cursor before CheckMouseMove), FDefaultCursor (the cursor when
// no window claims the mouse), FOnChangeCursor, FILIndexTBack, FILIndexTFore, FDrawOverlay
// (draw the foreground texture over the windows below the overlay priority)
public sealed partial class WindowManager : UIComponent
{
    private InterfaceImageLibrary? _foregroundTexture;
    private InterfaceImageLibrary? _backgroundTexture;
    private int _overlayPriority;
    private int _oldCursor;
    private readonly int _defaultCursor;
    [Published]
    public event EventHandler? CursorChanged;
    private int _imageLibraryIndexTBack;
    private int _imageLibraryIndexTFore;

    // AOWWinManager.pas:81
    public WindowManager(Component? owner) : base(owner)
    {
        SetWinHeightWithoutInvalidate(480);
        SetWinWidthWithoutInvalidate(640);
        _oldCursor = -2;
        _defaultCursor = -2;
        DrawOverlay = true;
    }

    // AOWWinManager.pas:91
    public override void Validate()
    {
        if (_backgroundTexture is not null)
        {
            _backgroundTexture = _backgroundTexture.CheckImageLibrary(_imageLibraryIndexTBack, count: 1, sender: this);
        }

        if (_foregroundTexture is not null)
        {
            _foregroundTexture = _foregroundTexture.CheckImageLibrary(_imageLibraryIndexTFore, count: 1, sender: this);
        }

        if (_backgroundTexture is not null)
        {
            Valid = true;
        }

        base.Validate();
    }

    // AOWWinManager.pas:176. A tick records the kind Update (deviations.md section 130).
    public override void Update()
    {
        try
        {
            if (Valid && Visible)
            {
                RaiseUpdate();

                for (int i = 0, last = Children.Count - 1; i <= last; i++)
                {
                    // No slot of the child list is empty.
                    UIComponent child = Children[i]!;
                    if (child.Visible && child.Priority >= _overlayPriority)
                    {
                        child.Update();
                    }
                }

                if (!Valid || !Aligned || !Sized)
                {
                    Setup();
                }
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: "Update"))
            {
                throw;
            }
        }
    }

    // AOWWinManager.pas:204
    // { InvalidateRect passes ARect (screen coordinates) on to the windows from Index up that it touches
    //   (a rectangle from a window only when that window is not below the overlay priority): a
    //   double-buffered window adds it, in its own coordinates, to its blit list, any other window adds
    //   it to its draw list. The window itself is passed as the Sender. }
    public override void InvalidateRectangle(int index, ref Rect rectangle, UIComponent? sender)
    {
        if (Valid && Visible)
        {
            // No slot of the child list is empty.
            if (sender is null || (sender is not null && sender is WindowControl && Children[index]!.Priority >= _overlayPriority))
            {
                for (int i = index, last = Children.Count - 1; i <= last; i++)
                {
                    // No slot of the child list is empty.
                    UIComponent child = Children[i]!;
                    if (child.Valid && child.Visible && WinLeft + child.WinLeft <= rectangle.Right && WinLeft + child.WinLeft + child.WinWidth >= rectangle.Left && WinTop + child.WinTop <= rectangle.Bottom && WinTop + child.WinTop + child.WinHeight >= rectangle.Top && rectangle.Left <= rectangle.Right && rectangle.Top <= rectangle.Bottom)
                    {
                        if (child.DoubleBuffered)
                        {
                            Rect windowRectangle = new(rectangle.Left - child.WinLeft, rectangle.Top - child.WinTop, rectangle.Right - child.WinLeft, rectangle.Bottom - child.WinTop);
                            child.AddBlitRectangle(ref windowRectangle, sender: child);
                        }
                        else
                        {
                            child.AddDrawRectangle(ref rectangle, sender: child);
                        }
                    }
                }
            }
        }
    }

    internal static Rect[] MovedLeftMaskedRectangles(WindowControl window)
    {
        SizedRectangle old = window.BackRectangle;
        // deviations.md section 97
        int right = GateSwitches.EmulateOriginalBugs ? window.WinLeft + window.FrameRight : window.WinLeft + window.WinWidth - window.FrameRight;
        int topFrame = GateSwitches.EmulateOriginalBugs ? window.FrameBottom : window.FrameTop;
        return
        [
            new Rect(right, old.Top, old.Left + old.Width, old.Top + old.Height),
            new Rect(old.Left, old.Top, old.Left + old.Width, old.Top + topFrame),
            new Rect(old.Left, old.Top + topFrame, old.Left + old.Width, old.Top + old.Height),
        ];
    }

    // AOWWinManager.pas:239
    // { DrawSurface draws the screen into Surface: first it brings the windows up to date and adds the
    //   screen area that a hidden or moved window uncovered to the draw list (only the frame strips for a
    //   masked window), then it redraws the background (all of it the first time, else only the dirty
    //   rectangles) and asks every window to draw itself; the rectangles each window blitted are passed
    //   on to the windows above it, and the foreground texture is drawn again over them when the window
    //   is below the overlay priority. FBackRect holds the window's last place as (Left, Top, Width,
    //   Height). }
    public override void DrawSurface(Surface? surface)
    {
        LockedSurface lockedSurface = default;
        try
        {
            Setup();
            Update();
            WindowControl window;
            Rect r;
            if (Valid)
            {
                {
                    foreach (UIComponent? component in Children)
                    {
                        // The child list is UIComponent. The manager shows windows, and the cast stays. No slot of the list is empty.
                        window = (WindowControl)component!;
                        if (window.Valid)
                        {
                            if (!IsDrawn)
                            {
                                if (window.DoubleBuffered)
                                {
                                    window.SurfaceValid = false;
                                }
                                else
                                {
                                    window.IsDrawn = false;
                                }
                            }

                            if (window.IsHidden)
                            {
                                window.IsHidden = false;
                                r = new Rect(window.WinLeft, window.WinTop, window.WinLeft + window.WinWidth, window.WinTop + window.WinHeight);
                                AddDrawRectangle(ref r, sender: window);
                            }
                            else
                            {
                                if (window.Visible && IsDrawn && window.BackRectangle.Width > 0 && window.BackRectangle.Height > 0)
                                {
                                    // { the window moved: add the parts of its old place it no longer covers }
                                    if (window.BackRectangle.Left < window.WinLeft)
                                    {
                                        if (window.Masked)
                                        {
                                            // deviations.md section 97
                                            int topFrame = GateSwitches.EmulateOriginalBugs ? window.FrameBottom : window.FrameTop;
                                            r = new Rect(window.BackRectangle.Left, window.BackRectangle.Top, window.WinLeft + window.FrameLeft, window.BackRectangle.Top + window.BackRectangle.Height);
                                            AddDrawRectangle(ref r, sender: window);
                                            r = new Rect(window.BackRectangle.Left, window.BackRectangle.Top, window.BackRectangle.Left + window.BackRectangle.Width, window.BackRectangle.Top + topFrame);
                                            AddDrawRectangle(ref r, sender: window);
                                            r = new Rect(window.BackRectangle.Left, window.BackRectangle.Top + topFrame, window.BackRectangle.Left + window.BackRectangle.Width, window.BackRectangle.Top + window.BackRectangle.Height);
                                            AddDrawRectangle(ref r, sender: window);
                                        }
                                        else
                                        {
                                            r = new Rect(window.BackRectangle.Left, window.BackRectangle.Top, window.WinLeft, window.BackRectangle.Top + window.BackRectangle.Height);
                                            AddDrawRectangle(ref r, sender: window);
                                        }
                                    }

                                    if (window.BackRectangle.Top < window.WinTop)
                                    {
                                        if (window.Masked)
                                        {
                                            r = new Rect(window.BackRectangle.Left, window.BackRectangle.Top, window.BackRectangle.Left + window.BackRectangle.Width, window.WinTop + window.FrameTop);
                                            AddDrawRectangle(ref r, sender: window);
                                            r = new Rect(window.BackRectangle.Left, window.BackRectangle.Top, window.BackRectangle.Left + window.FrameLeft, window.BackRectangle.Top + window.BackRectangle.Height);
                                            AddDrawRectangle(ref r, sender: window);
                                            r = new Rect(window.BackRectangle.Left + window.FrameRight, window.BackRectangle.Top, window.BackRectangle.Left + window.BackRectangle.Width, window.BackRectangle.Top + window.BackRectangle.Height);
                                            AddDrawRectangle(ref r, sender: window);
                                        }
                                        else
                                        {
                                            r = new Rect(window.BackRectangle.Left, window.BackRectangle.Top, window.BackRectangle.Left + window.BackRectangle.Width, window.WinTop);
                                            AddDrawRectangle(ref r, sender: window);
                                        }
                                    }

                                    if (window.BackRectangle.Left + window.BackRectangle.Width > window.WinLeft + window.WinWidth)
                                    {
                                        if (window.Masked)
                                        {
                                            foreach (Rect uncovered in MovedLeftMaskedRectangles(window))
                                            {
                                                r = uncovered;
                                                AddDrawRectangle(ref r, sender: window);
                                            }
                                        }
                                        else
                                        {
                                            r = new Rect(window.WinLeft + window.WinWidth, window.BackRectangle.Top, window.BackRectangle.Left + window.BackRectangle.Width, window.BackRectangle.Top + window.BackRectangle.Height);
                                            AddDrawRectangle(ref r, sender: window);
                                        }
                                    }

                                    if (window.BackRectangle.Top + window.BackRectangle.Height > window.WinTop + window.WinHeight)
                                    {
                                        if (window.Masked)
                                        {
                                            r = new Rect(window.BackRectangle.Left, window.WinTop + window.FrameTop, window.BackRectangle.Left + window.BackRectangle.Width, window.BackRectangle.Top + window.BackRectangle.Height);
                                            AddDrawRectangle(ref r, sender: window);
                                            r = new Rect(window.BackRectangle.Left, window.BackRectangle.Top, window.BackRectangle.Left + window.FrameLeft, window.BackRectangle.Top + window.BackRectangle.Height);
                                            AddDrawRectangle(ref r, sender: window);
                                            r = new Rect(window.BackRectangle.Left + window.FrameRight, window.BackRectangle.Top, window.BackRectangle.Left + window.BackRectangle.Width, window.BackRectangle.Top + window.BackRectangle.Height);
                                            AddDrawRectangle(ref r, sender: window);
                                        }
                                        else
                                        {
                                            r = new Rect(window.BackRectangle.Left, window.WinTop + window.WinHeight, window.BackRectangle.Left + window.BackRectangle.Width, window.BackRectangle.Top + window.BackRectangle.Height);
                                            AddDrawRectangle(ref r, sender: window);
                                        }
                                    }
                                }

                                window.BackRectangle = new SizedRectangle(window.WinLeft, window.WinTop, window.WinWidth, window.WinHeight);
                            }
                        }
                    }
                }
            }

            DirtyRectangle entry;
            if (!IsDrawn)
            {
                // The caller passes the surface of the display.
                if (surface!.Lock(ref lockedSurface) >= 0)
                {
                    Draw(lockedSurface);
                    if (DrawOverlay && _overlayPriority > 0)
                    {
                        SizedRectangle rectangle = new(WinLeft, WinTop, WinWidth, WinHeight);
                        // The layout of the general screen sets the overlay texture.
                        _foregroundTexture!.DrawTiled(_imageLibraryIndexTFore, area: rectangle, ref lockedSurface);
                    }

                    _ = surface.Unlock();
                }
            }
            else
            {
                // The caller passes the surface of the display.
                if (surface!.Lock(ref lockedSurface) >= 0)
                {
                    for (int j = 0, last = DrawCount - 1; j <= last; j++)
                    {
                        entry = DrawList[j];
                        if (WinLeft > entry.Rectangle.Left)
                        {
                            Rect drawRectangleLeft = entry.Rectangle;
                            drawRectangleLeft.Left = WinLeft;
                            entry.Rectangle = drawRectangleLeft;
                        }

                        if (WinTop > entry.Rectangle.Top)
                        {
                            Rect drawRectangleTop = entry.Rectangle;
                            drawRectangleTop.Top = WinTop;
                            entry.Rectangle = drawRectangleTop;
                        }

                        Rect drawRectangleRight = entry.Rectangle;
                        drawRectangleRight.Right += 1;
                        entry.Rectangle = drawRectangleRight;
                        Rect drawRectangleBottom = entry.Rectangle;
                        drawRectangleBottom.Bottom += 1;
                        entry.Rectangle = drawRectangleBottom;
                        if (WinLeft + WinWidth < entry.Rectangle.Right)
                        {
                            Rect drawRectangleRightClipped = entry.Rectangle;
                            drawRectangleRightClipped.Right = WinLeft + WinWidth;
                            entry.Rectangle = drawRectangleRightClipped;
                        }

                        if (WinTop + WinHeight < entry.Rectangle.Bottom)
                        {
                            Rect drawRectangleBottomClipped = entry.Rectangle;
                            drawRectangleBottomClipped.Bottom = WinTop + WinHeight;
                            entry.Rectangle = drawRectangleBottomClipped;
                        }

                        Rect rectangle = new(entry.Rectangle.Left, entry.Rectangle.Top, entry.Rectangle.Right, entry.Rectangle.Bottom);
                        lockedSurface.ClipRectangle = rectangle;
                        Draw(lockedSurface);
                        if (DrawOverlay && _overlayPriority > 0)
                        {
                            SizedRectangle overlayRectangle = new(WinLeft, WinTop, WinWidth, WinHeight);
                            // The layout of the general screen sets the overlay texture.
                            _foregroundTexture!.DrawTiled(_imageLibraryIndexTFore, area: overlayRectangle, ref lockedSurface);
                        }

                        Rect passedRectangle = entry.Rectangle;
                        InvalidateRectangle(0, rectangle: ref passedRectangle, sender: null);
                        entry.Rectangle = passedRectangle;
                    }

                    DrawCount = 0;
                    _ = surface.Unlock();
                }
            }

            for (int windowIndex = 0, last = Children.Count - 1; windowIndex <= last; windowIndex++)
            {
                // The child list is UIComponent. The manager shows windows, and the cast stays. No slot of the list is empty.
                window = (WindowControl)Children[windowIndex]!;
                window.IsHidden = false;
                if (window.Valid && window.Visible)
                {
                    bool wasValid = window.SurfaceValid;
                    if (!window.IsDrawn)
                    {
                        wasValid = false;
                    }

                    try
                    {
                        window.DrawSurface(surface);
                    }
                    catch (Exception error)
                    {
                        if (!DrawFault.Record(error, itemKind: window.GetType().Name))
                        {
                            throw;
                        }
                    }

                    if (!wasValid || !window.SurfaceValid)
                    {
                        r = new Rect(window.WinLeft, window.WinTop, window.WinLeft + window.WinWidth, window.WinTop + window.WinHeight);
                        AddBlitRectangle(ref r, sender: window);
                    }

                    window.IsDrawn = true;
                    window.SurfaceValid = true;
                    for (int j = 0, lastJ = BlitCount - 1; j <= lastJ; j++)
                    {
                        entry = BlitList[j];
                        Rect passedRectangle = entry.Rectangle;
                        InvalidateRectangle(windowIndex + 1, rectangle: ref passedRectangle, sender: null);
                        entry.Rectangle = passedRectangle;
                    }

                    if (DrawOverlay && window.Priority < _overlayPriority)
                    {
                        // The caller passes the surface of the display.
                        if (surface!.Lock(ref lockedSurface) >= 0)
                        {
                            for (int j = 0, lastJ = BlitCount - 1; j <= lastJ; j++)
                            {
                                entry = BlitList[j];
                                if (window.WinLeft > entry.Rectangle.Left)
                                {
                                    Rect drawRectangleLeft = entry.Rectangle;
                                    drawRectangleLeft.Left = window.WinLeft;
                                    entry.Rectangle = drawRectangleLeft;
                                }

                                if (window.WinTop > entry.Rectangle.Top)
                                {
                                    Rect drawRectangleTop = entry.Rectangle;
                                    drawRectangleTop.Top = window.WinTop;
                                    entry.Rectangle = drawRectangleTop;
                                }

                                Rect drawRectangleRight = entry.Rectangle;
                                drawRectangleRight.Right += 1;
                                entry.Rectangle = drawRectangleRight;
                                Rect drawRectangleBottom = entry.Rectangle;
                                drawRectangleBottom.Bottom += 1;
                                entry.Rectangle = drawRectangleBottom;
                                if (window.WinLeft + window.WinWidth < entry.Rectangle.Right)
                                {
                                    Rect drawRectangleRightClipped = entry.Rectangle;
                                    drawRectangleRightClipped.Right = window.WinLeft + window.WinWidth;
                                    entry.Rectangle = drawRectangleRightClipped;
                                }

                                if (window.WinTop + window.WinHeight < entry.Rectangle.Bottom)
                                {
                                    Rect drawRectangleBottomClipped = entry.Rectangle;
                                    drawRectangleBottomClipped.Bottom = window.WinTop + window.WinHeight;
                                    entry.Rectangle = drawRectangleBottomClipped;
                                }

                                Rect rectangle = new(entry.Rectangle.Left, entry.Rectangle.Top, entry.Rectangle.Right, entry.Rectangle.Bottom);
                                lockedSurface.ClipRectangle = rectangle;
                                SizedRectangle overlayRectangle = new(WinLeft, WinTop, WinWidth, WinHeight);
                                // The layout of the general screen sets the overlay texture.
                                _foregroundTexture!.DrawTiled(_imageLibraryIndexTFore, area: overlayRectangle, ref lockedSurface);
                            }

                            _ = surface.Unlock();
                        }
                    }

                    BlitCount = 0;
                }
            }

            IsDrawn = true;
            ClearDrawList();
            ClearBlitList();
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(WindowManager)))
            {
                throw;
            }
        }
    }

    // AOWWinManager.pas:157
    public override void Draw(LockedSurface lockedSurface)
    {
        if (_overlayPriority > PendingOverlayPriority)
        {
            foreach (UIComponent? child in Children)
            {
                // No slot of the child list is empty.
                if (child!.Priority >= PendingOverlayPriority && child.Priority < _overlayPriority && child.Visible)
                {
                    child.IsDrawn = false;
                    child.SurfaceValid = false;
                }
            }
        }

        _overlayPriority = PendingOverlayPriority;
        SizedRectangle rectangle = new(WinLeft, WinTop, WinWidth, WinHeight);
        // Validate accepts the manager only with its background texture.
        _backgroundTexture!.DrawTiled(_imageLibraryIndexTBack, area: rectangle, ref lockedSurface);
    }

    // AOWWinManager.pas:449
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        for (int i = Children.Count - 1; i >= 0; i--)
        {
            // No slot of the child list is empty.
            UIComponent child = Children[i]!;
            if (child.Priority >= _overlayPriority)
            {
                bool redraw = child.Redraw;
                child.Handled = false;
                if (!Handled || redraw)
                {
                    child.CheckMouseDown(button, shift, x, y);
                }

                if (child.Handled)
                {
                    Handled = true;
                }
            }
        }

        RaiseMouseDown(button, shift, x, y);
    }

    // AOWWinManager.pas:473
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        for (int i = Children.Count - 1; i >= 0; i--)
        {
            // No slot of the child list is empty.
            UIComponent child = Children[i]!;
            if (child.Priority >= _overlayPriority)
            {
                if (!Handled || child.Redraw)
                {
                    child.CheckMouseUp(button, shift, x, y);
                }

                if (child.Handled)
                {
                    Handled = true;
                }
            }
        }

        RaiseMouseUp(button, shift, x, y);
    }

    // AOWWinManager.pas:494
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        Handled = false;
        _oldCursor = base.Cursor;
        base.Cursor = _defaultCursor;
        if (x < 0)
        {
            x = 0;
        }

        if (y < 0)
        {
            y = 0;
        }

        if (WinWidth <= x)
        {
            x = WinWidth - 1;
        }

        if (WinHeight <= y)
        {
            y = WinHeight - 1;
        }

        for (int i = Children.Count - 1; i >= 0; i--)
        {
            // The child list is UIComponent. The manager shows windows, and the cast stays. No slot of the list is empty.
            WindowControl window = (WindowControl)Children[i]!;
            if (window.Priority >= _overlayPriority)
            {
                if (!Handled || window.Redraw)
                {
                    window.CheckMouseMove(shift, x, y);
                    if (window.Handled)
                    {
                        if (!Handled)
                        {
                            base.Cursor = window.Cursor;
                            if (!window.MouseInside)
                            {
                                window.MouseInside = true;
                                window.RaiseEnter();
                            }
                        }
                        else
                        {
                            if (window.MouseInside)
                            {
                                window.MouseInside = false;
                                window.RaiseExit();
                            }
                        }

                        Handled = true;
                    }
                    else
                    {
                        if (window.MouseInside)
                        {
                            window.MouseInside = false;
                            window.RaiseExit();
                        }
                    }
                }
                else
                {
                    if (window.MouseInside)
                    {
                        window.MouseInside = false;
                        window.RaiseExit();
                    }
                }
            }
        }

        if (base.Cursor != _oldCursor)
        {
            CursorChanged?.Invoke(this, e: EventArgs.Empty);
        }

        RaiseMouseMove(shift, x, y);
    }

    // AOWWinManager.pas:558
    public override void CheckKeyPress(ref byte key)
    {
        Handled = false;
        for (int i = Children.Count - 1; i >= 0; i--)
        {
            // No slot of the child list is empty.
            UIComponent child = Children[i]!;
            if (child.Priority >= _overlayPriority)
            {
                child.CheckKeyPress(ref key);
                if (child.Handled)
                {
                    Handled = true;
                }
            }
        }

        RaiseKeyPress(ref key);
    }

    /// <summary>The text field that takes the typed characters, or null. A port addition for the on-screen keyboard.</summary>
    public Control? FocusedTextField()
    {
        for (int i = Children.Count - 1; i >= 0; i--)
        {
            // No slot of the child list is empty.
            if (Children[i]!.Priority >= _overlayPriority && FocusedTextField(Children[i]!) is { } field)
            {
                return field;
            }
        }

        return null;
    }

    private static Control? FocusedTextField(UIComponent component)
    {
        if (!component.Visible)
        {
            return null;
        }

        if (component is Edit { Editable: true, Redraw: true, Valid: true } edit)
        {
            return edit;
        }

        if (component is Memo { Editable: true, Redraw: true, Valid: true } memo)
        {
            return memo;
        }

        for (int i = component.Children.Count - 1; i >= 0; i--)
        {
            // No slot of the child list is empty.
            if (FocusedTextField(component.Children[i]!) is { } field)
            {
                return field;
            }
        }

        return null;
    }

    // AOWWinManager.pas:578
    public override void CheckKeyDown(ref ushort key, ShiftStates shift)
    {
        Handled = false;
        for (int i = Children.Count - 1; i >= 0; i--)
        {
            // No slot of the child list is empty.
            UIComponent child = Children[i]!;
            if (!Handled && child.Priority >= _overlayPriority && child.Visible)
            {
                child.CheckKeyDown(ref key, shift);
                if (child.Handled)
                {
                    Handled = true;
                }
            }
        }

        if (!Handled)
        {
            RaiseKeyDown(ref key, shift);
        }
    }

    // AOWWinManager.pas:102
    public void SetILTB(InterfaceImageLibrary? value)
    {
        if (value != _backgroundTexture)
        {
            Valid = false;
            _backgroundTexture = value;
        }
    }

    // AOWWinManager.pas:111
    public void SetILTF(InterfaceImageLibrary? value)
    {
        if (value != _foregroundTexture)
        {
            Valid = false;
            _foregroundTexture = value;
        }
    }

    // AOWWinManager.pas:120
    public void SetImageLibraryIndex(int value)
    {
        if (value != _imageLibraryIndexTBack)
        {
            _imageLibraryIndexTBack = value;
            Valid = false;
        }
    }

    // AOWWinManager.pas:129
    public void SetILFIndex(int value)
    {
        if (value != _imageLibraryIndexTFore)
        {
            _imageLibraryIndexTFore = value;
            Valid = false;
        }
    }

    // AOWWinManager.pas:138
    public void SetOverPriority(int value)
    {
        if (value != _overlayPriority || value != PendingOverlayPriority)
        {
            PendingOverlayPriority = value;
            IsDrawn = false;
        }
    }

    // AOWWinManager.pas:147
    public void SetCursor(int value)
    {
        if (value != base.Cursor)
        {
            base.Cursor = value;
            CursorChanged?.Invoke(this, e: EventArgs.Empty);
        }
    }

    [Published]
    public override int Cursor { get => base.Cursor; set => SetCursor(value); }

    [Published]
    public InterfaceImageLibrary? BackgroundTexture { get => _backgroundTexture; set => SetILTB(value); }

    [Published]
    public InterfaceImageLibrary? ForegroundTexture { get => _foregroundTexture; set => SetILTF(value); }

    [Published]
    public int ImageLibraryIndexTBack { get => _imageLibraryIndexTBack; set => SetImageLibraryIndex(value); }

    [Published]
    public int ImageLibraryIndexTFore { get => _imageLibraryIndexTFore; set => SetILFIndex(value); }

    [Published]
    public int OverlayPriority { get => _overlayPriority; set => SetOverPriority(value); }

    // The getter above returns the value Draw has applied. A load saves this one, which is the
    // value set since that draw, and writes it back when the load fails.
    internal int PendingOverlayPriority { get; private set; }

    internal void SetOverlayPriorityImmediately(int value) => _overlayPriority = value;

    // Puts both values back. The next draw applies the pending one, and input reads the applied one.
    internal void RestoreOverlay(int applied, int pending)
    {
        OverlayPriority = pending;
        SetOverlayPriorityImmediately(applied);
    }

    [Published]
    public int BorderLeft { get; set; }

    [Published]
    public int BorderRight { get; set; }

    [Published]
    public int BorderTop { get; set; }

    [Published]
    public int BorderBottom { get; set; }

    [Published]
    public bool DrawOverlay { get; set; }
}
