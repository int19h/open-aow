namespace Aow.Game.UI.Windows;

/// <summary>A window of a <see cref="SidePanelStack"/>.</summary>
/// <param name="window">The window.</param>
/// <param name="hasContent">Tells whether the window has something to show now. Without it the window has no title bar in the stack.</param>
public sealed class SidePanel(Window window, Func<bool> hasContent)
{
    private readonly bool _isDraggable = window.Draggable;
    private readonly bool _isResizable = window.Resizable;

    // The place that the last reset of the layout gave the window on a full image.
    private WindowPlace? ResetPlace { get; set; }

    // The player had moved the window or changed its size before the image became small, or in an earlier run.
    private bool _isMoved;

    private bool _isInStack;

    public Window Window { get; } = window;
    public bool HasContent => hasContent();

    /// <summary>The window opens in the stack when the game shows it.</summary>
    public bool IsOpenedByGame { get; init; }

    /// <summary>The stack returns to the panel from before when the game hides this window, whatever the player opened in between.</summary>
    public bool IsInterruption { get; init; }

    /// <summary>While the image is small, the place that the window has on a full one.</summary>
    public WindowPlace FullPlace { get; private set; }

    /// <summary>While the image is small, whether the window is visible on a full one. The player can have minimized or closed it there.</summary>
    public bool IsFullVisible { get; set; } = true;

    /// <summary>The place that the player gave the window on a full image, or null when it has the one of the first layout.</summary>
    internal WindowPlace? PlayerPlace
    {
        get
        {
            WindowPlace place = _isInStack ? FullPlace : WindowPlace.Of(Window);
            bool isMoved = _isInStack || ResetPlace is not { } resetPlace ? _isMoved : place != resetPlace;
            return isMoved ? place : null;
        }
    }

    internal void EnterStack()
    {
        _isMoved = PlayerPlace is not null;
        FullPlace = WindowPlace.Of(Window);
        _isInStack = true;
        IsFullVisible = Window.Visible || !HasContent;
        Window.Draggable = false;
        Window.Resizable = false;
    }

    internal void LeaveStack()
    {
        Window.CutRows = 0;
        Window.Draggable = _isDraggable;
        Window.Resizable = _isResizable;
        FullPlace.ApplyTo(Window);
        _isInStack = false;
    }

    /// <summary>The window got the place that it had at the end of the last run.</summary>
    internal void KeepPlace(bool isMoved)
    {
        FullPlace = WindowPlace.Of(Window);
        _isMoved = isMoved;
    }

    /// <summary>The player asked for the first layout.</summary>
    internal void ForgetPlace()
    {
        _isMoved = false;
        IsFullVisible = true;
    }

    internal void NoteReset() => ResetPlace = WindowPlace.Of(Window);

    internal void ReturnToMovedPlace()
    {
        if (_isMoved)
        {
            FullPlace.ApplyTo(Window);
        }
    }
}
