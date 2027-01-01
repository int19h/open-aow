using System.Text;
using Aow.Game.Combat;
using Aow.Game.Host;
using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

public sealed class TouchCommandTests
{
    public enum Press { Swipe, Hold, Tap, Mouse }

    [InstalledManifestTheory(playedSave: true)]
    [InlineData(false, Press.Swipe)]
    [InlineData(false, Press.Tap)]
    [InlineData(false, Press.Mouse)]
    [InlineData(true, Press.Swipe)]
    [InlineData(true, Press.Tap)]
    [InlineData(true, Press.Mouse)]
    public void EndTurnNeedsATapOrMouse(bool battle, Press press)
        => InGame(battle, press: press, test: form =>
        {
            TaskBar bar = form.UI.TaskBar;
            TurnButton button = battle ? bar.CombatTurnButton : bar.WorldTurnButton;
            Assert.False(button.Animating);
            Assert.False(button.Checked);
            Send(form, press: press, control: button);
            Assert.Equal(press != Press.Swipe, actual: button.Checked);
        });

    [InstalledManifestTheory(playedSave: true)]
    [InlineData(Press.Swipe)]
    [InlineData(Press.Tap)]
    [InlineData(Press.Mouse)]
    public void AutoCombatNeedsATapOrMouse(Press press)
        => InGame(battle: true, press: press, test: form =>
        {
            CombatMap map = form.UI.Engine.CombatMap;
            TacticalBattlePlayer player = map.Players.GetPlayers(map.SeatedCombatPlayer!.Value);
            Assert.False(player.Auto);
            Send(form, press: press, control: form.UI.TaskBar.AutoCombatCheckBox);
            Assert.Equal(press != Press.Swipe, actual: player.Auto);
        });

    [InstalledManifestTheory(playedSave: true)]
    [InlineData(Press.Swipe)]
    [InlineData(Press.Hold)]
    [InlineData(Press.Tap)]
    [InlineData(Press.Mouse)]
    public void EndMenuNeedsATapOrMouse(Press press)
        => InGame(battle: false, press: press, test: form =>
        {
            Menu menu = form.UI.TaskBar.WorldStartMenuBar.Menus.Single().SubMenus.Single(menu => menu.Name == "EndMenu");
            Show(form, menu: menu);
            int x = menu.WinLeft + (menu.WinWidth / 2);
            int y = menu.WinTop + menu.FrameTop + (menu.ItemHeight / 2);
            form.MouseMove(ShiftStates.None, x, y);
            Assert.Equal(0, menu.Highlighted);
            Assert.False(form.UI.ConfirmationDialog.Window.Visible);
            Send(form, press: press, x, y);
            Assert.Equal(press is Press.Tap or Press.Mouse, actual: form.UI.ConfirmationDialog.Window.Visible);
        });

    [InstalledManifestTheory(playedSave: true)]
    [InlineData(Press.Swipe)]
    [InlineData(Press.Hold)]
    [InlineData(Press.Tap)]
    [InlineData(Press.Mouse)]
    public void BannerAbilityNeedsATapOrMouse(Press press)
        => InGame(battle: false, press: press, test: form =>
        {
            StrategicMap map = form.UI.Engine.StrategicMap;
            Hero hero = map.Players[map.SeatedPlayer].Leader!;
            hero.ClearOwnAbilities();
            hero.AddOwnAbility(map.Engine.GamePack.AbilityControl[AbilityId.Healing]);
            form.UI.General.SelectedUnit = hero;
            UnitBanner banner = form.UI.UnitBanner;
            Show(form, menu: banner.BannerMenu);
            Assert.Equal(1, form.UI.General.ActiveAbilityCount);
            Assert.False(form.UI.UnitSelectionDialog.Window.Visible);
            ListBox list = banner.AbilityList;
            int x = list.AbsoluteLeft + 20;
            int y = list.AbsoluteTop + list.BorderHeight + (list.ItemHeight / 2);
            Assert.Equal(FingerDragTarget.Mouse, form.DragAt(x, y).Target);
            Send(form, press: press, x, y);
            Assert.Equal(press is Press.Tap or Press.Mouse, actual: form.UI.UnitSelectionDialog.Window.Visible);
        });

    private static void Show(MainForm form, Menu menu)
    {
        menu.WinLeft = 200;
        menu.WinTop = 100;
        menu.Visible = true;
        TitleSceneSizeTests.Step(form);
        Assert.True(menu.Visible);
    }

    private static void InGame(bool battle, Press press, Action<MainForm> test)
        => WindowLayoutCheck.Boot(1_212, 480, loadSave: true, body: (form, host) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            form.UI.Engine.Hooks.SuppressAI = true;
            if (battle)
            {
                EventWindowBattle670Tests.StartBattle(form, report: new StringBuilder());
                CombatMap combatMap = map.CombatMap!;
                combatMap.NewTurn(combatMap.SeatedCombatPlayer!.Value);
            }

            TaskBar bar = form.UI.TaskBar;
            TurnButton button = battle ? bar.CombatTurnButton : bar.WorldTurnButton;
            for (int i = 0; i < 100 && (button.Animating || button.CurrentPlayer != button.LastPlayer); i++)
            {
                TitleSceneSizeTests.Step(form);
            }

            form.UI.General.Manager.OverlayPriority = 0;
            host.CursorShown = press == Press.Mouse;
            test(form);
        });

    private static void Send(MainForm form, Press press, UIComponent control)
        => Send(form, press: press, control.AbsoluteLeft + (control.WinWidth / 2), control.AbsoluteTop + (control.WinHeight / 2));

    private static void Send(MainForm form, Press press, int x, int y)
    {
        TouchInput input = new(form);
        switch (press)
        {
            case Press.Swipe:
                input.Swipe(x, y);
                break;
            case Press.Hold:
                input.Hold(x, y);
                break;
            case Press.Tap:
                input.Tap(x, y);
                break;
            case Press.Mouse:
                DisplayViewport viewport = DisplayViewport.Fit(1_212, imageHeight: 480, windowWidth: 1_212, windowHeight: 480);
                InputMapper mapper = new();
                mapper.Motion(x, y, state: 0, viewport: viewport, sink: form);
                mapper.Button(1, down: true, milliseconds: 1_000, x, y, viewport: viewport, sink: form);
                mapper.Button(1, down: false, milliseconds: 1_060, x, y, viewport: viewport, sink: form);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(press));
        }
    }
}
