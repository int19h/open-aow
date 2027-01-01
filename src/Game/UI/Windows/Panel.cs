// Translated from AoWPanel.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.UI.Windows;

// { The AoWPanel unit of aowInt.dpl: TAOWPanel, a window inside a window (Window), drawn into
//   its owner's surface. Its controls are positioned relative to it and read its AbsoluteLeft and
//   AbsoluteTop (or WindowRelativeLeft and WindowRelativeTop during Update) so the panel's own
//   coordinates never change. A panel can belong to a tab of a TAOWTabPanel (TabPanel and
//   OwnerItem): it is then visible only while its tab is selected. }
// Fields: _tabPanel, _window.
public sealed partial class Panel : BaseWindow
{
    private TabPanel? _tabPanel;
    [AllowNull]
    private BaseWindow _window;

    /// <summary>
    /// The part that the texture of a panel without a frame fills, relative to the panel. Without a value it is the
    /// whole panel. A panel that is lower than its picture shows another part of the picture with it (issue 778).
    /// </summary>
    public SizedRectangle? TextureArea { get; set; }

    // AoWPanel.pas:63
    public Panel(Component? owner) : base(owner) => CaptureInput = true;

    // AoWPanel.pas:69
    public override void Dispose()
    {
        if (_tabPanel is not null)
        {
            int indexOf = _tabPanel.Panels.IndexOf(this);
            _tabPanel.Panels.RemoveAt(indexOf);
        }

        base.Dispose();
    }

    // AoWPanel.pas:235
    // { SetSize: at least as large as the frame corners, kept inside the window, at least MinWidth by
    //   MinHeight; the panel uses the window's window manager }
    public override void SetSize()
    {
        if (!Visible && _tabPanel is not null && _tabPanel.Selected == OwnerItem)
        {
            SetVisibleWithoutUpdate(true);
        }

        switch (WindowStyle)
        {
            case Style.Normal:
            case Style.Hollow:
                LibraryImage frameCorner = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame);
                LibraryImage frameRight = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopRight);
                if (frameCorner.Width + frameRight.Width > WinWidth)
                {
                    SetWinWidthWithoutInvalidate(frameCorner.Width + frameRight.Width);
                }

