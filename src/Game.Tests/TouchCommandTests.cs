using System.Text;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Host;
using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.Tests;

public sealed class TouchCommandTests
{
    public enum Press { Swipe, Hold, Tap, Mouse }

    [InstalledManifestTheory(playedSave: true)]
    [InlineData(nameof(TaskBar))]
    [InlineData(nameof(ControlWindow))]
    [InlineData(nameof(CityScreen))]
    [InlineData(nameof(ProductionScreen))]
    [InlineData(nameof(UnitWindow))]
    public void CommandBoxesIgnoreASwipeAndTakeATap(string module)
        => InGame(battle: module == nameof(TaskBar), press: Press.Tap, test: form =>
        {
            UIContext ui = form.UI;
            StrategicMap map = ui.Engine.StrategicMap;
            CheckBox box;
            switch (module)
            {
                case nameof(TaskBar):
                    box = ui.TaskBar.AutoCombatCheckBox;
                    break;
                case nameof(ControlWindow):
                    Army army = (Army)map.Players[map.SeatedPlayer].Leader!.Owner!;
                    map.Selection.SelectLocationHexSprite(army.FindArmyHexSprite()!);
                    box = ui.ControlWindow.PartyGuardCheckBox;
                    break;
                case nameof(CityScreen):
                    City city = SmallPlaceScreenTests.Structures<City>(map).First();
                    city.SetPlayer(map.SeatedPlayer);
                    ui.CityScreen.ShowCity(city);
                    box = ui.CityScreen.LoopQueueCheckBox;
                    break;
                case nameof(ProductionScreen):
                    Shipyard shipyard = SmallPlaceScreenTests.Structures<Shipyard>(map).First();
                    shipyard.Player = map.SeatedPlayer;
                    ui.ProductionScreen.ShowPlace(shipyard);
                    box = ui.ProductionScreen.LoopQueueCheckBox;
                    break;
                case nameof(UnitWindow):
                    Hero hero = SmallUnitWindowTests.Subjects(map).Hero;
                    _ = SmallUnitWindowTests.PutItemsOnTheGround(map, hero: hero, count: 1);
                    box = SmallUnitWindowTests.OpenItems(form, hero: hero).Ground1CheckBox;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(module));
            }

            TitleSceneSizeTests.Step(form);
            Assert.True(module == nameof(UnitWindow) ? box.Window.RequiresTap : box.RequiresTap);
            bool initial = box.Checked;
            Send(form, press: Press.Swipe, control: box);
            Assert.Equal(initial, actual: box.Checked);
            Send(form, press: Press.Tap, control: box);
            Assert.NotEqual(initial, actual: box.Checked);
        });

    [InstalledManifestTheory(playedSave: true)]
    [InlineData(nameof(TitleWindow))]
    [InlineData(nameof(IntroScene))]
    [InlineData(nameof(CampaignJoinDialog))]
    [InlineData(nameof(NewTurnDialog))]
    [InlineData(nameof(PyreScreen))]
    [InlineData(nameof(BookWindow))]
    public void PagesIgnoreASwipeAndAHold(string page)
        => WindowLayoutCheck.Boot(1_212, 480, loadSave: page is nameof(NewTurnDialog) or nameof(PyreScreen) or nameof(BookWindow), body: (form, host) =>
        {
            UIContext ui = form.UI;
            host.CursorShown = false;
            TitleSceneSizeTests.Step(form);
            UIComponent surface;
            int splashPressCount = 0;
            switch (page)
            {
                case nameof(TitleWindow):
                    ui.TitleScene.HideScene();
                    ui.TitleWindow.MainWindow.Visible = true;
                    ui.TitleWindow.SplashPanel.Visible = true;
                    surface = ui.TitleWindow.SplashPanel;
                    surface.MousePressed += (_, _) => splashPressCount++;
                    break;
                case nameof(IntroScene):
                    ui.TitleScene.HideScene();
                    ui.IntroScene.Execute();
                    surface = ui.IntroScene.Window;
                    break;
                case nameof(CampaignJoinDialog):
                    ui.TitleScene.HideScene();
                    ui.CampaignJoinDialog.ResetCampaignJoin();
                    ui.CampaignJoinDialog.Stage = CampaignJoinStage.Introduction;
                    surface = ui.CampaignJoinDialog.CharacterGenerationPanel;
                    break;
                case nameof(NewTurnDialog):
                    StrategicMap map = SmallWindowTests.Map(form);
                    ui.NewTurnDialog.ShowNewTurn(new NewTurnEventLog(null, holder: map)
                    {
                        TurnPlayer = map.SeatedPlayer,
                        Mode = NewTurnEventLogMode.Dialog,
                        DialogStyle = NewTurnEventLogDialogStyles.Closeable,
                        Text = "Turn",
                    }, done: null);
                    surface = ui.NewTurnDialog.Window;
                    break;
                case nameof(PyreScreen):
                    ui.PyreScreen.ShowGameOver(new GameOverEventLog(null, holder: ui.Engine) { Player = SmallWindowTests.Map(form).SeatedPlayer!.Value }, done: null);
                    surface = ui.PyreScreen.DeadPanel;
                    break;
                case nameof(BookWindow):
                    _ = SmallWindowTests.Map(form);
                    ui.SpellBook.ShowResearch();
                    TitleSceneSizeTests.Step(form);
                    ui.SpellBook.Book.StartAnimation(PageTurnMode.Left);
                    surface = ui.SpellBook.Book;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(page));
            }

            TitleSceneSizeTests.Step(form);
            Assert.True(IsShowing());
            Send(form, press: Press.Swipe, control: surface);
            Assert.True(IsShowing());
            Send(form, press: Press.Hold, control: surface);
            Assert.True(IsShowing());
            if (page == nameof(TitleWindow))
            {
                // NextSplash has no implementation yet. Check that both presses reached its panel.
                Assert.Equal(2, splashPressCount);
            }
            else
            {
                Send(form, press: Press.Tap, control: surface);
                Assert.False(IsShowing());
            }

            bool IsShowing() => page switch
            {
                nameof(CampaignJoinDialog) => ui.CampaignJoinDialog.ScrollTextView.Visible,
                nameof(BookWindow) => ui.SpellBook.Book.Animating,
                _ => surface.Visible,
            };
        });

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

    [InstalledManifestTheory(playedSave: true)]
    [InlineData(Press.Swipe)]
    [InlineData(Press.Hold)]
    [InlineData(Press.Tap)]
    [InlineData(Press.Mouse)]
    public void CombatAbilityNeedsATapOrMouse(Press press)
        => InGame(battle: true, press: press, test: form =>
        {
            CombatMap combat = form.UI.Engine.CombatMap;
            TacticalBattleUnit unit = BattleRules683Tests.Units(combat).Single(candidate => candidate.CombatPlayer == combat.SeatedCombatPlayer);
            Assert.False(unit.IsLocked());
            Assert.True(unit.MovePoints > 0);
            unit.Troop.AddOwnAbility(combat.Engine.GamePack.AbilityControl[AbilityId.RoundAttack]);
            combat.Selection.UnselectLocation();
            combat.Selection.SelectLocationHexSprite(unit.UnitHexSprite);
            TacticalBattleUnitHexSprite sprite = unit.UnitHexSprite;
            Assert.Equal(-1, actual: sprite.SelectedAbility);
            ListBox list = form.UI.CombatUnitInfo.UnitAbilityList;
            int row = -1;
            for (int i = 0; i < list.Items.Count; i++)
            {
                if (ObjectToInt(list.Items.Objects[i]) == AbilityId.RoundAttack.Value)
                {
                    row = i;
                }
            }

            Assert.InRange(row, low: 0, high: sprite.CombatAbilityCount - 1);
            int frameTop = ImageDraw.Required(list.ImageLibraryFrame, index: list.ImageLibraryIndexFrame + 1).Height;
            int x = list.Window.AbsoluteLeft + list.WinLeft + 20;
            int y = list.Window.AbsoluteTop + list.WinTop + frameTop + (row * list.ItemHeight) + (list.ItemHeight / 2);
            Assert.InRange(x, low: 0, high: 1_211);
            Assert.InRange(y, low: 0, high: 479);
            Assert.Equal(FingerDragTarget.Mouse, actual: form.DragAt(x, y).Target);
            Send(form, press: press, x, y);
            int selected = press is Press.Tap or Press.Mouse ? AbilityId.RoundAttack.Value : -1;
            Assert.Equal(selected, actual: sprite.SelectedAbility);
        });

    [InstalledManifestFact(playedSave: true)]
    public void ASwipeKeepsTheArmedAbilityAndMovesTheHighlight()
        => InGame(battle: true, press: Press.Swipe, test: form =>
        {
            CombatMap combat = form.UI.Engine.CombatMap;
            TacticalBattleUnit unit = BattleRules683Tests.Units(combat).Single(candidate => candidate.CombatPlayer == combat.SeatedCombatPlayer);
            unit.Troop.AddOwnAbility(combat.Engine.GamePack.AbilityControl[AbilityId.RoundAttack]);
            combat.Selection.UnselectLocation();
            combat.Selection.SelectLocationHexSprite(unit.UnitHexSprite);
            TacticalBattleUnitHexSprite sprite = unit.UnitHexSprite;
            ListBox list = form.UI.CombatUnitInfo.UnitAbilityList;
            int armed = RowOf(list, ability: AbilityId.RoundAttack.Value);
            int other = -1;
            for (int i = 0; i < sprite.CombatAbilityCount && i < list.Items.Count; i++)
            {
                if (i != armed)
                {
                    other = i;
                    break;
                }
            }

            Assert.InRange(armed, low: 0, high: sprite.CombatAbilityCount - 1);
            Assert.InRange(other, low: 0, high: sprite.CombatAbilityCount - 1);
            int x = list.Window.AbsoluteLeft + list.WinLeft + 20;
            int yArmed = RowY(list, row: armed);
            int yOther = RowY(list, row: other);
            Assert.NotEqual(yArmed, actual: yOther);
            Assert.Equal(FingerDragTarget.Mouse, actual: form.DragAt(x, yArmed).Target);
            Assert.Equal(FingerDragTarget.Mouse, actual: form.DragAt(x, yOther).Target);
            TouchInput input = new(form);
            input.Tap(x, yArmed);
            Assert.Equal(AbilityId.RoundAttack.Value, actual: sprite.SelectedAbility);
            Assert.Equal(armed, actual: list.Selected);
            // Arming the ability hides the unit list, so this drag does not move the highlight.
            Assert.False(form.UI.CombatUnitInfo.CombatUnitPanel.Visible);
            Assert.True(form.UI.CombatUnitInfo.CombatAbilityPanel.Visible);
            input.Drag((x, yArmed), (x, yOther));
            Assert.Equal(AbilityId.RoundAttack.Value, actual: sprite.SelectedAbility);
            Assert.Equal(armed, actual: list.HoverItem);
            Assert.Equal(armed, actual: list.Selected);
        });

    private static int RowOf(ListBox list, int ability)
    {
        for (int i = 0; i < list.Items.Count; i++)
        {
            if (ObjectToInt(list.Items.Objects[i]) == ability)
            {
                return i;
            }
        }

        return -1;
    }

    private static int RowY(ListBox list, int row)
    {
        int frameTop = ImageDraw.Required(list.ImageLibraryFrame, index: list.ImageLibraryIndexFrame + 1).Height;
        return list.Window.AbsoluteTop + list.WinTop + frameTop + (row * list.ItemHeight) + (list.ItemHeight / 2);
    }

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
                EventWindowBattleTestBase.StartBattle(form, report: new StringBuilder());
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
                Assert.Equal(FingerDragTarget.Mouse, form.DragAt(x, y).Target);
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
