using System.Collections.Immutable;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// What the registry keeps of the windows from one run to the next (issue 792).
public sealed partial class General
{
    // The lowest image of a host and more rows than a display has.
    private const int LowestImageHeight = 320;
    private const int HighestImageHeight = 16_384;

    private (WindowLayoutSlot Slot, Window Window)[] RegistryPanels => [
        (WindowLayoutSlot.Scanner, UI.ScannerWindow.MainWindow),
        (WindowLayoutSlot.PlayerInfo, UI.PlayerInfoWindow.MainWindow),
        (WindowLayoutSlot.Control, UI.ControlWindow.MainWindow),
        (WindowLayoutSlot.Info, UI.InfoWindow.MainWindow),
        (WindowLayoutSlot.CombatScanner, UI.CombatScanner.CombatScannerWindow),
        (WindowLayoutSlot.CombatUnit, UI.CombatUnitInfo.MainWindow),
    ];

    // The game opens the other panels itself at each selection, so they have no such state.
    private (WindowLayoutSlot Slot, Window Window)[] ClosablePanels => [
        (WindowLayoutSlot.Scanner, UI.ScannerWindow.MainWindow),
        (WindowLayoutSlot.PlayerInfo, UI.PlayerInfoWindow.MainWindow),
        (WindowLayoutSlot.CombatScanner, UI.CombatScanner.CombatScannerWindow),
    ];

    private (WindowLayoutSlot Slot, FreeWindow Window)[] FreeWindows => field ??=
    [
        (WindowLayoutSlot.Unit, new(UI.UnitWindow.MainWindow, isFixedOnSmallImage: true)),
        (WindowLayoutSlot.Realm, new(UI.RealmWindow.Window)),
        (WindowLayoutSlot.Magic, new(UI.MagicWindow.Window)),
        // A battle without sounds stretches the chat.
        (WindowLayoutSlot.Chat, new(UI.ChatWindow.MainWindow, isBoundToBottom: true,
            height: () => UI.MapWindow.IsAtBattlePlace ? UI.CombatMapEvents.ChatHeightBeforeBattle : UI.ChatWindow.MainWindow.WinHeight)),
    ];

    internal bool IsClosedByPlayer(Window window) => FindSidePanel(window) is { IsClosedByPlayer: true };

    /// <summary>The player closed or opened a side panel with a button. The next game, the next battle and the next run follow.</summary>
    internal void NoteClosedByPlayer(Window window, bool isClosed) => FindSidePanel(window)?.IsClosedByPlayer = isClosed;

    private SidePanel? FindSidePanel(Window window) => WorldPanels.Find(window) ?? BattlePanels.Find(window);

    /// <summary>The saved places of the side panels that the player chose.</summary>
    internal ImmutableDictionary<WindowLayoutSlot, Rect> ReadChosenPanelPlaces()
    {
        GameSettings registry = UI.Engine.Registry;
        ImmutableDictionary<WindowLayoutSlot, Rect> places = RegistryPanels
            .Select(panel => (panel.Slot, Place: registry.ReadRectangle((int)panel.Slot)))
            .Where(static panel => panel.Place.Right != 0)
            .ToImmutableDictionary(static panel => panel.Slot, elementSelector: static panel => panel.Place);
        return registry.ReadPanelPlacesAreChosen() ? places : places.RemoveRange(FirstPlacesOfAnOlderVersion(places));
    }

    // An older version saved a place for every panel. Those that the player left alone have the first layout of one image,
    // the image of that run. So two panels or more that belong to the same image tell it. A single one is a choice of the
    // player that only looks like a first layout.
    private ImmutableArray<WindowLayoutSlot> FirstPlacesOfAnOlderVersion(ImmutableDictionary<WindowLayoutSlot, Rect> places)
    {
        ImmutableArray<WindowLayoutSlot> firstPlaces = [];
        for (int imageHeight = LowestImageHeight; imageHeight <= HighestImageHeight; imageHeight++)
        {
            SidePanelSizes sizes = FirstSidePanelSizes(imageHeight);
            ImmutableArray<WindowLayoutSlot> matches =
            [
                .. RegistryPanels
                    .Where(panel => places.TryGetValue(panel.Slot, out Rect place) && IsFirstPlace(place, panel.Window, firstPlace: FirstPlace(panel.Slot, panel.Window, sizes)))
                    .Select(static panel => panel.Slot),
            ];
            if (matches.Length > Math.Max(1, val2: firstPlaces.Length))
            {
                firstPlaces = matches;
            }
        }

        return firstPlaces;
    }

