using System.Collections.Immutable;
using Aow.Game.UI.Controls;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

/// <summary>
/// The side panels on a small image (issue 778). Their title bars are always visible at the right edge, one below the
/// other. One panel is open at its place in the stack, in the height that is left. A press on a title bar opens its
/// panel. On a full image the stack leaves the windows alone.
/// </summary>
public sealed class SidePanelStack
{
    /// <summary>The rows of the title bar in the frame of a panel.</summary>
    public const int TitleBarHeight = 17;

    // The places of the buttons in a title bar, from the right edge of the window.
    private const int LastButtonOffset = 4;
    private const int ButtonDistance = 14;

    // The panels of one place exclude each other. When two have content, the window in front covers the other one.
    private readonly ImmutableArray<ImmutableArray<SidePanel>> _places;
    private readonly WindowManager _manager;
    private readonly Func<bool> _isShown;
    private readonly Action _titleBarPressed;

    // The windows enter the stack, or a game or a battle starts, before the map tells what is selected. The first frame
    // that shows the stack chooses the open panel, and from then on it follows what the game shows and the player presses.
    private bool _isOpenPlaceChosen;
    private int _openPlace;
    private int _previousPlace;
    private (SidePanel Panel, int OpenPlace, int PreviousPlace)? _interruption;
    private bool _isArranging;

    // The image became full after the last frame. One change of the display resets the layout more than once, and the
    // windows that the player had minimized or closed return to that state at the end of each reset.
    private bool _isReturning;

    /// <param name="manager">The manager that shows the windows.</param>
    /// <param name="isShown">Tells whether the game shows these panels now.</param>
    /// <param name="titleBarPressed">Runs when a press on a title bar opens a panel.</param>
    /// <param name="places">The panels from top to bottom.</param>
    public SidePanelStack(WindowManager manager, Func<bool> isShown, Action titleBarPressed, ImmutableArray<ImmutableArray<SidePanel>> places)
    {
        _manager = manager;
        _isShown = isShown;
        _titleBarPressed = titleBarPressed;
        _places = places;
        for (int i = 0; i < places.Length; i++)
        {
            int place = i;
            foreach (SidePanel panel in places[i])
            {
                panel.Window.Shown += (_, _) => PanelShown(panel, place: place);
                panel.Window.MousePressed += (_, e) => PanelPressed(panel, place: place, press: e);
            }
        }
    }

    /// <summary>True while the image is small.</summary>
    public bool IsActive { get; private set; }

    /// <summary>The game puts the windows back that it had hidden. That opens no panel.</summary>
    public bool IsHeld { get; set; }

    private IEnumerable<SidePanel> Panels => _places.SelectMany(panels => panels);

    public SidePanel? Find(Window window) => Panels.FirstOrDefault(panel => panel.Window == window);

    /// <summary>
    /// A new game or a new battle starts with every panel visible that the player did not close, so the first of them
    /// opens when nothing is selected.
    /// </summary>
    public void Start()
    {
        _isOpenPlaceChosen = false;
        foreach (SidePanel panel in Panels)
        {
            panel.IsFullVisible = !panel.IsClosedByPlayer;
        }
    }

    /// <summary>Takes the windows into the stack or gives them their full places back.</summary>
    public void FollowImage()
    {
        bool isSmall = _manager.IsSmallImage;
        if (isSmall == IsActive)
        {
            return;
        }

        IsActive = isSmall;
        _isReturning = !isSmall;
        _isOpenPlaceChosen = false;
        foreach (SidePanel panel in Panels)
        {
            if (isSmall)
            {
                panel.EnterStack();
            }
            else
            {
                panel.LeaveStack();
            }
        }
    }

    /// <summary>Begins a reset of the layout. The places that the player chose on a full image stay in mind.</summary>
    public void BeginReset()
    {
        FollowImage();
        if (IsActive)
        {
            return;
        }

        foreach (SidePanel panel in Panels)
        {
            panel.BeginReset();
        }
    }

    /// <summary>
    /// Ends a reset of the layout, which gave every window the first place for this image. On a full image the windows
    /// return to the places that the player chose, and a window that the player closed stays closed.
    /// </summary>
    public void FinishReset()
    {
        if (IsActive)
        {
            ForgetCutRows();
            return;
        }

        foreach (SidePanel panel in Panels)
        {
            panel.FinishReset(_manager);
            if (!_isShown())
            {
                continue;
            }

            bool isVisible = _isReturning ? panel.HasContent && panel.IsFullVisible : panel.Window.Visible && !panel.IsClosedByPlayer;
            // A window that gets the same value again goes in front of the others.
            if (panel.Window.Visible != isVisible)
            {
                panel.Window.Visible = isVisible;
            }
        }
    }

    /// <summary>The windows got their places from the registry. They are the places for a full image.</summary>
    /// <param name="chosenWindows">The windows with a place that the player chose. The others have the first layout.</param>
    public void KeepPlaces(IReadOnlyCollection<Window> chosenWindows)
    {
        foreach (SidePanel panel in Panels)
        {
            panel.KeepPlace(isChosen: chosenWindows.Contains(panel.Window));
        }

        ForgetCutRows();
    }

    /// <summary>The player asked for the first layout, so nothing returns to an earlier place.</summary>
    public void ForgetPlaces()
    {
        _isReturning = false;
        foreach (SidePanel panel in Panels)
        {
            panel.ForgetPlace();
        }
    }

