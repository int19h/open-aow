using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Windows;

/// <summary>A window of a <see cref="SidePanelStack"/>.</summary>
/// <param name="window">The window.</param>
/// <param name="hasContent">Tells whether the window has something to show now. Without it the window has no title bar in the stack.</param>
public sealed class SidePanel(Window window, Func<bool> hasContent)
{
    private readonly bool _isDraggable = window.Draggable;
    private readonly bool _isResizable = window.Resizable;

    // The place that the player gave the window on a full image, in this run or in an earlier one. It can be larger than
    // the image of today. Null is the first layout.
    private WindowPlace? _chosenPlace;

    // The place that the window has on a full image while the player leaves it alone. The last reset of the layout gave it.
    private WindowPlace _givenPlace = WindowPlace.Of(window);

    // The first layout of that reset.
    private WindowPlace? _firstPlace;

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

    /// <summary>The player closed the window with its button or with the one in the bottom bar, and did not open it again.</summary>
    public bool IsClosedByPlayer { get; set; }

    /// <summary>The place that the player gave the window on a full image, or null when it has the one of the first layout.</summary>
    internal WindowPlace? PlayerPlace
    {
        get
        {
            WindowPlace place = WindowPlace.Of(Window);
            return _isInStack || place == _givenPlace ? _chosenPlace : place == _firstPlace ? null : place;
        }
    }

    internal void EnterStack()
    {
        _chosenPlace = PlayerPlace;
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
    internal void KeepPlace(bool isChosen)
    {
        _givenPlace = WindowPlace.Of(Window);
        _chosenPlace = isChosen ? _givenPlace : null;
    }

    /// <summary>The player asked for the first layout.</summary>
    internal void ForgetPlace()
    {
        _chosenPlace = null;
        _givenPlace = _isInStack ? FullPlace : WindowPlace.Of(Window);
        IsClosedByPlayer = false;
        IsFullVisible = true;
    }

    /// <summary>A reset of the layout on a full image begins. It gives the window another place.</summary>
    internal void BeginReset() => _chosenPlace = PlayerPlace;

    /// <summary>The window has the first place for this full image, and returns to the one of the player.</summary>
    internal void FinishReset(WindowManager manager)
    {
        _firstPlace = WindowPlace.Of(Window);
        _chosenPlace?.FitInto(manager).ApplyTo(Window);
        _givenPlace = WindowPlace.Of(Window);
    }
}