                LibraryImage frameBottom = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomLeft);
                if (frameCorner.Height + frameBottom.Height > WinHeight)
                {
                    SetWinHeightWithoutInvalidate(frameCorner.Height + frameBottom.Height);
                }

                if (_window.WinWidth < WinLeft + WinWidth)
                {
                    FitLeft(_window.WinWidth - WinWidth);
                }

                if (WinLeft < 0)
                {
                    FitLeft(0);
                    if (_window.WinWidth < WinLeft + WinWidth)
                    {
                        FitWidth(_window.WinWidth - WinLeft);
                    }
                }

                if (_window.ContentHeight < WinTop + WinHeight)
                {
                    FitTop(_window.ContentHeight - WinHeight);
                }

                if (WinTop < 0)
                {
                    FitTop(0);
                    if (_window.ContentHeight < WinTop + WinHeight)
                    {
                        FitHeight(_window.ContentHeight - WinTop);
                    }
                }

                break;
            case Style.Borderless:
            case Style.Blank:
                if (_window.WinWidth < WinLeft + WinWidth)
                {
                    FitLeft(_window.WinWidth - WinWidth);
                }

                if (WinLeft < 0)
                {
                    FitLeft(0);
                    if (_window.WinWidth < WinLeft + WinWidth)
                    {
                        FitWidth(_window.WinWidth - WinLeft);
                    }
                }

                if (_window.ContentHeight < WinTop + WinHeight)
                {
                    FitTop(_window.ContentHeight - WinHeight);
                }

                if (WinTop < 0)
                {
                    FitTop(0);
                    if (_window.ContentHeight < WinTop + WinHeight)
                    {
                        FitHeight(_window.ContentHeight - WinTop);
                    }
                }

                break;
            default:
                break;
        }

        if (MinWidth > 0 && MinWidth > WinWidth)
        {
            SetWinWidthWithoutInvalidate(MinWidth);
        }

        if (MinHeight > 0 && MinHeight > WinHeight)
        {
            SetWinHeightWithoutInvalidate(MinHeight);
        }

        if (_window.WindowManagerOrNull is not null)
        {
            WindowManager = _window.WindowManager;
        }

        SurfaceValid = false;
        if (WindowStyle == Style.Blank)
        {
            Masked = true;
        }

        base.SetSize();
    }

    // AoWPanel.pas:297
    // { Setup: like TAoWComponent.Setup, with the controls set up while the panel is moved by the
    //   position of a panel it sits in }
    // A tick records the kind Update (deviations.md section 130).
    public override void Setup()
    {
        try
        {
            if (!Valid)
            {
                Validate();
            }

            if (Valid)
            {
                bool switched = FollowImage(_window.WindowManagerOrNull);
                if (!Sized)
                {
                    SetSize();
                }

                if (!Aligned)
                {
                    ReAlign();
                }

                if (!Sized)
                {
                    SetSize();
                }

                for (int i = 0, last = Children.Count - 1; i <= last; i++)
                {
                    // No slot of the child list is empty.
                    Children[i].Setup();
                }

                BlitCount = 0;
                DrawCount = 0;
                if (switched)
                {
                    RaiseLayoutSwitched();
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

    // AoWPanel.pas:333
    // { Update: when the panel moved or changed size, its old rectangle is redrawn in the owner }
    public override void Update()
    {
        Rect redrawRectangle;
        if (Visible)
        {
            RaiseUpdate();

            for (int i = 0, last = Children.Count - 1; i <= last; i++)
            {
                // No slot of the child list is empty.
                Children[i]!.Update();
            }

            if (OldRectangle.Width > 0 && OldRectangle.Height > 0 && (OldRectangle.Left != WinLeft || OldRectangle.Top != WinTop || OldRectangle.Width != WinWidth || OldRectangle.Height != WinHeight))
            {
                // The owner is a window or a panel of one, so it has an owner itself.
                redrawRectangle = OwnerComponent!.OwnerComponent!.OwnerComponent is null
                    ? new Rect(OldRectangle.Left, OldRectangle.Top, OldRectangle.Left + OldRectangle.Width - 1, OldRectangle.Top + OldRectangle.Height - 1)
                    : new Rect(OwnerComponent.WindowRelativeLeft + OldRectangle.Left, OwnerComponent.WindowRelativeTop + OldRectangle.Top, OwnerComponent.WindowRelativeLeft + OldRectangle.Left + OldRectangle.Width - 1, OwnerComponent.WindowRelativeTop + OldRectangle.Top + OldRectangle.Height - 1);

                _ = Masked ? OwnerComponent.AddDrawRectangle(redrawRectangle, sender: this) : OwnerComponent.AddBlitRectangle(redrawRectangle, sender: this);
            }

            OldRectangle = new SizedRectangle(WinLeft, WinTop, WinWidth, WinHeight);
        }
        else
        {
            if (IsHidden)
            {
                // The owner is a window or a panel of one, so it has an owner itself.
                redrawRectangle = OwnerComponent!.OwnerComponent!.OwnerComponent is null
                    ? new Rect(WinLeft, WinTop, WinLeft + WinWidth - 1, WinTop + WinHeight - 1)
                    : new Rect(OwnerComponent.WindowRelativeLeft + WinLeft, OwnerComponent.WindowRelativeTop + WinTop, OwnerComponent.WindowRelativeLeft + WinLeft + WinWidth - 1, OwnerComponent.WindowRelativeTop + WinTop + WinHeight - 1);

                _ = OwnerComponent.AddDrawRectangle(redrawRectangle, sender: this);
                IsHidden = false;
            }
        }

        SurfaceValid = IsDrawn;
        IsDrawn = false;
        Redraw = true;
    }

    // AoWPanel.pas:97
    // { InvalidateRect: the controls from Index on that ARect touches are redrawn (windows are asked to
    //   invalidate the rectangle themselves), then the windows above the panel in its owner }
    public override Rect InvalidateRectangle(int index, Rect rectangle, UIComponent? sender)
    {
        if (Valid && Visible && WindowStyle != Style.Blank)
        {
            rectangle = AddDrawRectangle(rectangle, sender);
        }

        int absoluteLeft = AbsoluteLeft;
        int absoluteTop = AbsoluteTop;
        for (int i = index, last = Children.Count - 1; i <= last; i++)
        {
            UIComponent? child = Children[i];
            // No slot of the child list is empty.
            if (child.Visible)
            {
                if (((absoluteLeft + child.WinLeft >= rectangle.Left && absoluteLeft + child.WinLeft <= rectangle.Right) || (absoluteLeft + child.WinLeft <= rectangle.Left && rectangle.Left <= absoluteLeft + child.WinLeft + child.WinWidth)) && ((absoluteTop + child.WinTop >= rectangle.Top && absoluteTop + child.WinTop <= rectangle.Bottom) || (absoluteTop + child.WinTop <= rectangle.Top && rectangle.Top <= absoluteTop + child.WinTop + child.WinHeight)) && child != sender)
                {
                    if (child is BaseWindow)
                    {
                        rectangle = child.InvalidateRectangle(0, rectangle, sender: this);
                    }
                    else
                    {
                        if (child.IsDrawn)
                        {
                            child.IsDrawn = false;
                            if (child.Masked)
                            {
                                Rect childRectangle = new(absoluteLeft + child.WinLeft, absoluteTop + child.WinTop, absoluteLeft + child.WinLeft + child.WinWidth, absoluteTop + child.WinTop + child.WinHeight);
                                _ = AddDrawRectangle(childRectangle, sender: this);
                            }
                        }
                    }
                }
            }
        }

        if (OwnerComponent != sender)
        {
            // A panel lies in its owner.
            int indexOf = OwnerComponent!.Children.IndexOf(this);
            rectangle = OwnerComponent.InvalidateRectangle(indexOf + 1, rectangle, sender: this);
        }

        return rectangle;
    }

    // AoWPanel.pas:82
    // A panel lies in its owner.
    public override Rect AddBlitRectangle(Rect rectangle, UIComponent? sender) => OwnerComponent!.AddBlitRectangle(rectangle, sender: this);

    // AoWPanel.pas:87
    public override Rect AddDrawRectangle(Rect rectangle, UIComponent? sender)
    {
        if (Masked)
        {
            // A panel lies in its owner.
            rectangle = OwnerComponent!.AddDrawRectangle(rectangle, sender: this);
        }

        if (WindowStyle != Style.Blank)
        {
            rectangle = base.AddDrawRectangle(rectangle, sender);
        }

        return rectangle;
    }

    // AoWPanel.pas:76
    public override void SetOwner(UIComponent? newOwner)
    {
        base.SetOwner(newOwner);
        // The owner is a UIComponent. This panel sits in a window, and the cast stays.
        _window = (BaseWindow?)OwnerComponent;
    }

    // AoWPanel.pas:191
    public override void SetVisible(bool isVisible)
    {
        if (isVisible != Visible)
        {
            SetVisibleWithoutUpdate(isVisible);
            if (!Visible)
            {
                IsHidden = true;
                RaiseHide();
            }
            else
            {
                IsDrawn = false;
                if (!IsHidden)
                {
                    BackRectangle = new SizedRectangle(WinLeft, WinTop, WinWidth, WinHeight);
                }

                // deviations.md section 96
                IsHidden = GateSwitches.EmulateOriginalBugs;
                RaiseShow();
            }
        }

        if (Visible)
        {
            if (!Valid || !Aligned || !Sized)
            {
                Setup();
            }

            ClearBlitList();
            ClearDrawList();
            IsDrawn = false;
            SetPriority(Priority);
        }
    }

    // AoWPanel.pas:391
    // { Draw: the background (redrawn only in the dirty rectangles once the surface is valid), then
    //   the controls that need it; the rectangles of redrawn controls are passed on to the controls
    //   above them and blitted }
    public override void Draw(LockedSurface lockedSurface)
    {
        Rect blitRectangle;
        int absoluteLeft = AbsoluteLeft;
        int absoluteTop = AbsoluteTop;
        void DrawBack()
        {
            if (WindowStyle != Style.Blank)
            {
                switch (WindowStyle)
                {
                    case Style.Normal:
                        SizedRectangle filledFrameRectangle = new(absoluteLeft, absoluteTop, WinWidth, WinHeight);
                        // Validate accepts the control, and picks its style, by the libraries that it has.
                        ImageLibraryFrame!.DrawFrame(ImageLibraryIndexFrame, area: filledFrameRectangle, ref lockedSurface);
                        LibraryImage topEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.TopEdge);
                        LibraryImage bottomEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.BottomEdge);
                        LibraryImage leftEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.LeftEdge);
                        LibraryImage rightEdge = ImageDraw.Required(ImageLibraryFrame, index: ImageLibraryIndexFrame + FramePiece.RightEdge);
                        SizedRectangle interiorRectangle = new(absoluteLeft + leftEdge.Width, absoluteTop + topEdge.Height, WinWidth - leftEdge.Width - rightEdge.Width, WinHeight - topEdge.Height - bottomEdge.Height);
                        ImageLibraryTexture!.DrawTiled(ImageLibraryIndexTexture, area: interiorRectangle, ref lockedSurface);
                        break;
                    case Style.Hollow:
                        SizedRectangle frameRectangle = new(absoluteLeft, absoluteTop, WinWidth, WinHeight);
                        ImageLibraryFrame!.DrawFrame(ImageLibraryIndexFrame, area: frameRectangle, ref lockedSurface);
                        break;
                    case Style.Borderless:
                        SizedRectangle texture = TextureArea ?? new SizedRectangle(0, 0, WinWidth, WinHeight);
                        SizedRectangle borderlessRectangle = new(absoluteLeft + texture.Left, absoluteTop + texture.Top, texture.Width, texture.Height);
                        ImageLibraryTexture!.DrawTiled(ImageLibraryIndexTexture, area: borderlessRectangle, ref lockedSurface);
                        break;
                    case Style.Blank:
                    default:
                        break;
                }

                blitRectangle = new Rect(lockedSurface.ClipRectangle.Left, lockedSurface.ClipRectangle.Top, lockedSurface.ClipRectangle.Right, lockedSurface.ClipRectangle.Bottom);
                // A panel lies in its owner.
                _ = OwnerComponent!.AddBlitRectangle(blitRectangle, sender: this);
            }
        }

        try
        {
            if (Valid && Visible)
            {
                if (absoluteLeft < lockedSurface.ClipRectangle.Right && absoluteLeft > lockedSurface.ClipRectangle.Left)
                {
                    Rect clipRectangle = lockedSurface.ClipRectangle;
                    clipRectangle.Left = absoluteLeft;
                    lockedSurface.ClipRectangle = clipRectangle;
                }

                if (absoluteTop < lockedSurface.ClipRectangle.Bottom && absoluteTop > lockedSurface.ClipRectangle.Top)
                {
                    Rect clipRectangleTop = lockedSurface.ClipRectangle;
                    clipRectangleTop.Top = absoluteTop;
                    lockedSurface.ClipRectangle = clipRectangleTop;
                }

                if (absoluteLeft + WinWidth > lockedSurface.ClipRectangle.Left && absoluteLeft + WinWidth < lockedSurface.ClipRectangle.Right)
                {
                    Rect clipRectangleRight = lockedSurface.ClipRectangle;
                    clipRectangleRight.Right = absoluteLeft + WinWidth;
                    lockedSurface.ClipRectangle = clipRectangleRight;
                }

                if (absoluteTop + WinHeight > lockedSurface.ClipRectangle.Top && absoluteTop + WinHeight < lockedSurface.ClipRectangle.Bottom)
                {
                    Rect clipRectangleBottom = lockedSurface.ClipRectangle;
                    clipRectangleBottom.Bottom = absoluteTop + WinHeight;
                    lockedSurface.ClipRectangle = clipRectangleBottom;
                }

                DirtyRectangle entry;
                Rect oldClip = default;
                if (SurfaceValid)
                {
                    for (int j = 0, last = DrawCount - 1; j <= last; j++)
                    {
                        entry = DrawList[j];
                        oldClip = lockedSurface.ClipRectangle;
                        // A panel can reach past a surface smaller than its layout (issue 663). Only the part
                        // on the surface is drawn.
                        Rect entryRectangle = new(entry.Rectangle.Left, entry.Rectangle.Top, entry.Rectangle.Right + 1, entry.Rectangle.Bottom + 1);
                        if (entryRectangle.Intersect(lockedSurface.Bounds) is { } drawnRectangle)
                        {
                            lockedSurface.ClipRectangle = drawnRectangle;
                            DrawBack();
                            lockedSurface.ClipRectangle = oldClip;
                        }

                        entry.Rectangle = InvalidateRectangle(0, entry.Rectangle, sender: entry.Owner);
                    }
                }
                else
                {
                    DrawBack();
                    RaiseDrawBack(lockedSurface: lockedSurface);
                }

                DrawCount = 0;
                IsDrawn = SurfaceValid;
                for (int childIndex = 0, lastI = Children.Count - 1; childIndex <= lastI; childIndex++)
                {
                    UIComponent? child = Children[childIndex];
                    // No slot of the child list is empty.
                    if (child.Valid && child.Visible && (!IsDrawn || !child.IsDrawn))
                    {
                        child.IsDrawn = false;
                        if (!IsDrawn && child is BaseWindow)
                        {
                            child.SurfaceValid = false;
                        }

                        child.Draw(lockedSurface);
                        child.FirstDraw = child.IsDrawn;
                        child.IsDrawn = true;
                        for (int j = 0, last = DrawCount - 1; j <= last; j++)
                        {
                            entry = DrawList[j];
                            entry.Rectangle = InvalidateRectangle(childIndex + 1, entry.Rectangle, sender: null);
                        }

                        DrawCount = 0;
                        if (!IsDrawn || !child.FirstDraw)
                        {
                            blitRectangle = new Rect(absoluteLeft + child.WinLeft, absoluteTop + child.WinTop, absoluteLeft + child.WinLeft + child.WinWidth, absoluteTop + child.WinTop + child.WinHeight);
                            // A panel lies in its owner.
                            _ = OwnerComponent!.AddBlitRectangle(blitRectangle, sender: this);
                            blitRectangle = new Rect(absoluteLeft + child.WinLeft, absoluteTop + child.WinTop, absoluteLeft + child.WinLeft + child.WinWidth - 1, absoluteTop + child.WinTop + child.WinHeight - 1);
                            _ = InvalidateRectangle(childIndex + 1, rectangle: blitRectangle, sender: child);
                        }
                    }
                }

                RaiseDraw(lockedSurface: lockedSurface);

                IsDrawn = SurfaceValid;
                lockedSurface.ClipRectangle = oldClip;
                SurfaceValid = true;
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(Panel)))
            {
                throw;
            }
        }
    }

    // The panel's rectangle on the screen: its own position moved by its window's position.
    private SizedRectangle AbsoluteArea() => new(AbsoluteLeft, AbsoluteTop, WinWidth, WinHeight);

    // AoWPanel.pas:513
    // { CheckMouseDown: the controls first (from the top), with the panel's absolute origin read
    //   through AbsoluteLeft and AbsoluteTop. }
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (Visible)
        {
            SizedRectangle absolute = AbsoluteArea();
            if (WindowOrNull is not null)
            {
                Handled = _window.Handled;
            }

            for (int i = Children.Count - 1; i >= 0; i--)
            {
                UIComponent? child = Children[i];
                // No slot of the child list is empty.
                child.Handled = false;
                if ((!Handled || child.Redraw) && child.Visible && child.CaptureInput)
                {
                    child.CheckMouseDown(button, shift, x, y);
                }

                if (child.Handled)
                {
                    Handled = true;
                }

                if (child.Handled)
                {
                    child.Redraw = true;
                }
            }

            if (x > absolute.Left - 1 && x < absolute.Left + WinWidth && y > absolute.Top - 1 && y < absolute.Top + WinHeight)
            {
                Handled = true;
                Redraw = true;
                RaiseMouseDown(button, shift, x, y);
            }
        }
    }

    // AoWPanel.pas:558
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (Visible)
        {
            SizedRectangle absolute = AbsoluteArea();
            if (WindowOrNull is not null)
            {
                Handled = _window.Handled;
            }

            for (int i = Children.Count - 1; i >= 0; i--)
            {
                UIComponent? child = Children[i];
                // No slot of the child list is empty.
                child.Handled = false;
                if ((!Handled || child.Redraw) && child.Visible && child.CaptureInput)
                {
                    child.CheckMouseUp(button, shift, x, y);
                }

                if (child.Handled)
                {
                    Handled = true;
                }
            }

            if (x > absolute.Left - 1 && x < absolute.Left + WinWidth && y > absolute.Top - 1 && y < absolute.Top + WinHeight)
            {
                Handled = true;
                RaiseMouseUp(button, shift, x, y);
            }
        }
    }

    // AoWPanel.pas:600
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (Visible)
        {
            SizedRectangle absolute = AbsoluteArea();
            if (WindowOrNull is not null)
            {
                Handled = _window.Handled;
            }

            for (int i = Children.Count - 1; i >= 0; i--)
            {
                UIComponent? child = Children[i];
                // No slot of the child list is empty.
                child.Handled = false;
                if ((!Handled || child.Redraw || child.ToolTipCount > 0) && child.Visible && child.CaptureInput)
                {
                    child.CheckMouseMove(shift, x, y);
                }

                if (child.Handled)
                {
                    Handled = true;
                }
            }

            if (x > absolute.Left - 1 && x < absolute.Left + WinWidth && y > absolute.Top - 1 && y < absolute.Top + WinHeight)
            {
                Handled = true;
                RaiseMouseMove(shift, x, y);
            }
        }
    }

    // AoWPanel.pas:138
    public override void DetachMenuBar() => _tabPanel = null;

    // AoWPanel.pas:145
    // { SetTabPanel moves the panel from the panel list of its old tab panel to the list of the new
    //   one, in priority order }
    public void SetTabPanel(TabPanel? tabPanel)
    {
        if (tabPanel != _tabPanel)
        {
            int index;
            Panel listedPanel;
            if (_tabPanel is not null)
            {
                index = 0;
                while (index < _tabPanel.Panels.Count)
                {
                    listedPanel = _tabPanel.Panels[index];
                    if (listedPanel == this)
                    {
                        _tabPanel.Panels.RemoveAt(index);
                        index = _tabPanel.Panels.Count;
                    }

                    index += 1;
                }
            }

            _tabPanel = tabPanel;
            if (_tabPanel is not null)
            {
                index = 0;
                int newIndex = -1;
                while (index < _tabPanel.Panels.Count)
                {
                    listedPanel = _tabPanel.Panels[index];
                    if (listedPanel.Priority > Priority)
                    {
                        newIndex = index;
                        index = _tabPanel.Panels.Count;
                    }

                    index += 1;
                }

                if (newIndex == -1)
                {
                    _tabPanel.Panels.Add(this);
                }
                else
                {
                    _tabPanel.Panels.Insert(newIndex, item: this);
                }
            }
        }
    }

    // AoWPanel.pas:228
    public void SetWindow(BaseWindow? window) => SetOwner(window);

    // The window the panel lies in. A panel has none until its form gives it one.
    [Published]
    [AllowNull]
    public BaseWindow Window { get => _window; set => SetWindow(value); }

    public BaseWindow? WindowOrNull => Window;

    [Published]
    public TabPanel? TabPanel { get => _tabPanel; set => SetTabPanel(value); }
}
