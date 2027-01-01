using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.UI.Dialogs;

public sealed partial class CombatMapEvents
{
    /// <summary>The combat songs Defend, Outnumber and Races. The pick is an int, so the cases stay indexes.</summary>
    private const int CombatSongCount = 3;

    public void CombatMapActivateMap()
    {
        _ = AudioHost.SongPlayer.Pause(false);
        if (UI.Engine.Demo)
        {
            _ = AudioPlayback.PlaySong("Songs\\Combat\\Defend.IT", fadeOut: SongPlayer.PlayFadeOut, fadeIn: 0, loop: true);
        }
        else
        {
            // The song is presentation: it comes from the sound generator (issue 417).
            switch (SoundRandom.Pick(CombatSongCount))
            {
                case 0:
                    _ = AudioPlayback.PlaySong("Songs\\Combat\\Defend.IT", fadeOut: SongPlayer.PlayFadeOut, fadeIn: 0, loop: true);
                    break;
                case 1:
                    _ = AudioPlayback.PlaySong("Songs\\Combat\\Outnum.IT", fadeOut: SongPlayer.PlayFadeOut, fadeIn: 0, loop: true);
                    break;
                case 2:
                    _ = AudioPlayback.PlaySong("Songs\\Combat\\Races.IT", fadeOut: SongPlayer.PlayFadeOut, fadeIn: 0, loop: true);
                    break;
                default:
                    break;
            }
        }

        UI.MapWindow.MapViewer.HexSpriteMap = UI.Engine.CombatMap;
        UI.CombatScanner.Scanner.SetMap(UI.Engine.CombatMap);
        UI.CombatScanner.Scanner.PreviousWidth = 0;
        UI.CombatScanner.Scanner.Incremental = false;
        UI.CombatScanner.Scanner.Sized = false;
        UI.CombatScanner.Scanner.UpdateStep = -1;
        if (!GateSwitches.EmulateOriginalBugs)
        {
            // The title area of the original reaches two rows into the small map, so a drag that begins there took the window with it.
            Window scannerWindow = UI.CombatScanner.CombatScannerWindow;
            scannerWindow.DragHeight = Math.Min(scannerWindow.DragHeight, val2: UI.CombatScanner.Scanner.WinTop - scannerWindow.BorderHeight + 1);
        }

        UI.MapWindow.MainWindow.Visible = true;
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        strategicMap.HideWindowsForBattle(UI.General.HideWindows);
        UI.Engine.CombatMap = strategicMap.CombatMap;
        UI.MapWindow.MainWindow.Visible = UI.Engine.CombatMap.PlaySounds;
        UI.MapWindow.WorldAlignWidth = UI.MapWindow.MainWindow.Alignment.AlignWidth;
        UI.MapWindow.WorldAlignHeight = UI.MapWindow.MainWindow.Alignment.AlignHeight;
        Rect worldRectangle = UI.MapWindow.WorldRectangle;
        worldRectangle.Left = UI.MapWindow.MainWindow.Alignment.LeftOffset;
        UI.MapWindow.WorldRectangle = worldRectangle;
        Rect worldRectangleTop = UI.MapWindow.WorldRectangle;
        worldRectangleTop.Top = UI.MapWindow.MainWindow.Alignment.TopOffset;
        UI.MapWindow.WorldRectangle = worldRectangleTop;
        if (UI.MapWindow.WorldAlignWidth == AlignWidth.Both)
        {
            Rect worldRectangleRight = UI.MapWindow.WorldRectangle;
            worldRectangleRight.Right = UI.MapWindow.MainWindow.Alignment.RightOffset;
            UI.MapWindow.WorldRectangle = worldRectangleRight;
        }
        else
        {
            Rect worldRectangleRight = UI.MapWindow.WorldRectangle;
            worldRectangleRight.Right = UI.MapWindow.MainWindow.WinWidth;
            UI.MapWindow.WorldRectangle = worldRectangleRight;
        }

        if (UI.MapWindow.WorldAlignHeight == AlignHeight.Both)
        {
            Rect worldRectangleBottom = UI.MapWindow.WorldRectangle;
            worldRectangleBottom.Bottom = UI.MapWindow.MainWindow.Alignment.BottomOffset;
            UI.MapWindow.WorldRectangle = worldRectangleBottom;
        }
        else
        {
            Rect worldRectangleBottom = UI.MapWindow.WorldRectangle;
            worldRectangleBottom.Bottom = UI.MapWindow.MainWindow.WinHeight;
            UI.MapWindow.WorldRectangle = worldRectangleBottom;
        }

        UI.MapWindow.MainWindow.Alignment.LeftOffset = UI.MapWindow.MapRectangle.Left;
        UI.MapWindow.MainWindow.Alignment.TopOffset = UI.MapWindow.MapRectangle.Top;
        UI.MapWindow.MainWindow.Alignment.RightOffset = UI.MapWindow.MapRectangle.Right;
        UI.MapWindow.MainWindow.Alignment.BottomOffset = UI.MapWindow.MapRectangle.Bottom;
        UI.MapWindow.MainWindow.WinWidth = UI.MapWindow.MapRectangle.Right;
        UI.MapWindow.MainWindow.WinHeight = UI.MapWindow.MapRectangle.Bottom;
        UI.MapWindow.MainWindow.Alignment.AlignWidth = UI.MapWindow.MapAlignWidth;
        UI.MapWindow.MainWindow.Alignment.AlignHeight = UI.MapWindow.MapAlignHeight;
        UI.MapWindow.MainWindow.Aligned = false;
        UI.TaskBar.WorldPanel.Visible = false;
        UI.TaskBar.CombatPanel.Visible = true;
        UI.TaskBar.UpdateCombatPlayerIndicator();
        UI.TaskBar.AutoCombatCheckBox.Checked = false;
        UI.TaskBar.CombatChatButton.Visible = UI.TaskBar.ChatButton.Visible;
        UI.TaskBar.HasCombatUnit = false;
        UI.TaskBar.TaskWindow.IsDrawn = false;
        UI.General.StartBattlePanels();
        UI.CombatScanner.CombatScannerWindow.Visible = UI.Engine.CombatMap.PlaySounds && !UI.General.IsClosedByPlayer(UI.CombatScanner.CombatScannerWindow);
        UI.TaskBar.HasBattleMap = UI.Engine.CombatMap.PlaySounds;
        UI.CombatUnitInfo.MainWindow.Visible = false;
        CombatMap combatMap = UI.Engine.CombatMap;
        if (!combatMap.PlaySounds)
        {
            _chatHeight = UI.ChatWindow.MainWindow.WinHeight;
            UI.ChatWindow.MainWindow.Alignment.AlignHeight = AlignHeight.Both;
        }
        else
        {
            _chatHeight = 0;
        }

        if (UI.General.ChatVisible || !combatMap.PlaySounds)
        {
            UI.ChatWindow.MainWindow.Visible = true;
        }
    }
}
