// Translated from AoWBookWindow.pas.
using Aow.Game.Draw;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Grids;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

// completion event, first frame, previous surface validity, page turn, animating, saved page
// surface, page-turn mode
public sealed partial class BookWindow(Component? owner) : Window(owner)
{

    [Published]
    public event EventHandler? AnimationEnded;
    private bool _firstAnimationFrame;
    private bool _previousSurfaceValid;

    public PageTurnControl PageTurn { get; } = new PageTurnControl();
    public bool Animating { get; set; }

    private Surface? _pageSurface;
    private PageTurnMode _pageTurnMode;

    // AoWBookWindow.pas:78
    public override void Update()
    {
        if (Visible && Animating)
        {
            SurfaceValid = false;
            if (!PageTurn.UpdateScene())
            {
                Animating = false;
                AnimationEnded?.Invoke(this, e: EventArgs.Empty);
            }
        }

        base.Update();
    }

    // AoWBookWindow.pas:59
    public override void SetVisible(bool isVisible)
    {
        if (isVisible != Visible)
        {
            Animating = false;
            if (FreeSurfaceOnHide)
            {
                _pageSurface = null;
            }
        }

        base.SetVisible(isVisible);
    }

    // AoWBookWindow.pas:113
    public override void DrawSurface(Surface? surface)
    {
        _previousSurfaceValid = SurfaceValid;
        base.DrawSurface(surface);
        if (_previousSurfaceValid && Animating)
        {
            Blit(surface);
        }
    }

    // AoWBookWindow.pas:186
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = Animating;
        if (!Animating)
        {
            base.CheckMouseDown(button, shift, x, y);
        }
        else if (shift.AllowsCommand)
        {
            if (x > WinLeft - 1 && x < WinLeft + WinWidth && y > WinTop - 1 && y < WinTop + WinHeight)
            {
                EndAnimation();
            }
        }
    }

    private void EndAnimation()
    {
        SurfaceValid = false;
        Animating = false;
        AnimationEnded?.Invoke(this, e: EventArgs.Empty);
    }

    // AoWBookWindow.pas:199
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = Animating;
        if (!Animating)
        {
            base.CheckMouseUp(button, shift, x, y);
        }
    }

    // AoWBookWindow.pas:205
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        Handled = Animating;
        if (!Animating)
        {
            base.CheckMouseMove(shift, x, y);
        }
    }

    // AoWBookWindow.pas:92
    public void StartAnimation(PageTurnMode mode)
    {
        if (BackSurface is not null && _pageSurface is not null)
        {
            Rect sourceRectangle = new(0, 0, WinWidth, WinHeight);
            LockedSurface source = BackSurface.Lock().SurfaceOrDefault;
            LockedSurface destination = _pageSurface.Lock().SurfaceOrDefault;
            _ = LockedSurface.BlitSurfaceDescriptionRectangleClipped(source, sourceRectangle: sourceRectangle, destination, 0, 0);
            _ = _pageSurface.Unlock();
            _ = BackSurface.Unlock();
            PageTurn.SetPageDimensions(271, 368);
            PageTurn.Speed = 15;
            PageTurn.Start(mode);
            _pageTurnMode = mode;
            IsDrawn = false;
            Animating = true;
            _firstAnimationFrame = true;
        }
    }
}
