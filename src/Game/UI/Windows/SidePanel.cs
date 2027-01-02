using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Windows;

/// <summary>A window of a <see cref="SidePanelStack"/>.</summary>
public sealed class SidePanel
{
    private readonly Func<bool> _hasContent;
    private readonly bool _isDraggable;
    private readonly bool _isResizable;

    // The place that the first layout of this image gives the window.
    private WindowPlace? _firstPlace;

    private bool _isInStack;

    /// <param name="window">The window.</param>
    /// <param name="hasContent">Tells whether the window has something to show now. Without it the window has no title bar in the stack.</param>
    public SidePanel(Window window, Func<bool> hasContent)
    {
        Window = window;
        _hasContent = hasContent;
        _isDraggable = window.Draggable;
        _isResizable = window.Resizable;
        window.PlacedByPlayer += (_, _) => NotePlace();
    }

    public Window Window { get; }
    public bool HasContent => _hasContent();

    /// <summary>The window opens in the stack when the game shows it.</summary>
    public bool IsOpenedByGame { get; init; }

    /// <summary>The stack returns to the panel from before when the game hides this window, whatever the player opened in between.</summary>
    public bool IsInterruption { get; init; }

    /// <summary>While the image is small, the place that the window has on a full one.</summary>
    public WindowPlace FullPlace { get; private set; }

    /// <summary>While the image is small, whether the window is visible on a full one. The player can have minimized or closed it there.</summary>
    public bool IsFullVisible { get; set; } = true;

    /// <summary>The player closed the window with its button or with the one in the bottom bar, and did not open it again.</summary>
    public bool IsClosedByPlayer { get; set; }

    /// <summary>
    /// The place that the player gave the window on a full image, in this run or in an earlier one, or null when it has the
    /// one of the first layout. It can be larger than the image of today. Only a gesture of the player sets it, so nothing
    /// that the program does to the window later is taken for a choice.
    /// </summary>
    internal WindowPlace? PlayerPlace { get; private set; }

    internal void EnterStack()
    {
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
    internal void KeepPlace(bool isChosen) => PlayerPlace = isChosen ? WindowPlace.Of(Window) : null;

    /// <summary>The player asked for the first layout.</summary>
    internal void ForgetPlace()
    {
        PlayerPlace = null;
        IsClosedByPlayer = false;
        IsFullVisible = true;
    }

    /// <summary>The window has the first place for this full image, and returns to the one of the player.</summary>
    internal void FinishReset(WindowManager manager)
    {
        _firstPlace = WindowPlace.Of(Window).LimitedTo(Window).FitInto(manager);
        PlayerPlace?.FitInto(manager).ApplyTo(Window);
    }

    // A window that the player puts back to the first layout follows the image again.
    private void NotePlace()
    {
        if (!_isInStack)
        {
            WindowPlace place = WindowPlace.Of(Window);
            PlayerPlace = place == _firstPlace ? null : place;
        }
    }
}