    /// <summary>Gives every panel its place in the stack. It runs before each draw and changes only what is not right.</summary>
    public void Arrange()
    {
        _isReturning = false;
        if (!IsActive || !_isShown())
        {
            return;
        }

        if (!_isOpenPlaceChosen)
        {
            ChooseOpenPlace();
            _isOpenPlaceChosen = true;
        }

        FindOpenPlace();
        int[] shownPlaces = [.. Enumerable.Range(0, count: _places.Length).Where(HasPanel)];
        int openHeight = _manager.WinHeight - _manager.BorderBottom - ((shownPlaces.Length - 1) * TitleBarHeight);
        int width = Panels.Max(panel => panel.Window.MinWidth);
        _isArranging = true;
        try
        {
            int top = 0;
            for (int i = 0; i < _places.Length; i++)
            {
                int cutRows = i == _openPlace ? 0 : openHeight - TitleBarHeight;
                foreach (SidePanel panel in _places[i])
                {
                    if (panel.HasContent)
                    {
                        Put(panel.Window, top: top, width: width, height: openHeight - cutRows, cutRows: cutRows);
                    }

                    // A window that gets the same value again goes in front of the others.
                    if (panel.Window.Visible != panel.HasContent)
                    {
                        panel.Window.Visible = panel.HasContent;
                    }
                }

                if (shownPlaces.Contains(i))
                {
                    top += openHeight - cutRows;
                }
            }
        }
        finally
        {
            _isArranging = false;
        }
    }

    /// <summary>
    /// For the small layout of a panel: hides the buttons that minimize and close it, and moves the others to the right
    /// end of the title bar. The stack gives the panel its height, so the smallest height of a full image does not count.
    /// </summary>
    /// <param name="window">The panel.</param>
    /// <param name="removed">The buttons that a stack does not need.</param>
    /// <param name="kept">The other buttons, from right to left.</param>
    public static void ArrangePanel(Window window, ReadOnlySpan<UIComponent> removed, params ReadOnlySpan<UIComponent> kept)
    {
        window.MinHeight = 0;
        foreach (UIComponent button in removed)
        {
            button.Visible = false;
        }

        for (int i = 0; i < kept.Length; i++)
        {
            kept[i].Alignment.RightOffset = LastButtonOffset + (i * ButtonDistance);
        }
    }

    private static void Put(Window window, int top, int width, int height, int cutRows)
    {
        WindowPlace place = new(AlignHeight.Top, RightOffset: 0, TopOffset: top, BottomOffset: 0, Width: width, Height: height);
        if (window.CutRows == cutRows && WindowPlace.Of(window) == place)
        {
            return;
        }

        window.CutRows = cutRows;
        place.ApplyTo(window);
        window.Sized = false;
        // A window below the overlay gets no update, so it takes its new size here.
        window.Setup();
    }

    // The windows got other heights, and the cut rows belong to the old ones. Until the stack takes its places again, the
    // controls would have the height of both together (issue 784).
    private void ForgetCutRows()
    {
        foreach (SidePanel panel in Panels)
        {
            panel.Window.CutRows = 0;
        }
    }

    private bool HasPanel(int place) => _places[place].Any(panel => panel.HasContent);

    // The panel that the player uses: the aiming, then the selection, then a panel that is visible on the full image. The
    // visibility of a panel for a selection says nothing, because a reset of the layout hides it (General.ResetLayout).
    private void ChooseOpenPlace()
    {
        _interruption = null;
        _previousPlace = FindPlace(static panel => panel is { IsOpenedByGame: false, IsFullVisible: true }) ?? 0;
        _openPlace = FindPlace(static panel => panel is { IsOpenedByGame: true, IsInterruption: false }) ?? _previousPlace;
        if (FindPlace(static panel => panel.IsInterruption) is { } place)
        {
            Interrupt(_places[place].First(static panel => panel is { IsInterruption: true, HasContent: true }), place: place);
        }
    }

    // The first place from the top that has such a panel with content.
    private int? FindPlace(Func<SidePanel, bool> condition)
    {
        for (int i = 0; i < _places.Length; i++)
        {
            if (_places[i].Any(panel => panel.HasContent && condition(panel)))
            {
                return i;
            }
        }

        return null;
    }

    // The panel that was open can be gone, because the selection or the aiming ended.
    private void FindOpenPlace()
    {
        if (_interruption is { } interruption && !interruption.Panel.HasContent)
        {
            (_openPlace, _previousPlace) = (interruption.OpenPlace, interruption.PreviousPlace);
            _interruption = null;
        }

        if (!HasPanel(_openPlace))
        {
            _openPlace = HasPanel(_previousPlace) ? _previousPlace : 0;
            _previousPlace = _openPlace;
        }
    }

    private void Interrupt(SidePanel panel, int place)
    {
        _interruption ??= (panel, _openPlace, _previousPlace);
        Open(place);
    }

    private void Open(int place)
    {
        if (place != _openPlace)
        {
            _previousPlace = _openPlace;
            _openPlace = place;
        }
    }

    private void PanelShown(SidePanel panel, int place)
    {
        // A reset of the layout shows the panels without a selection, and that opens nothing.
        if (!IsActive || IsHeld || _isArranging || !panel.IsOpenedByGame)
        {
            return;
        }

        panel.IsFullVisible = true;
        if (panel.IsInterruption)
        {
            Interrupt(panel, place: place);
        }
        else
        {
            Open(place);
        }
    }

    private void PanelPressed(SidePanel panel, int place, MouseEventArgs press)
    {
        // The window reports a press on one of its buttons too.
        if (IsActive && place != _openPlace && press.Button == MouseButton.Left && press.Y < panel.Window.WinTop + TitleBarHeight
            && !panel.Window.Children.Any(child => child.Handled))
        {
            _titleBarPressed();
            if (panel.IsClosedByPlayer)
            {
                panel.IsClosedByPlayer = false;
                panel.IsFullVisible = true;
            }

            Open(place);
        }
    }
}