    // A window that was visible in that run took its largest size itself.
    private static bool IsFirstPlace(Rect place, Window window, Rect firstPlace)
        => place.Equals(firstPlace) || place.Equals(new Rect(
            firstPlace.Left,
            firstPlace.Top,
            window.MaxWidth > 0 ? Math.Min(firstPlace.Right, val2: window.MaxWidth) : firstPlace.Right,
            window.MaxHeight > 0 ? Math.Min(firstPlace.Bottom, val2: window.MaxHeight) : firstPlace.Bottom));

    // A window takes its smallest height itself when the image is low.
    private static Rect FirstPlace(WindowLayoutSlot slot, Window window, SidePanelSizes sizes)
    {
        int top = slot is WindowLayoutSlot.Control or WindowLayoutSlot.Info ? sizes.WorldHeight : 0;
        (int width, int height) = slot is WindowLayoutSlot.CombatScanner
            ? (sizes.BattleWidth, sizes.BattleMapHeight)
            : slot is WindowLayoutSlot.CombatUnit
                ? (sizes.BattleWidth, sizes.BattleUnitHeight)
                : (sizes.WorldWidth, sizes.WorldHeight);
        return new(0, top, width, Math.Max(height, val2: window.MinHeight));
    }

    /// <summary>The windows have the places from the registry. They are the ones for a full image.</summary>
    internal void KeepSavedLayout(IEnumerable<WindowLayoutSlot> chosenPanels)
    {
        Window[] chosenWindows = [.. RegistryPanels.Where(panel => chosenPanels.Contains(panel.Slot)).Select(static panel => panel.Window)];
        WorldPanels.KeepPlaces(chosenWindows);
        BattlePanels.KeepPlaces(chosenWindows);
        foreach ((WindowLayoutSlot slot, Window window) in ClosablePanels)
        {
            NoteClosedByPlayer(window, isClosed: UI.Engine.Registry.ReadPanelClosed(slot.ToString()));
        }

        foreach ((_, FreeWindow window) in FreeWindows)
        {
            window.KeepPlace();
        }
    }

    // AoWWinMan.pas:464
    // The registry keeps the places that the player chose for a full image. Zeros are the first layout there, because its
    // places are only right for one size of the image.
    public void SaveLayout()
    {
        GameSettings registry = UI.Engine.Registry;
        foreach ((WindowLayoutSlot slot, Window window) in RegistryPanels)
        {
            WindowPlace place = FindSidePanel(window)?.PlayerPlace ?? default;
            registry.WriteRectangle((int)slot, rectangle: place.AlignHeight == AlignHeight.Bottom ? place.FromBottom : place.FromTop);
        }

        registry.WritePanelPlacesAreChosen();
        foreach ((WindowLayoutSlot slot, Window window) in ClosablePanels)
        {
            registry.WritePanelClosed(slot.ToString(), isClosed: IsClosedByPlayer(window));
        }

        foreach ((WindowLayoutSlot slot, FreeWindow window) in FreeWindows)
        {
            registry.WriteRectangle((int)slot, rectangle: window.PlayerPlace ?? default);
        }

        // The way to the background saves the layout during a battle too, and the map window then stands at its battle place.
        WritePlace(WindowLayoutSlot.WorldMap, place: UI.MapWindow.WorldPlace);
        WritePlace(WindowLayoutSlot.BattleMap, place: UI.MapWindow.BattlePlace);

        void WritePlace(WindowLayoutSlot slot, (AlignWidth AlignWidth, Rect Rectangle) place)
            => registry.WriteRectangle((int)slot, rectangle: place.AlignWidth == AlignWidth.Both ? default : place.Rectangle);
    }

    private void BeginLayoutReset()
    {
        WorldPanels.FollowImage();
        BattlePanels.FollowImage();
    }

    private void FinishLayoutReset()
    {
        WorldPanels.FinishReset();
        BattlePanels.FinishReset();
        foreach ((_, FreeWindow window) in FreeWindows)
        {
            window.FinishReset(Manager);
        }
    }

    /// <summary>The player asked for the first layout, so nothing brings the moved and closed windows back.</summary>
    public void ForgetPlacesOfPlayer()
    {
        WorldPanels.ForgetPlaces();
        BattlePanels.ForgetPlaces();
        foreach ((_, FreeWindow window) in FreeWindows)
        {
            window.ForgetPlace();
        }
    }
}
