namespace Aow.Game.UI.Windows;

/// <summary>A window of a <see cref="SidePanelStack"/>.</summary>
/// <param name="window">The window.</param>
/// <param name="hasContent">Tells whether the window has something to show now. Without it the window has no title bar in the stack.</param>
public sealed class SidePanel(Window window, Func<bool> hasContent)
{
    private readonly bool _isDraggable = window.Draggable;
    private readonly bool _isResizable = window.Resizable;

    // The place that the last reset of the layout gave the window on a full image.
    private WindowPlace? _resetPlace;

    // The player moved the window or changed its size before the image became small.
    private bool _isMoved;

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

    internal void EnterStack()
    {
        FullPlace = WindowPlace.Of(Window);
        _isMoved = _resetPlace is { } resetPlace && FullPlace != resetPlace;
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
    }

    /// <summary>Takes the place that the window has now for the one on a full image.</summary>
    internal void KeepPlace() => FullPlace = WindowPlace.Of(Window);

    /// <summary>The player asked for the first layout.</summary>
    internal void ForgetPlace()
    {
        // Zeros are the first layout in the registry too.
        FullPlace = default(WindowPlace) with { AlignHeight = FullPlace.AlignHeight };
        _isMoved = false;
        IsFullVisible = true;
    }

    internal void NoteReset() => _resetPlace = WindowPlace.Of(Window);

    internal void ReturnToMovedPlace()
    {
        if (_isMoved)
        {
            FullPlace.ApplyTo(Window);
        }
    }
}
