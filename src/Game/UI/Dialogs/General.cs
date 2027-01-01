// Translated from AoWWinMan.pas.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiConversions;
using static Aow.Rtl.DelphiPaths;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.UI.Dialogs;

// preview settings. abilities. active ability count. selected indices. unit list. selected
// unit. combat sprite
public sealed partial class General(UIContext ui) : UIModule(ui)
{
    /// <summary>The full scale of a load or save progress bar.</summary>
    internal const int ProgressBarScale = 100;

    /// <summary>The map level of the caverns. A count above it adds the caverns tab.</summary>
    private const int CavernsLevelIndex = 1;

    /// <summary>The map level of the depths. A count above it adds the depths tab.</summary>
    private const int DepthsLevelIndex = 2;

    // InitializeComponent sets every layout member before the module runs.
    public WindowManager Manager { get; set; } = null!;
    public ToolTip ToolTip { get; private set; } = null!;

    public bool WindowsHidden { get; set; }
    public bool InfoVisible { get; private set; }
    public bool RealmVisible { get; set; }
    public bool MagicVisible { get; private set; }
    public bool UnitVisible { get; private set; }
    public bool ScannerVisible { get; private set; }
    public bool ControlVisible { get; private set; }
    public bool ChatVisible { get; private set; }
    public bool MapVisible { get; private set; }
    public bool TargetVisible { get; private set; }

    public UnitShowInfo UnitShowInfo { get; private set; }

    // are part of UnitShowInfo
    // GeneralCreate sets it.
    public List<CombatAbilityRef> Abilities { get; private set; } = null!;
    public int ActiveAbilityCount { get; private set; }

    public int[] SelectedUnits { get; } = new int[8];

    public Army? UnitList { get; set; }
    public Structure? Structure { get; set; }
    public Structure? PreviousStructure { get; set; }
    public City? City { get; set; }
    public ProductionPlace? ProductionPlace { get; set; }
    public ProductionControl? ProductionControl { get; set; }
    public Sign? Sign { get; set; }

    /// <summary>
    /// The unit that the unit window and the unit menu show. A unit that leaves the game while it is selected reads
    /// as none (deviations.md section 141). A unit that was gone when it was selected is shown, such as a dead hero.
    /// </summary>
    public Troop? SelectedUnit
    {
        get => field is { IsDisposed: false } && (_wasGoneWhenSelected || !field.HasLeftGame) ? field : null;
        set
        {
            field = value;
            _wasGoneWhenSelected = value is { IsDisposed: false, HasLeftGame: true };
        }
    }

    private bool _wasGoneWhenSelected;

    public TacticalBattleUnitHexSprite? CombatUnit { get; set; }

    // A close raises no event that ends the selection.
    internal override void ForgetWorld()
    {
        Abilities.Clear();
        UnitList = null;
        Structure = null;
        PreviousStructure = null;
        City = null;
        ProductionPlace = null;
        ProductionControl = null;
        Sign = null;
        SelectedUnit = null;
        CombatUnit = null;
    }

    // AoWWinMan.pas:503
    // The last way out of a chain of screens that fails. Every step runs, so a map that fails to close still
    // ends at the title. The first failure leaves (docs/specs/deviations.md section 240).
    public void ReturnToTitle()
    {
        if (GateSwitches.EmulateOriginalBugs)
        {
            foreach ((_, Action run) in TitleSteps())
            {
                run();
            }

            return;
        }

        TeardownSequence teardown = new();
        foreach ((string name, Action run) in TitleSteps())
        {
            teardown.Step(name, step: run);
        }

        teardown.Finish();
    }

    private (string Name, Action Run)[] TitleSteps()
    {
        return
        [
            ("close map", () => UI.Engine.CloseHsm(null)),
            ("close campaign", UI.Engine.CloseCampaign),
            ("scanner", () => UI.ScannerWindow.Scanner.SetMap(null)),
            ("combat scanner", () => UI.CombatScanner.Scanner.SetMap(null)),
            ("music", () =>
            {
                _ = AudioHost.SongPlayer.Stop(false);
                AudioHost.SongPlayer.Songs.Clear();
            }),
            ("directory", () => _ = RtlHost.Files.SetCurrentDirectory(UI.Engine.StartupDirectory)),
            ("hide windows", UI.General.HideWindows),
            ("task bar", () => UI.TaskBar.TaskWindow.Visible = false),
            ("title window", () => UI.TitleWindow.MainWindow.Visible = false),
            ("reset title", UI.TitleScene.ResetScene),
            ("show title", () => UI.TitleScene.ShowScene(true)),
        ];
    }

    // AoWWinMan.pas:415
    public void HideWindows()
    {
        if (!WindowsHidden)
        {
            WindowsHidden = true;
            InfoVisible = IsSidePanelVisible(UI.PlayerInfoWindow.MainWindow);
            RealmVisible = IsSidePanelVisible(UI.ControlWindow.MainWindow);
            MagicVisible = UI.UnitWindow.MainWindow.Visible;
            UnitVisible = UI.RealmWindow.Window.Visible;
            TargetVisible = UI.MagicWindow.Window.Visible;
            ScannerVisible = IsSidePanelVisible(UI.ScannerWindow.MainWindow);
            ControlVisible = IsSidePanelVisible(UI.InfoWindow.MainWindow);
            ChatVisible = UI.ChatWindow.MainWindow.Visible;
            MapVisible = UI.MapWindow.MainWindow.Visible;
            for (int i = 0, last = UI.General.Manager.Children.Count - 1; i <= last; i++)
            {
                if (UI.General.Manager.Children[i] != UI.TaskBar.TaskWindow)
                {
                    // A child list holds no empty slot.
                    UI.General.Manager.Children[i].Visible = false;
                }
            }
        }
    }

