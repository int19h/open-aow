// Translated from AOWMWindow.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Host;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// saved map rectangle, saved alignment
public sealed partial class MapWindow(UIContext ui) : UIModule(ui)
{
    /// <summary>The window cursor that tells the host to draw the cursor the map mouse chose.</summary>
    public const int MapMouseCursor = 9_999;

    // InitializeComponent sets every layout member before the module runs.
    public Window MainWindow { get; set; } = null!;
    public HexSpriteMapViewer MapViewer { get; set; } = null!;

    public Rect WorldRectangle { get; internal set; }
    public Rect MapRectangle { get; internal set; }

    public AlignWidth WorldAlignWidth { get; set; }
    public AlignWidth MapAlignWidth { get; set; }
    public AlignHeight WorldAlignHeight { get; set; }
    public AlignHeight MapAlignHeight { get; set; }

    /// <summary>A battle moves the window to its battle place when the window starts to show the map of the battle.</summary>
    internal bool IsAtBattlePlace => UI.Engine.StrategicMapOrNull?.CombatMap is { } combatMap && MapViewer.HexSpriteMap == combatMap;

    /// <summary>Where the window stands over the world map. During a battle this is the place it returns to.</summary>
    internal (AlignWidth AlignWidth, Rect Rectangle) WorldPlace => IsAtBattlePlace ? (WorldAlignWidth, WorldRectangle) : PresentPlace;

    /// <summary>Where the window stands in a battle. Outside a battle this is the place of the last one.</summary>
    internal (AlignWidth AlignWidth, Rect Rectangle) BattlePlace => IsAtBattlePlace ? PresentPlace : (MapAlignWidth, MapRectangle);

    private (AlignWidth AlignWidth, Rect Rectangle) PresentPlace
        => (MainWindow.Alignment.AlignWidth, new Rect(MainWindow.Alignment.LeftOffset, MainWindow.Alignment.TopOffset, MainWindow.WinWidth, MainWindow.WinHeight));

    // The end of a battle that the closed world ended shows the world again, after the windows let go of it.
    internal override void ForgetWorld() => MapViewer.HexSpriteMap = null;

    // AOWMWindow.pas:61
    public bool InsideMap(int x, int y) => x > MainWindow.WinLeft + 12 && x < MainWindow.WinLeft + MainWindow.WinWidth - 12 && y > MainWindow.WinTop + 12 && y < MainWindow.WinTop + MainWindow.WinHeight - 12;

    // AOWMWindow.pas:53
    public void MWindowCreate()
    {
        MainWindow.ImageLibraryFrame = UI.Graphics.GenericFrames;
        MainWindow.WindowManager = UI.General.Manager;
        MapAlignWidth = AlignWidth.Both;
        MapAlignHeight = AlignHeight.Both;
    }

    // AOWMWindow.pas:68
    public void MapWindowMouseDown(MouseButton button, ShiftStates shift, int X, int Y)
    {
        if (InsideMap(X, Y))
        {
            int sceneX = X - 12 - MainWindow.WinLeft;
            int sceneY = Y - 12 - MainWindow.WinTop;
            // Port extension: a scene larger than the map shows the map centered (THSMapViewer.ShowScene).
            if (MapViewer.SceneToMapMouse(sceneX, sceneY) is (int mapX, int mapY))
            {
                UI.Engine.StrategicMap.Mouse.Down(button, shift, mapX, mapY);
            }
        }
    }

    // AOWMWindow.pas:74
    public void MapWindowMouseUp(MouseButton button, ShiftStates shift, int X, int Y)
    {
        if (InsideMap(X, Y))
        {
            int sceneX = X - 12 - MainWindow.WinLeft;
            Window window = MainWindow;
            int sceneY = Y - 12 - window.WinTop;
            // Port extension: the black area around a centered map is outside the map.
            (int mapX, int mapY) = MapViewer.SceneToMapMouse(sceneX, sceneY) ?? new PixelPoint(-1, -1);
            UI.Engine.StrategicMap.Mouse.Up(button, shift, mapX, mapY);
        }
        else
        {
            UI.Engine.StrategicMap.Mouse.Up(button, shift, -1, -1);
        }
    }

