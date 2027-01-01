
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

public static class WindowActions
{
    internal static void RestoreWindowLayout(General controller)
    {
        Rect scannerRectangle = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.Scanner);
        Window scanner = controller.UI.ScannerWindow.MainWindow;
        if (scannerRectangle.Right != 0)
        {
            scanner.Alignment.TopOffset = scannerRectangle.Top;
            scanner.Alignment.RightOffset = scannerRectangle.Left;
            scanner.WinWidth = scannerRectangle.Right;
            scanner.WinHeight = scannerRectangle.Bottom;
        }
        else
        {
            scanner.Alignment.TopOffset = 0;
            scanner.Alignment.RightOffset = 0;
            scanner.WinWidth = scanner.MinWidth;
            scanner.WinHeight = scanner.MinHeight;
        }

        Rect playerInfoRectangle = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.PlayerInfo);
        Window playerInfo = controller.UI.PlayerInfoWindow.MainWindow;
        if (playerInfoRectangle.Right != 0)
        {
            playerInfo.Alignment.BottomOffset = playerInfoRectangle.Top;
            playerInfo.Alignment.RightOffset = playerInfoRectangle.Left;
            playerInfo.WinWidth = playerInfoRectangle.Right;
            playerInfo.WinHeight = playerInfoRectangle.Bottom;
        }
        else
        {
            playerInfo.Alignment.BottomOffset = 0;
            playerInfo.Alignment.RightOffset = 0;
            playerInfo.WinWidth = playerInfo.MinWidth;
            playerInfo.WinHeight = playerInfo.MinHeight;
        }

        Rect unitRectangle = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.Unit);
        Window unitWindow = controller.UI.UnitWindow.MainWindow;
        if (unitRectangle.Right != 0)
        {
            Alignment alignment = unitWindow.Alignment;
            alignment.AlignWidth = AlignWidth.Left;
            alignment.AlignHeight = AlignHeight.Top;
            alignment.TopOffset = unitRectangle.Top;
            alignment.LeftOffset = unitRectangle.Left;

            unitWindow.WinWidth = unitRectangle.Right;
            unitWindow.WinHeight = unitRectangle.Bottom;
        }
        else
        {
            Alignment alignment = unitWindow.Alignment;
            alignment.AlignWidth = AlignWidth.Center;
            alignment.AlignHeight = AlignHeight.Center;

            unitWindow.WinWidth = unitWindow.MinWidth;
            unitWindow.WinHeight = unitWindow.MinHeight;
        }

        _ = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.Unapplied);
        _ = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.UnappliedNext);
        Rect realmRectangle = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.Realm);
        Window realm = controller.UI.RealmWindow.Window;
        if (realmRectangle.Right != 0)
        {
            Alignment alignment = realm.Alignment;
            alignment.AlignWidth = AlignWidth.Left;
            alignment.AlignHeight = AlignHeight.Top;
            alignment.TopOffset = realmRectangle.Top;
            alignment.LeftOffset = realmRectangle.Left;

            realm.WinWidth = realmRectangle.Right;
            realm.WinHeight = realmRectangle.Bottom;
        }
        else
        {
            Alignment alignment = realm.Alignment;
            alignment.BottomOffset = controller.UI.TaskBar.TaskWindow.WinHeight;
            alignment.LeftOffset = 0;
            alignment.RightOffset = scanner.WinWidth;
            alignment.AlignWidth = AlignWidth.Both;
            alignment.AlignHeight = AlignHeight.Bottom;

            realm.WinWidth = realm.MinWidth;
            realm.WinHeight = realm.MinHeight;
        }

        Rect magicRectangle = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.Magic);
        Window magic = controller.UI.MagicWindow.Window;
        if (magicRectangle.Right != 0)
        {
            Alignment alignment = magic.Alignment;
            alignment.AlignWidth = AlignWidth.Left;
            alignment.AlignHeight = AlignHeight.Top;
            alignment.TopOffset = magicRectangle.Top;
            alignment.LeftOffset = magicRectangle.Left;

            magic.WinWidth = magicRectangle.Right;
            magic.WinHeight = magicRectangle.Bottom;
        }
        else
        {
            Alignment alignment = magic.Alignment;
            alignment.BottomOffset = controller.UI.TaskBar.TaskWindow.WinHeight;
            alignment.LeftOffset = 0;
            alignment.RightOffset = scanner.WinWidth;
            alignment.AlignWidth = AlignWidth.Both;
            alignment.AlignHeight = AlignHeight.Bottom;

            magic.WinWidth = magic.MinWidth;
            magic.WinHeight = magic.MinHeight;
        }

        Rect controlsRectangle = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.Control);
        Window controls = controller.UI.ControlWindow.MainWindow;
        if (controlsRectangle.Right != 0)
        {
            controls.Alignment.TopOffset = controlsRectangle.Top;
            controls.Alignment.RightOffset = controlsRectangle.Left;
            controls.WinWidth = controlsRectangle.Right;
            controls.WinHeight = controlsRectangle.Bottom;
        }
        else
        {
            controls.Alignment.TopOffset = scanner.WinHeight;
            controls.Alignment.RightOffset = 0;
            controls.WinWidth = controls.MinWidth;
            controls.WinHeight = controls.MinHeight;
        }

        Rect infoRectangle = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.Info);
        Window info = controller.UI.InfoWindow.MainWindow;
        if (infoRectangle.Right != 0)
        {
            info.Alignment.TopOffset = infoRectangle.Top;
            info.Alignment.RightOffset = infoRectangle.Left;
            info.WinWidth = infoRectangle.Right;
            info.WinHeight = infoRectangle.Bottom;
        }
        else
        {
            info.Alignment.TopOffset = scanner.WinHeight;
            info.Alignment.RightOffset = 0;
            info.WinWidth = info.MinWidth;
            info.WinHeight = info.MinHeight;
        }

        Rect chatRectangle = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.Chat);
        Window chat = controller.UI.ChatWindow.MainWindow;
        if (chatRectangle.Right != 0)
        {
            Alignment alignment = chat.Alignment;
            alignment.AlignWidth = AlignWidth.Left;
            alignment.BottomOffset = chatRectangle.Top;
            alignment.LeftOffset = chatRectangle.Left;

            chat.WinWidth = chatRectangle.Right;
            chat.WinHeight = chatRectangle.Bottom;
        }
        else
        {
            Alignment alignment = chat.Alignment;
            alignment.AlignWidth = AlignWidth.Both;
            alignment.LeftOffset = 0;
            alignment.RightOffset = scanner.MinWidth;
            alignment.BottomOffset = controller.UI.TaskBar.TaskWindow.WinHeight;

            chat.WinWidth = chat.MinWidth;
            chat.WinHeight = chat.MinHeight;
        }

        Rect combatScannerRectangle = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.CombatScanner);
        Window tacticalBattleScanner = controller.UI.CombatScanner.CombatScannerWindow;
        if (combatScannerRectangle.Right != 0)
        {
            tacticalBattleScanner.Alignment.TopOffset = combatScannerRectangle.Top;
            tacticalBattleScanner.Alignment.RightOffset = combatScannerRectangle.Left;
            tacticalBattleScanner.WinWidth = combatScannerRectangle.Right;
            tacticalBattleScanner.WinHeight = combatScannerRectangle.Bottom;
        }
        else
        {
            tacticalBattleScanner.Alignment.TopOffset = 0;
            tacticalBattleScanner.Alignment.RightOffset = 0;
            tacticalBattleScanner.WinWidth = tacticalBattleScanner.MinWidth;
            tacticalBattleScanner.WinHeight = tacticalBattleScanner.MinHeight;
        }

        Rect combatUnitRectangle = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.CombatUnit);
        Window tacticalBattleUnit = controller.UI.CombatUnitInfo.MainWindow;
        if (combatUnitRectangle.Right != 0)
        {
            tacticalBattleUnit.Alignment.BottomOffset = combatUnitRectangle.Top;
            tacticalBattleUnit.Alignment.RightOffset = combatUnitRectangle.Left;
            tacticalBattleUnit.WinWidth = combatUnitRectangle.Right;
            tacticalBattleUnit.WinHeight = combatUnitRectangle.Bottom;
        }
        else
        {
            tacticalBattleUnit.Alignment.BottomOffset = 0;
            tacticalBattleUnit.Alignment.RightOffset = 0;
            tacticalBattleUnit.WinWidth = tacticalBattleUnit.MinWidth;
            tacticalBattleUnit.WinHeight = tacticalBattleUnit.MinHeight;
        }

        Rect mapViewRectangle = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.BattleMap);
        if (mapViewRectangle.Right != 0)
        {
            controller.UI.MapWindow.MapRectangle = mapViewRectangle;
            controller.UI.MapWindow.MapAlignHeight = AlignHeight.Top;
            controller.UI.MapWindow.MapAlignWidth = AlignWidth.Left;
        }
        else
        {
            controller.UI.MapWindow.MapAlignHeight = AlignHeight.Both;
            controller.UI.MapWindow.MapAlignWidth = AlignWidth.Both;
            Rect rectangle = new(0, 0, tacticalBattleScanner.MinWidth, controller.UI.TaskBar.TaskWindow.WinHeight);
            controller.UI.MapWindow.MapRectangle = rectangle;
        }

        Rect mapWindowRectangle = controller.UI.Engine.Registry.ReadRectangle((int)WindowLayoutSlot.WorldMap);
        Window map = controller.UI.MapWindow.MainWindow;
        if (mapWindowRectangle.Right != 0)
        {
            Alignment alignment = map.Alignment;
            alignment.AlignHeight = AlignHeight.Top;
            alignment.AlignWidth = AlignWidth.Left;
            alignment.TopOffset = mapWindowRectangle.Top;
            alignment.LeftOffset = mapWindowRectangle.Left;

            map.WinWidth = mapWindowRectangle.Right;
            map.WinHeight = mapWindowRectangle.Bottom;
        }
        else
        {
            Alignment alignment = map.Alignment;
            alignment.AlignHeight = AlignHeight.Both;
            alignment.AlignWidth = AlignWidth.Both;
            alignment.TopOffset = 0;
            alignment.LeftOffset = 0;
            alignment.RightOffset = scanner.MinWidth;
            alignment.BottomOffset = controller.UI.TaskBar.TaskWindow.WinHeight;
        }

        (Rect Rectangle, Window Window)[] panels =
        [
            (scannerRectangle, scanner),
            (playerInfoRectangle, playerInfo),
            (controlsRectangle, controls),
            (infoRectangle, info),
            (combatScannerRectangle, tacticalBattleScanner),
            (combatUnitRectangle, tacticalBattleUnit),
        ];
        controller.KeepSidePanelPlaces([.. panels.Where(static panel => panel.Rectangle.Right != 0).Select(static panel => panel.Window)]);
    }
}