    // AoWWinMan.pas:436
    public void ShowWindows()
    {
        if (WindowsHidden)
        {
            WindowsHidden = false;
            ShowSidePanel(UI.PlayerInfoWindow.MainWindow, isVisible: InfoVisible);
            ShowSidePanel(UI.ControlWindow.MainWindow, isVisible: RealmVisible);
            UI.UnitWindow.MainWindow.Visible = MagicVisible;
            ShowSidePanel(UI.ScannerWindow.MainWindow, isVisible: ScannerVisible);
            ShowSidePanel(UI.InfoWindow.MainWindow, isVisible: ControlVisible);
            UI.MapWindow.MainWindow.Visible = MapVisible;
            RealmWindow.RestoreOverview(UI.RealmWindow, isVisible: UnitVisible);
            MagicWindow.RestoreMagic(UI.MagicWindow, isVisible: TargetVisible);
            UI.ChatWindow.MainWindow.Visible = ChatVisible;
        }
    }

    // AoWWinMan.pas:464
    public void SaveLayout()
    {
        // { Read the saved rectangle through the window pointer cell. }
        Rect playerInfoRectangle = PlaceOf(UI.PlayerInfoWindow.MainWindow).FromBottom;
        UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.PlayerInfo, rectangle: playerInfoRectangle);
        Rect controlWindowRectangle = PlaceOf(UI.ControlWindow.MainWindow).FromTop;
        UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.Control, rectangle: controlWindowRectangle);
        if (UI.UnitWindow.MainWindow.Alignment.AlignWidth != AlignWidth.Center)
        {
            Rect unitWindowRectangle = new(UI.UnitWindow.MainWindow.Alignment.LeftOffset, UI.UnitWindow.MainWindow.Alignment.TopOffset, UI.UnitWindow.MainWindow.WinWidth, UI.UnitWindow.MainWindow.WinHeight);
            UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.Unit, rectangle: unitWindowRectangle);
        }
        else
        {
            Rect unitWindowRectangle = new(0, 0, 0, 0);
            UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.Unit, rectangle: unitWindowRectangle);
        }

        if (UI.RealmWindow.Window.Alignment.AlignWidth != AlignWidth.Both)
        {
            Rect realmWindowRectangle = new(UI.RealmWindow.Window.Alignment.LeftOffset, UI.RealmWindow.Window.Alignment.TopOffset, UI.RealmWindow.Window.WinWidth, UI.RealmWindow.Window.WinHeight);
            UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.Realm, rectangle: realmWindowRectangle);
        }
        else
        {
            Rect realmWindowRectangle = new(0, 0, 0, 0);
            UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.Realm, rectangle: realmWindowRectangle);
        }

        if (UI.MagicWindow.Window.Alignment.AlignWidth != AlignWidth.Both)
        {
            Rect magicWindowRectangle = new(UI.MagicWindow.Window.Alignment.LeftOffset, UI.MagicWindow.Window.Alignment.TopOffset, UI.MagicWindow.Window.WinWidth, UI.MagicWindow.Window.WinHeight);
            UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.Magic, rectangle: magicWindowRectangle);
        }
        else
        {
            Rect magicWindowRectangle = new(0, 0, 0, 0);
            UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.Magic, rectangle: magicWindowRectangle);
        }

        Rect scannerWindowRectangle = PlaceOf(UI.ScannerWindow.MainWindow).FromTop;
        UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.Scanner, rectangle: scannerWindowRectangle);
        Rect infoWindowRectangle = PlaceOf(UI.InfoWindow.MainWindow).FromTop;
        UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.Info, rectangle: infoWindowRectangle);
        if (UI.ChatWindow.MainWindow.Alignment.AlignWidth != AlignWidth.Both)
        {
            int chatWindowHeight = UI.MapWindow.IsAtBattlePlace ? UI.CombatMapEvents.ChatHeightBeforeBattle : UI.ChatWindow.MainWindow.WinHeight;
            Rect chatWindowRectangle = new(UI.ChatWindow.MainWindow.Alignment.LeftOffset, UI.ChatWindow.MainWindow.Alignment.BottomOffset, UI.ChatWindow.MainWindow.WinWidth, chatWindowHeight);
            UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.Chat, rectangle: chatWindowRectangle);
        }
        else
        {
            Rect chatWindowRectangle = new(0, 0, 0, 0);
            UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.Chat, rectangle: chatWindowRectangle);
        }

        // The way to the background saves the layout during a battle too, and the map window then stands at its battle place.
        (AlignWidth worldAlignWidth, Rect mapWindowRectangle) = UI.MapWindow.WorldPlace;
        if (worldAlignWidth != AlignWidth.Both)
        {
            UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.WorldMap, rectangle: mapWindowRectangle);
        }
        else
        {
            UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.WorldMap, rectangle: default);
        }

        Rect combatScannerRectangle = PlaceOf(UI.CombatScanner.CombatScannerWindow).FromTop;
        UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.CombatScanner, rectangle: combatScannerRectangle);
        Rect combatUnitInfoRectangle = PlaceOf(UI.CombatUnitInfo.MainWindow).FromBottom;
        UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.CombatUnit, rectangle: combatUnitInfoRectangle);
        (AlignWidth battleAlignWidth, Rect mapViewRectangle) = UI.MapWindow.BattlePlace;
        if (battleAlignWidth != AlignWidth.Both)
        {
            UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.BattleMap, rectangle: mapViewRectangle);
        }
        else
        {
            UI.Engine.Registry.WriteRectangle((int)WindowLayoutSlot.BattleMap, rectangle: default);
        }
    }

    // AoWWinMan.pas:79
    public void PlayButtonSound(ButtonSound kind)
    {
        switch (kind)
        {
            case ButtonSound.Click:
                _ = AudioPlayback.PlaySample("Sfx\\Int\\Btn1.wav");
                break;
            case ButtonSound.Menu:
                _ = AudioPlayback.PlaySample("Sfx\\Int\\Btn3.wav");
                break;
            case ButtonSound.Check:
                _ = AudioPlayback.PlaySample("Sfx\\Int\\Btn5.wav");
                break;
            case ButtonSound.Uncheck:
                _ = AudioPlayback.PlaySample("Sfx\\Int\\Btn6.wav");
                break;
            default:
                break;
        }
    }

    // AoWWinMan.pas:123
    public void SortLists(List<ListBox> lists, ListSortOrder order)
    {
        // The caller fills the list with the columns of its page.
        ListBox sortedColumn = lists[0];
        for (int itemIndex = 1, last = sortedColumn.Items.Count - 1; itemIndex <= last; itemIndex++)
        {
            int placedIndex = itemIndex - 1;
            int insertAt = -1;
            while (placedIndex > -1)
            {
                int valueI;
                int valueJ;
                switch (order)
                {
                    case ListSortOrder.NameAscending:
                        string ascendingItem = sortedColumn.Items[placedIndex];
                        if (CompareStr(UpperCase(sortedColumn.Items[itemIndex]), UpperCase(ascendingItem)) < 0)
                        {
                            insertAt = placedIndex;
                        }

                        break;
                    case ListSortOrder.NameDescending:
                        string descendingItem = sortedColumn.Items[placedIndex];
                        if (CompareStr(UpperCase(sortedColumn.Items[itemIndex]), UpperCase(descendingItem)) > 0)
                        {
                            insertAt = placedIndex;
                        }

                        break;
                    case ListSortOrder.NumberDescending:
                        try
                        {
                            valueI = StrToInt(sortedColumn.Items[itemIndex]);
                            valueJ = StrToInt(sortedColumn.Items[placedIndex]);
                            if (valueI > valueJ)
                            {
                                insertAt = placedIndex;
                            }
                        }
                        catch (Exception error)
                        {
                            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                        }

                        break;
                    case ListSortOrder.NumberAscending:
                        try
                        {
                            valueI = StrToInt(sortedColumn.Items[itemIndex]);
                            valueJ = StrToInt(sortedColumn.Items[placedIndex]);
                            if (valueI < valueJ)
                            {
                                insertAt = placedIndex;
                            }
                        }
                        catch (Exception error)
                        {
                            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                        }

                        break;
                    default:
                        break;
                }

                placedIndex -= 1;
            }

            if (insertAt > -1)
            {
                int limit = lists.Count - 1;
                for (int columnIndex = 0; columnIndex <= limit; columnIndex += 1)
                {
                    lists[columnIndex].Items.Move(itemIndex, target: insertAt);
                }
            }
        }

        foreach (ListBox? box in lists)
        {
            ListBox resetColumn = box;
            resetColumn.ListOffset = 0;
            resetColumn.Selected = -1;
            resetColumn.Sized = false;
        }
    }

    // AoWWinMan.pas:152
    public void RegisterDialog(Window window)
    {
        Window map = UI.MapWindow.MainWindow;
        if (map.Alignment.AlignWidth == AlignWidth.Both && window.Alignment.AlignWidth == AlignWidth.Both)
        {
            map.Alignment.BottomOffset = UI.TaskBar.TaskWindow.WinHeight + window.WinHeight;
            map.Aligned = false;
            window.Alignment.RightOffset = map.Visible ? map.Alignment.RightOffset : 0;

            window.Aligned = false;
        }
    }

    // AoWWinMan.pas:168
    public void UnregisterDialog(Window window)
    {
        Window map = UI.MapWindow.MainWindow;
        if (map.Alignment.AlignWidth == AlignWidth.Both && window.Alignment.AlignWidth == AlignWidth.Both && (window == UI.ChatWindow.MainWindow || !UI.ChatWindow.MainWindow.Visible || UI.ChatWindow.MainWindow.Alignment.AlignWidth != AlignWidth.Both) && (window == UI.MagicWindow.Window || !UI.MagicWindow.Window.Visible || UI.MagicWindow.Window.Alignment.AlignWidth != AlignWidth.Both) && (window == UI.RealmWindow.Window || !UI.RealmWindow.Window.Visible || UI.RealmWindow.Window.Alignment.AlignWidth != AlignWidth.Both))
        {
            map.Alignment.BottomOffset = UI.TaskBar.TaskWindow.WinHeight;
            map.Aligned = false;
            window.Alignment.RightOffset = map.Alignment.RightOffset;

            window.Aligned = false;
        }
    }

    // AoWWinMan.pas:89
    public int IndexOfUnit(Troop? unit)
    {
        int foundSlot = -1;
        if (SelectedUnits[0] > -1 && UnitList is not null)
        {
            for (int slotIndex = 0; slotIndex < SelectedUnits.Length; slotIndex++)
            {
                if (SelectedUnits[slotIndex] > -1 && slotIndex < UnitList.Units.Count)
                {
                    if (unit == UnitList.Units.GetUnitOrNull(SelectedUnits[slotIndex]))
                    {
                        foundSlot = slotIndex;
                    }
                }
            }
        }

        return foundSlot;
    }

    // AoWWinMan.pas:100
    public void BuildAbilities()
    {
        ActiveAbilityCount = 0;

        Abilities.Clear();
        foreach (CatalogSlot<Ability?> abilityRow in CatalogSequence.Range(UI.Engine.GamePack.AbilityControl.Abilities, first: 0, last: AbilityIdExtensions.LastOriginalAbility))
        {
            int abilityIndex = abilityRow.Slot;
            // The caller sets the unit before it opens the ability list.
            if (SelectedUnit!.GetAbilityEnabled(AbilityId.FromInt32(abilityIndex)))
            {
                CombatAbilityRef ability = new()
                {
                    Ability = AbilityId.FromInt32(abilityIndex)
                };
                if (UI.General.SelectedUnit!.Player == UI.Engine.StrategicMap.SeatedPlayer && (UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(abilityIndex)].GetControlType(UI.General.SelectedUnit) & AbilityControlTypes.Action) != AbilityControlTypes.None)
                {
                    Abilities.Insert(ActiveAbilityCount, item: ability);
                    ActiveAbilityCount += 1;
                }
                else
                {
                    Abilities.Add(ability);
                }
            }
        }
    }

    // AoWWinMan.pas:197
    public int MoveTypesToInt32(MoveTypes moveTypes)
    {
        int moveIconIndex = 0;
        if ((moveTypes & MoveTypes.Forestry) == MoveTypes.Forestry)
        {
            moveIconIndex = 2;
        }

        if ((moveTypes & MoveTypes.Mountaineering) == MoveTypes.Mountaineering)
        {
            moveIconIndex = 4;
        }

        if ((moveTypes & MoveTypes.Swimming) == MoveTypes.Swimming)
        {
            moveIconIndex = 6;
        }

        if ((moveTypes & (MoveTypes.Walking | MoveTypes.Swimming)) == (MoveTypes.Walking | MoveTypes.Swimming))
        {
            moveIconIndex = 8;
        }

        if ((moveTypes & (MoveTypes.Swimming | MoveTypes.Forestry)) == (MoveTypes.Swimming | MoveTypes.Forestry))
        {
            moveIconIndex = 10;
        }

        if ((moveTypes & (MoveTypes.Swimming | MoveTypes.Mountaineering)) == (MoveTypes.Swimming | MoveTypes.Mountaineering))
        {
            moveIconIndex = 12;
        }

        if ((moveTypes & (MoveTypes.Forestry | MoveTypes.Mountaineering)) == (MoveTypes.Forestry | MoveTypes.Mountaineering))
        {
            moveIconIndex = 14;
        }

        if ((moveTypes & (MoveTypes.Swimming | MoveTypes.Forestry | MoveTypes.Mountaineering)) == (MoveTypes.Swimming | MoveTypes.Forestry | MoveTypes.Mountaineering))
        {
            moveIconIndex = 16;
        }

        return (moveTypes & MoveTypes.Flying) == MoveTypes.Flying ? 18 : moveIconIndex;
    }

    // AoWWinMan.pas:185
    // Cosmos, Secret and None get the fire cell here (AoWWinMan.pas:103).
    public int SphereToImage(MagicSphere sphere) => UIGraphics.SphereButton(sphere) ?? UIGraphics.FireSphereButton;

    // AoWWinMan.pas:216
    public void GeneralCreate()
    {
        UnitShowInfo unitShowInfo = UnitShowInfo;
        unitShowInfo.Direction = UnitHexSprite.DefaultDirection;
        UnitShowInfo = unitShowInfo;
        UnitShowInfo rankedShowInfo = UnitShowInfo;
        rankedShowInfo.Overlays = UnitOverlayModes.Rank;
        UnitShowInfo = rankedShowInfo;
        Abilities = [];
    }

    // The sizes of the two scanner windows on the full image of the original. A larger image keeps their shape.
    private const int ScannerWidth = 200;
    private const int ScannerHeight = 216;
    private const int BattleScannerWidth = 150;
    private const int BattleScannerHeight = 170;

    // The rows of that image without the task bar.
    private const int FullRowsAboveTaskBar = 432;

    // AoWWinMan.pas:231
    public void ResetLayout()
    {
        bool isFullAgain = FollowImageOfSidePanels();
        Window scanner = UI.ScannerWindow.MainWindow;
        Controls.Alignment scannerAlignment = scanner.Alignment;
        scannerAlignment.TopOffset = 0;
        scannerAlignment.RightOffset = 0;

        scanner.WinHeight = UI.General.Manager.WinHeight > 700
            ? (UI.General.Manager.WinHeight - UI.TaskBar.TaskWindow.WinHeight) / 3
            : (UI.General.Manager.WinHeight - UI.TaskBar.TaskWindow.WinHeight) / 2;

        // Every other panel, and every window that keeps space free for the panels, takes this width.
        scanner.WinWidth = SidePanelWidth(scanner.WinHeight * ScannerWidth / ScannerHeight,
            panels: [scanner, UI.PlayerInfoWindow.MainWindow, UI.ControlWindow.MainWindow, UI.InfoWindow.MainWindow, UI.TargetSelectionDialog.Window]);
        StrategicMap? strategicMap = UI.Engine.StrategicMapOrNull;
        if (strategicMap is not null)
        {
            scanner.Visible = strategicMap.CombatMap is null && UI.MapWindow.MainWindow.Visible;
        }

        Window playerInfo = UI.PlayerInfoWindow.MainWindow;
        Controls.Alignment playerInfoAlignment = playerInfo.Alignment;
        playerInfoAlignment.BottomOffset = 0;
        playerInfoAlignment.RightOffset = 0;

        playerInfo.WinWidth = scanner.WinWidth;
        playerInfo.WinHeight = scanner.WinHeight;
        StrategicMap? engineStrategicMap = UI.Engine.StrategicMapOrNull;
        if (engineStrategicMap is not null)
        {
            playerInfo.Visible = engineStrategicMap.CombatMap is null && UI.MapWindow.MainWindow.Visible;
        }

        Window controls = UI.ControlWindow.MainWindow;
        Controls.Alignment controlsAlignment = controls.Alignment;
        controlsAlignment.TopOffset = scanner.WinHeight;
        controlsAlignment.RightOffset = 0;

        controls.WinWidth = scanner.WinWidth;
        controls.WinHeight = scanner.WinHeight;
        controls.Visible = false;

        Window info = UI.InfoWindow.MainWindow;
        Controls.Alignment infoAlignment = info.Alignment;
        infoAlignment.TopOffset = scanner.WinHeight;
        infoAlignment.RightOffset = 0;

        info.WinWidth = scanner.WinWidth;
        info.WinHeight = scanner.WinHeight;
        info.Visible = false;

        Window targetSelection = UI.TargetSelectionDialog.Window;
        Controls.Alignment targetSelectionAlignment = targetSelection.Alignment;
        targetSelectionAlignment.TopOffset = scanner.WinHeight;
        targetSelectionAlignment.RightOffset = 0;

        targetSelection.WinWidth = scanner.WinWidth;
        targetSelection.WinHeight = scanner.WinHeight;

        Window realm = UI.RealmWindow.Window;
        Controls.Alignment realmAlignment = realm.Alignment;
        realmAlignment.BottomOffset = UI.TaskBar.TaskWindow.WinHeight;
        realmAlignment.LeftOffset = 0;
        realmAlignment.RightOffset = scanner.WinWidth;
        realmAlignment.AlignWidth = AlignWidth.Both;
        realmAlignment.AlignHeight = AlignHeight.Bottom;

        realm.WinWidth = realm.MinWidth;
        realm.WinHeight = realm.MinHeight;
        realm.Visible = false;

        Window magic = UI.MagicWindow.Window;
        Controls.Alignment magicAlignment = magic.Alignment;
        magicAlignment.BottomOffset = UI.TaskBar.TaskWindow.WinHeight;
        magicAlignment.LeftOffset = 0;
        magicAlignment.RightOffset = scanner.WinWidth;
        magicAlignment.AlignWidth = AlignWidth.Both;
        magicAlignment.AlignHeight = AlignHeight.Bottom;

        magic.WinWidth = magic.MinWidth;
        magic.WinHeight = magic.MinHeight;
        magic.Visible = false;

        Window unitWindow = UI.UnitWindow.MainWindow;
        Controls.Alignment unitWindowAlignment = unitWindow.Alignment;
        unitWindowAlignment.AlignWidth = AlignWidth.Center;
        unitWindowAlignment.AlignHeight = AlignHeight.Center;

        unitWindow.WinWidth = unitWindow.MinWidth;
        unitWindow.WinHeight = unitWindow.MinHeight;
        unitWindow.Visible = false;

        Window chat = UI.ChatWindow.MainWindow;
        Controls.Alignment chatAlignment = chat.Alignment;
        chatAlignment.BottomOffset = UI.TaskBar.TaskWindow.WinHeight;
        chatAlignment.LeftOffset = 0;
        chatAlignment.RightOffset = scanner.WinWidth;
        chatAlignment.AlignWidth = AlignWidth.Both;
        chatAlignment.AlignHeight = AlignHeight.Bottom;

        chat.WinWidth = chat.MinWidth;
        chat.WinHeight = chat.MinHeight;
        chat.Visible = false;

        Window tacticalBattleScanner = UI.CombatScanner.CombatScannerWindow;
        Controls.Alignment tacticalBattleScannerAlignment = tacticalBattleScanner.Alignment;
        tacticalBattleScannerAlignment.TopOffset = 0;
        tacticalBattleScannerAlignment.RightOffset = 0;

        tacticalBattleScanner.WinHeight = (UI.General.Manager.WinHeight - UI.TaskBar.TaskWindow.WinHeight) * BattleScannerHeight / FullRowsAboveTaskBar;
        tacticalBattleScanner.WinWidth = SidePanelWidth(tacticalBattleScanner.WinHeight * BattleScannerWidth / BattleScannerHeight, panels: [tacticalBattleScanner, UI.CombatUnitInfo.MainWindow]);
        StrategicMap? combatMapStrategicMap = UI.Engine.StrategicMapOrNull;
        if (combatMapStrategicMap is not null)
        {
            tacticalBattleScanner.Visible = combatMapStrategicMap.CombatMap is not null && UI.MapWindow.MainWindow.Visible;
        }

        Window tacticalBattleUnit = UI.CombatUnitInfo.MainWindow;
        Controls.Alignment tacticalBattleUnitAlignment = tacticalBattleUnit.Alignment;
        tacticalBattleUnitAlignment.BottomOffset = 0;
        tacticalBattleUnitAlignment.RightOffset = 0;

        tacticalBattleUnit.WinHeight = UI.General.Manager.WinHeight - UI.TaskBar.TaskWindow.WinHeight - tacticalBattleScanner.WinHeight;
        tacticalBattleUnit.WinWidth = tacticalBattleScanner.WinWidth;
        tacticalBattleUnit.Visible = false;

        Controls.Alignment mapAlignment = UI.MapWindow.MainWindow.Alignment;
        mapAlignment.AlignHeight = AlignHeight.Both;
        mapAlignment.AlignWidth = AlignWidth.Both;
        mapAlignment.TopOffset = 0;
        mapAlignment.LeftOffset = 0;

        UI.MapWindow.WorldAlignHeight = AlignHeight.Both;
        UI.MapWindow.WorldAlignWidth = AlignWidth.Both;
        Rect worldRectangle = new(0, 0, scanner.WinWidth, UI.TaskBar.TaskWindow.WinHeight);
        UI.MapWindow.WorldRectangle = worldRectangle;
        UI.MapWindow.MapAlignHeight = AlignHeight.Both;
        UI.MapWindow.MapAlignWidth = AlignWidth.Both;
        Rect mapRectangle = new(0, 0, tacticalBattleScanner.WinWidth, UI.TaskBar.TaskWindow.WinHeight);
        UI.MapWindow.MapRectangle = mapRectangle;
        StrategicMap? resetLayoutStrategicMap = UI.Engine.StrategicMapOrNull;
        if (resetLayoutStrategicMap is not null)
        {
            UI.MapWindow.MainWindow.Alignment.RightOffset = resetLayoutStrategicMap.CombatMap is null
                ? scanner.WinWidth
                : tacticalBattleScanner.WinWidth;
        }

        UI.MapWindow.MainWindow.Alignment.BottomOffset = UI.TaskBar.TaskWindow.WinHeight;
        if (UI.ChatWindow.MainWindow.Visible)
        {
            RegisterDialog(UI.ChatWindow.MainWindow);
        }

        FinishSidePanelReset(isFullAgain);
        Manager.Aligned = false;
    }

    /// <summary>
    /// The width that the side panels really get. A window enforces its minimum width when it takes its
    /// size, which is after the layout, so a width below the minimum keeps too little space free
    /// (deviations.md section 345).
    /// </summary>
    private static int SidePanelWidth(int proportionalWidth, params ReadOnlySpan<Window> panels)
    {
        int width = proportionalWidth;
        foreach (Window panel in panels)
        {
            width = Math.Max(width, panel.MinWidth);
        }

        return width;
    }

    // AoWWinMan.pas:336
    public void ManagerDebugMessage(string text) => UI.DebugWindow.AddMessage(text);

    // AoWWinMan.pas:351
    [SuppressMessage("Style", "IDE0010:Populate switch", Justification = "A key this method does not read does nothing.")]
    public void ManagerKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (UI.Engine.Debug)
        {
            StrategicMap? strategicMap = UI.Engine.StrategicMapOrNull;
            if (strategicMap is not null && (strategicMap.PlayMode != PlayMode.Simultaneous || strategicMap.Players.HumanPlayers.Count == 1) && (byte)key is >= (byte)VirtualKey.D1 and <= (byte)VirtualKey.D9 && UI.Engine.CombatMapOrNull is null && strategicMap.Players.Count > (int)key - (int)VirtualKey.D0 && UI.Engine.Registry.ReadDebugMode())
            {
                Player? player = strategicMap.Players[(int)key - (int)VirtualKey.D0];
                player.PlayerType = player.PlayerType == PlayerType.Cpu5 ? PlayerType.Human : (PlayerType)((int)player.PlayerType + 1);

                string playerType = UI.Engine.TranslateResourceString(GameTables.PlayerTypeTexts[(int)player.PlayerType]);
                string statusLine = $"Player {((int)key - (int)VirtualKey.D0).ToString(CultureInfo.InvariantCulture)} set to: {playerType}";
                UI.Engine.StrategicMap.ShowMessage(statusLine);
                StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
                engineStrategicMap.Players.Update();
                engineStrategicMap.RequestCombatType = engineStrategicMap.Players.LocalHumanPlayers.Count > 1;
            }

            switch (key)
            {
                case VirtualKey.F11:
                    {
                        string scenarioDirectory = ExtractFileDir(LegacyApplication.Application.ExeName);
                        scenarioDirectory += "\\Scenario\\Custom";
                        _ = RtlHost.Files.SetCurrentDirectory(scenarioDirectory);
                        string crap = FileBoundary.ReadName("Crap.hsm");
                        (bool Loaded, FileLogRecord? Record) crapLoaded = LoadGame(this, name: crap);
                        if (crapLoaded.Loaded)
                        {
                            StartGame(this);
                        }
                        else
                        {
                            UI.FileDialogWindow.PresentLoadFailure(crap, recorded: crapLoaded.Record);
                        }

                        break;
                    }
                case VirtualKey.F12:
                    {
                        string scenarioDirectory = ExtractFileDir(LegacyApplication.Application.ExeName);
                        scenarioDirectory += "\\Scenario\\Custom";
                        _ = RtlHost.Files.SetCurrentDirectory(scenarioDirectory);
                        string demoMap = FileBoundary.ReadName("demomap.hsm");
                        (bool Loaded, FileLogRecord? Record) demoLoaded = LoadGame(this, name: demoMap);
                        if (demoLoaded.Loaded)
                        {
                            StartGame(this);
                        }
                        else
                        {
                            UI.FileDialogWindow.PresentLoadFailure(demoMap, recorded: demoLoaded.Record);
                        }

                        break;
                    }
                default:
                    break;
            }
        }
    }

    // AoWWinMan.pas:453 reads the inherited modal field on menu siblings too.
    public void HideTransientWindows()
    {
        for (int i = 0; i < Manager.Children.Count; i++)
        {
            if (Manager.Children[i] is WindowControl window &&
                window != UI.MapWindow.MainWindow && window.Modal && window.Visible)
            {
                window.Visible = false;
            }
        }
    }

    /// <summary>The open windows that <see cref="HideTransientWindows"/> closes.</summary>
    internal WindowControl[] FindTransientWindows()
        => [.. Manager.Children.OfType<WindowControl>().Where(window => window != UI.MapWindow.MainWindow && window.Modal && window.Visible)];

    internal static bool HasModalWindow(General controller) => Enumerable.Reverse(controller.Manager.Children).Any(item => item is WindowControl window &&
                                                                            window != controller.UI.MapWindow.MainWindow && window.Modal && window.Visible);

    internal static (bool Loaded, FileLogRecord? Record) LoadGame(General controller, string name)
    {
        // The map is read beside the installed one. While that read runs, the other windows are
        // hidden, so a draw shows the map being read and not the old windows. They come back
        // before the install, and the close records the layout the player had. A failure hides
        // the progress window, puts those windows back, clears ExitPending and leaves the game
        // and the music. The old game closes only after that read has activated a map.
        // A message or an error is shown after the windows are back. The install runs before
        // the dropped-object list, so the close does not hide that list.
        GameEngine engine = controller.UI.Engine;
        int previousOverlay = controller.Manager.PendingOverlayPriority;
        ShowLoadProgress(controller, name: name);
        (GameMap? Map, FileLogRecord? Record) opened = default;
        List<DroppedObject> dropped = [];
        try
        {
            opened = ReadWhileWindowsAreHeld(controller, read: () => engine.ReadGameBeside(
                name,
                progress: (_, message, progression) => controller.MapProgress(message, progression),
                profile: GameProfile.WorldMap,
                dropped: dropped));
        }
        finally
        {
            HideLoadProgress(controller, overlay: previousOverlay);
        }

        if (opened.Map is null)
        {
            ShowDeferredUserMessages(controller);
            ReportDroppedObjects(controller, name: name, dropped: dropped);
            engine.StrategicMapOrNull?.RecallExit();
            return (false, opened.Record);
        }

        _ = AudioHost.SongPlayer.Stop(false);
        AudioHost.SongPlayer.Songs.Clear();
        _ = (AudioHost.SoundSystem?.FadeMusicVolume(0, speed: 1));
        engine.InstallReadMap(opened.Map);
        ShowDeferredUserMessages(controller);
        ReportDroppedObjects(controller, name: name, dropped: dropped);
        if (engine.Demo && engine.StrategicMapOrNull is not null && !engine.StrategicMap.ShowAllPlayers)
        {
            controller.ReturnToTitle();
        }

        controller.Manager.OverlayPriority = 0;
        bool loaded = engine.StrategicMapOrNull is not null;
        return (loaded, Record: loaded ? null : opened.Record);
    }

    // Holds the running game's windows, runs the read and puts the windows back.
    // The read shows no window. The caller shows a message or an error after this returns.
    // In a load that installs, the install runs before that message, so the close does not hide it.
    internal static (GameMap? Map, FileLogRecord? Record) ReadWhileWindowsAreHeld(General controller, Func<(GameMap? Map, FileLogRecord? Record)> read)
    {
        List<(UIComponent Control, bool Visible)> held = controller.UI.Engine.StrategicMapOrNull is not null
            ? HoldWindowsForLoad(controller)
            : [];
        controller.UI.Engine.HoldUserMessages();
        try
        {
            return read();
        }
        finally
        {
            try
            {
                RestoreWindowsAfterLoad(held);
            }
            finally
            {
                controller.UI.Engine.ReleaseUserMessages();
            }
        }
    }

    internal static void ShowDeferredUserMessages(General controller)
    {
        foreach (string message in controller.UI.Engine.TakeDeferredUserMessages())
        {
            LegacyApplication.ShowMessage(message);
        }
    }

    internal static void ReportDroppedObjects(General controller, string name, List<DroppedObject> dropped)
    {
        if (dropped.Count == 0)
        {
            return;
        }

        DroppedObjectReport report = new(name);
        report.Dropped.AddRange(dropped);
        _ = report.Report(controller.UI);
    }

    // A draw during a load must not paint the running game's windows on the map being read.
    // The progress window stays up. Visibility is stored and written back without the hide
    // event, so an open dialog does not finish.
    private static List<(UIComponent Control, bool Visible)> HoldWindowsForLoad(General controller)
    {
        List<(UIComponent Control, bool Visible)> held = [];
        WindowManager manager = controller.Manager;
        UIComponent progress = controller.UI.ProgressDialog.Window;
        foreach (UIComponent? slot in manager.Children)
        {
            // A child list holds no empty slot.
            UIComponent child = slot;
            if (ReferenceEquals(child, progress))
            {
                continue;
            }

            held.Add((child, child.Visible));
            child.SetVisibleWithoutUpdate(false);
        }

        return held;
    }

    private static void RestoreWindowsAfterLoad(List<(UIComponent Control, bool Visible)> held)
    {
        foreach ((UIComponent control, bool isVisible) in held)
        {
            control.SetVisibleWithoutUpdate(isVisible);
        }
    }

    private static void ShowLoadProgress(General controller, string name)
    {
        ProgressDialog progress = controller.UI.ProgressDialog;
        string loading = controller.UI.Engine.TranslateResourceString(LayerText.LoadingText);
        string fileName = ExtractFileName(name);
        progress.TitleLabel.Text = $"{loading}: {fileName}...";
        progress.StatusLabel.Text = "";
        progress.ProgressBar.Position = 0;
        progress.ProgressBar.Max = ProgressBarScale;
        progress.Window.Visible = true;
        if (!controller.UI.TitleScene.Window.Visible)
        {
            controller.Manager.OverlayPriority = WindowManager.LoadOverlayPriority;
        }
    }

    private static void HideLoadProgress(General controller, int overlay)
    {
        controller.Manager.OverlayPriority = overlay;
        controller.UI.ProgressDialog.Window.Visible = false;
    }

    internal static void StartGame(General controller)
    {
        controller.UI.Find<SpellBook>()?.ForgetPages();
        controller.WindowsHidden = false;
        controller.StartWorldPanels();
        AudioHost.SongPlayer.Songs.Clear();
        StrategicMap strategicMap = controller.UI.Engine.StrategicMap;
        if (strategicMap.GameSongs.Songs.Count != 0)
        {
            AudioHost.SongPlayer.Songs.AddStrings(strategicMap.GameSongs.Songs);
        }
        else if (controller.UI.Engine.StrategicMap.StartupSongs.Songs.Count != 0)
        {
            for (int i = 0; i < controller.UI.Engine.StrategicMap.StartupSongs.Songs.Count; i++)
            {
                if (CompareText(controller.UI.Engine.StrategicMap.StartupSongs.SongNames[i], controller.UI.Engine.TranslateResourceString(GameText.FileNotFoundText)) != 0)
                {
                    _ = AudioHost.SongPlayer.Songs.Add(controller.UI.Engine.StrategicMap.StartupSongs.Songs[i]);
                }
            }
        }
        else
        {
            _ = AudioHost.SongPlayer.Songs.Add("Songs\\Heartwoo.it");
        }

        _ = AudioHost.SongPlayer.Play(0);
        AudioPlayback.SetMusicVolume(controller.UI.SoundDialog.MusicVolumeSlider.Position);
        DelphiStringList menu = controller.UI.PopupWindows.OverviewsMenu.Items;
        menu.Clear();
        _ = menu.Add(controller.UI.Engine.TranslateResourceString(LayerText.BackgroundText));
        if (controller.UI.Engine.Campaign is not null)
        {
            _ = menu.Add(controller.UI.Engine.TranslateResourceString(LayerText.CampaignText));
        }

        controller.UI.TitleScene.Window.Visible = false;
        controller.UI.TitleWindow.MainWindow.Visible = false;
        controller.UI.TaskBar.TaskWindow.Visible = true;
        controller.UI.MapWindow.MainWindow.Visible = true;
        controller.UI.ScannerWindow.MainWindow.Visible = true;
        controller.UI.MapWindow.MapViewer.HexSpriteMap = controller.UI.Engine.StrategicMap;
        Scanner scanner = controller.UI.ScannerWindow.Scanner;
        StrategicMap engineStrategicMap = controller.UI.Engine.StrategicMap;
        scanner.SetMap(engineStrategicMap);
        scanner.SetLevel(engineStrategicMap.MapContainer[0]);
        controller.UI.TaskBar.WorldTurnButton.ButtonChecked = false;
        controller.UI.TaskBar.ChatButton.Visible = controller.UI.SetupEvents.DirectPlay.Connected;
        controller.UI.General.Manager.Aligned = false;
        scanner.PreviousWidth = 0;
        scanner.Incremental = false;
        scanner.Sized = false;
        TabPanel tabs = controller.UI.ScannerWindow.ScannerTabs;
        tabs.Items.Clear();
        _ = tabs.Items.Add(controller.UI.Engine.TranslateResourceString(LayerText.SurfaceText));
        if (controller.UI.Engine.StrategicMap.MapContainer.LevelCount > CavernsLevelIndex)
        {
            _ = tabs.Items.Add(controller.UI.Engine.TranslateResourceString(LayerText.CavernsText));
        }

        if (controller.UI.Engine.StrategicMap.MapContainer.LevelCount > DepthsLevelIndex)
        {
            _ = tabs.Items.Add(controller.UI.Engine.TranslateResourceString(LayerText.DepthsText));
        }

        tabs.Selected = 0;
        tabs.Sized = false;
        scanner.SetTileBoxWidth(0);
        scanner.SetTileBoxHeight(0);
        scanner.TileBoxLeft = -1;
        scanner.TileBoxTop = -1;
        scanner.UpdateStep = -1;
        StrategicMap setMapStrategicMap = controller.UI.Engine.StrategicMap;
        scanner.SetMap(setMapStrategicMap);
        scanner.SetLevel(setMapStrategicMap.MapContainer[0]);
        controller.UI.MapWindow.MapViewer.HexSpriteMap = setMapStrategicMap;
        controller.UI.MapWindow.MapViewer.SceneWidth = controller.UI.MapWindow.MainWindow.WinWidth - (2 * MapWindow.MapBorder);
        controller.UI.MapWindow.MapViewer.SceneHeight = controller.UI.MapWindow.MainWindow.WinHeight - (2 * MapWindow.MapBorder);
        controller.UI.Engine.StrategicMap.Activate();
        controller.UI.RealmWindow.Window.Visible = false;
        controller.UI.MapEvents.TheMapArmyDeselected();
        controller.UI.MapEvents.TheMapStructureDeselected();
        // The close of the last map raised no deselect event. The original cleared only the army and
        // the structure here (deviations.md section 162).
        controller.UI.MapEvents.TheMapItemsDeselected();
        controller.CombatUnit = null;
        // The original call at 0x455194 targets UpdatePlayerIndicator (0x457508).
        controller.UI.TaskBar.UpdatePlayerIndicator();
        controller.UI.PlayerInfoWindow.UpdatePlayer();
        StrategicMap containsStrategicMap = controller.UI.Engine.StrategicMap;
        if (containsStrategicMap.Status.Contains(HexSpriteMapStatuses.Activated))
        {
            TurnButton turn = controller.UI.TaskBar.WorldTurnButton;
            if (containsStrategicMap.SeatedPlayer is not null)
            {
                turn.LastPlayer = containsStrategicMap.Players[containsStrategicMap.SeatedPlayer].PlayerRace ?? RaceNumber.Independents;
                turn.CurrentPlayer = turn.LastPlayer;
                turn.AnimationFrame = turn.CurrentPlayer * 7;
                controller.UI.TaskBar.CurrentPlayerImage.Visible = containsStrategicMap.PlayMode == PlayMode.Turn;
            }
            else
            {
                turn.CurrentPlayer = RaceNumber.Independents;
                turn.LastPlayer = turn.CurrentPlayer;
                turn.AnimationFrame = turn.CurrentPlayer * 7;
                controller.UI.TaskBar.CurrentPlayerImage.Visible = false;
            }
        }
        controller.UI.TaskBar.WorldClockDelay = 0;
        controller.UI.TaskBar.ChatButton.ImageLibraryIndexUp = 14;
        controller.UI.TaskBar.ChatFlash = 0;
        controller.UI.VideoDialog.SetSceneSize(controller.UI.VideoDialog.DisplayWidth, height: controller.UI.VideoDialog.DisplayHeight);
    }
}