    // AOWMWindow.pas:82
    public void MapWindowMouseMove(ShiftStates shift, int X, int Y)
    {
        Window window = MainWindow;
        if (X > window.WinLeft + 11 && X < MainWindow.WinLeft + window.WinWidth - 11 && Y > window.WinTop + 11 && Y < window.WinTop + window.WinHeight - 11)
        {
            int sceneX = X - 12 - MainWindow.WinLeft;
            int sceneY = Y - 12 - window.WinTop;
            // Port extension: the black area around a centered map is outside the map.
            (int mapX, int mapY) = MapViewer.SceneToMapMouse(sceneX, sceneY) ?? new PixelPoint(-1, -1);
            UI.Engine.StrategicMap.Mouse.Move(shift, mapX, mapY);
            MainWindow.Cursor = MapMouseCursor;
        }
    }

    // AOWMWindow.pas:93
    public void MapViewerSceneChanged()
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (strategicMap.SeatedPlayer is not null)
        {
            UI.ScannerWindow.Scanner.SetTWidth(UI.MapWindow.MapViewer.SceneWidth / 32);
            UI.ScannerWindow.Scanner.SetTHeight(UI.MapWindow.MapViewer.SceneHeight / 32);
            UI.ScannerWindow.Scanner.TLeft = (MapViewer.SceneX / 32) - 6;
            UI.ScannerWindow.Scanner.TTop = (MapViewer.SceneY / 32) - 6;
            UI.CombatScanner.Scanner.SetTWidth(UI.MapWindow.MapViewer.SceneWidth / 32);
            UI.CombatScanner.Scanner.SetTHeight(UI.MapWindow.MapViewer.SceneHeight / 32);
            UI.CombatScanner.Scanner.TLeft = (UI.MapWindow.MapViewer.SceneX / 32) - 6;
            UI.CombatScanner.Scanner.TTop = (UI.MapWindow.MapViewer.SceneY / 32) - 6;
        }

        if (strategicMap.CombatMap is null)
        {
            if (strategicMap.MapContainer[MapViewer.SceneL] != UI.ScannerWindow.Scanner.Level)
            {
                Scanner scanner = UI.ScannerWindow.Scanner;
                scanner.UpdateStep = -1;
                scanner.SetLevel(strategicMap.MapContainer[MapViewer.SceneL]);

                UI.ScannerWindow.ScannerTabs.SetIndex(MapViewer.SceneL);
            }
        }

        StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
        if (engineStrategicMap.CombatMap is not null)
        {
            HexSpriteMapMouse hexSpriteMapMouse = engineStrategicMap.CombatMap.Mouse;
            hexSpriteMapMouse.Move(ShiftStates.None, hexSpriteMapMouse.X, hexSpriteMapMouse.Y);
        }
        else
        {
            HexSpriteMapMouse hexSpriteMapMouse = UI.Engine.StrategicMap.Mouse;
            hexSpriteMapMouse.Move(ShiftStates.None, hexSpriteMapMouse.X, hexSpriteMapMouse.Y);
        }
    }

    // AOWMWindow.pas:122
    public void MapWindowResize()
    {
        MainWindow.Alignment.LeftOffset = MainWindow.WinLeft;
        MainWindow.Alignment.TopOffset = MainWindow.WinTop;
        MainWindow.Alignment.AlignWidth = AlignWidth.Left;
        MainWindow.Alignment.AlignHeight = AlignHeight.Top;

        MapViewer.SceneWidth = MainWindow.WinWidth - 24;
        MapViewer.SceneHeight = MainWindow.WinHeight - 24;
    }

    // AOWMWindow.pas:136
    public void MapWindowExit() => UI.Engine.StrategicMapOrNull?.Mouse.Move(ShiftStates.None, -1, -1);

    // AOWMWindow.pas:150
    public void MapWindowPreDrawSurface(Surface? surface, int x, int y)
    {
        if (UI.Engine.StrategicMapOrNull is not null)
        {
            MapViewer.SceneWidth = MainWindow.WinWidth - 24;
            MapViewer.SceneHeight = MainWindow.WinHeight - 24;
            if (MainWindow.DoubleBuffered)
            {
                // The window makes its back surface before it draws.
                MapViewer.ShowScene(12, 12, surface: MainWindow.BackSurface!);
            }
            else
            {
                // The window passes the display's surface.
                MapViewer.ShowScene(x + 12, y + 12, surface: surface!);
            }
        }
    }

    // AOWMWindow.pas:163
    [SuppressMessage("Style", "IDE0010:Populate switch", Justification = "A key this method does not read does nothing.")]
    public void MapWindowKeyDown(UIComponent sender, VirtualKey key, ShiftStates shift)
    {
        StrategicMap? strategicMap = UI.Engine.StrategicMapOrNull;
        if (strategicMap is not null && UI.Engine.CombatMapOrNull is null)
        {
            strategicMap.Keyboard.KeyDown(key, shift);
            PressEndTurnShortcut(key, shift);
        }

        VirtualKey mappedKey = key;
        switch (UI.Engine.Language)
        {
            case (byte)GameSettings.Language.Spanish:
                switch (key)
                {
                    case VirtualKey.A:
                        if (shift.Contains(ShiftStates.Control))
                        {
                            mappedKey = VirtualKey.O;
                        }

                        break;
                    case VirtualKey.G:
                        if (shift.Contains(ShiftStates.Control))
                        {
                            mappedKey = VirtualKey.S;
                        }

                        break;
                    default:
                        break;
                }

                break;
            default:
                break;
        }

        if (MapViewer is not null && UI.Engine.StrategicMapOrNull is not null)
        {
            switch (mappedKey)
            {
                case VirtualKey.Left:
                    UI.MapWindow.MapViewer.SceneX = UI.MapWindow.MapViewer.SceneX - 32;
                    sender.Handled = true;
                    break;
                case VirtualKey.Right:
                    UI.MapWindow.MapViewer.SceneX = UI.MapWindow.MapViewer.SceneX + 32;
                    sender.Handled = true;
                    break;
                case VirtualKey.Up:
                    UI.MapWindow.MapViewer.SceneY = UI.MapWindow.MapViewer.SceneY - 32;
                    sender.Handled = true;
                    break;
                case VirtualKey.Down:
                    UI.MapWindow.MapViewer.SceneY = UI.MapWindow.MapViewer.SceneY + 32;
                    sender.Handled = true;
                    break;
                case VirtualKey.PageUp:
                    UI.MapWindow.MapViewer.SceneL = UI.MapWindow.MapViewer.SceneL - 1;
                    break;
                case VirtualKey.PageDown:
                    UI.MapWindow.MapViewer.SceneL = UI.MapWindow.MapViewer.SceneL + 1;
                    break;
                case VirtualKey.M:
                    UI.Engine.CombatMapOrNull?.UnitSelection.MoveUnits();

                    sender.Handled = true;
                    break;
                case VirtualKey.N:
                    UI.Engine.CombatMapOrNull?.SelectNextUnit(true);

                    sender.Handled = true;
                    break;
                case VirtualKey.P:
                    UI.Engine.CombatMapOrNull?.SelectNextUnit(false);

                    sender.Handled = true;
                    break;
                case VirtualKey.E:
                case VirtualKey.Enter:
                    if (shift.Contains(ShiftStates.Control) && UI.Engine.CombatMapOrNull is not null)
                    {
                        _ = UI.Engine.CombatMap.EndTurn(false);
                        sender.Handled = true;
                    }

                    break;
                case VirtualKey.O:
                case VirtualKey.F3:
                    if (UI.Engine.CombatMapOrNull is null && (mappedKey == VirtualKey.F3 || shift.Contains(ShiftStates.Control)))
                    {
                        UI.FileDialogWindow.Mode = FileDialogMode.Load;
                        UI.FileDialogWindow.Window.Visible = true;
                    }

                    break;
                case VirtualKey.S:
                case VirtualKey.F4:
                    if (UI.Engine.CombatMapOrNull is null && (mappedKey == VirtualKey.F4 || shift.Contains(ShiftStates.Control)))
                    {
                        UI.FileDialogWindow.Mode = FileDialogMode.Save;
                        UI.FileDialogWindow.Window.Visible = true;
                    }

                    break;
                case VirtualKey.F5:
                    if (UI.Engine.CombatMapOrNull is not null)
                    {
                        CombatMap combatMap = UI.Engine.CombatMap;
                        combatMap.ShowGrid = !combatMap.ShowGrid;
                    }
                    else
                    {
                        StrategicMap engineStrategicMap = UI.Engine.StrategicMap;
                        engineStrategicMap.ShowGrid = !engineStrategicMap.ShowGrid;
                    }

                    break;
                case VirtualKey.F6:
                    if (UI.Engine.Debug && UI.Engine.StrategicMap.ConnectionType != PlayerConnectionType.Network)
                    {
                        CombatMap? engineCombatMap = UI.Engine.CombatMapOrNull;
                        if (engineCombatMap is not null)
                        {
                            engineCombatMap.SetFogEnabled(!engineCombatMap.FogEnabled);
                            CombatMap showMessageCombatMap = UI.Engine.CombatMap;
                            if (showMessageCombatMap.FogEnabled)
                            {
                                showMessageCombatMap.ShowMessage("Fog Enabled");
                            }
                            else
                            {
                                UI.Engine.CombatMap.ShowMessage("Fog Disabled");
                            }
                        }
                        else
                        {
                            StrategicMap? setFogEnabledStrategicMap = UI.Engine.StrategicMapOrNull;
                            if (setFogEnabledStrategicMap is not null)
                            {
                                setFogEnabledStrategicMap.SetFogEnabled(!setFogEnabledStrategicMap.FogEnabled);
                                StrategicMap showMessageStrategicMap = UI.Engine.StrategicMap;
                                if (showMessageStrategicMap.FogEnabled)
                                {
                                    showMessageStrategicMap.ShowMessage("Fog Enabled");
                                }
                                else
                                {
                                    UI.Engine.StrategicMap.ShowMessage("Fog Disabled");
                                }
                            }
                        }
                    }

                    break;
                case VirtualKey.F7:
                    if (UI.Engine.Debug && UI.Engine.StrategicMap.ConnectionType != PlayerConnectionType.Network)
                    {
                        CombatMap? setExplorationEnabledCombatMap = UI.Engine.CombatMapOrNull;
                        if (setExplorationEnabledCombatMap is not null)
                        {
                            setExplorationEnabledCombatMap.SetExplorationEnabled(!setExplorationEnabledCombatMap.ExplorationEnabled);
                            CombatMap explorationEnabledCombatMap = UI.Engine.CombatMap;
                            if (explorationEnabledCombatMap.ExplorationEnabled)
                            {
                                explorationEnabledCombatMap.ShowMessage("Exploration Enabled");
                            }
                            else
                            {
                                UI.Engine.CombatMap.ShowMessage("Exploration Disabled");
                            }
                        }
                        else
                        {
                            StrategicMap? setExplorationEnabledStrategicMap = UI.Engine.StrategicMapOrNull;
                            if (setExplorationEnabledStrategicMap is not null)
                            {
                                setExplorationEnabledStrategicMap.SetExplorationEnabled(!setExplorationEnabledStrategicMap.ExplorationEnabled);
                                StrategicMap explorationEnabledStrategicMap = UI.Engine.StrategicMap;
                                if (explorationEnabledStrategicMap.ExplorationEnabled)
                                {
                                    explorationEnabledStrategicMap.ShowMessage("Exploration Enabled");
                                }
                                else
                                {
                                    UI.Engine.StrategicMap.ShowMessage("Exploration Disabled");
                                }
                            }
                        }
                    }

                    break;
                case VirtualKey.F8:
                    if (!UI.Engine.Demo && UI.Engine.Registry.Developer)
                    {
                        if (UI.Engine.StrategicMap.CombatMap is not null)
                        {
                            UI.Engine.CombatMap.EndCombat();
                        }
                    }

                    break;
                default:
                    break;
            }
        }
    }

    // AOWMWindow.pas:141. Frame invalidation and measured FPS use the active host.
    public void MapWindowUpdate()
    {
        StrategicMap? strategicMap = UI.Engine.StrategicMapOrNull;
        if (strategicMap is null)
        {
            return;
        }

        strategicMap.UpdateFPS(UI.Engine.Hooks.MeasuredFrameRate ?? GameHost.MainForm.Display.CurrentFrameRate);
        MainWindow.IsDrawn &= MainWindow.DoubleBuffered;
    }
}
