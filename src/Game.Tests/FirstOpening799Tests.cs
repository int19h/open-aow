using System.Collections.Immutable;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 799. A window that opens for the first time moves from the place of its layout to the one for the image, and
/// what it stands over stays complete. The test compares each picture with the one after a redraw of the whole image.
/// </summary>
// It starts whole games, so it stays out of the collection "Engine", whose tests share one small engine.
public sealed class FirstOpening799Tests
{
    // The start menu opens a submenu when the mouse rested on its item for five updates.
    private const int SubMenuFrames = 12;
    private const int WorldFrameLimit = 60;
    private const int SettingsMenuGameplay = 2;

    private static readonly ImmutableArray<(int Width, int Height)> s_images = [(720, 360), (734, 372), (640, 480), (1_024, 768)];

    [InstalledFact]
    public void TheTaskBarIsCompleteUnderTheGameSettingsAndTheirMessage()
        => BootEachImage(SettingsFaults);

    /// <summary>
    /// The map holds the left part of a dirty rectangle already. The bar above the map gets all of it. With the switch
    /// on it gets only what the map did not hold, as in the original.
    /// </summary>
    [InstalledFact]
    public void TheBarGetsAllOfARectangleThatTheMapHasInPart()
    {
        foreach (bool emulate in (bool[])[false, true])
        {
            using EmulatedOriginalBugs emulation = new(isOn: emulate);
            BootWorld(734, 372, body: form =>
            {
                WindowManager manager = form.UI.General.Manager;
                Window map = form.UI.MapWindow.MainWindow, bar = form.UI.TaskBar.TaskWindow;
                TitleSceneSizeTests.Step(form);
                manager.ClearBlitList();
                manager.ClearDrawList();
                Rect dirty = new(251, map.WinTop + map.WinHeight - 20, 490, bar.WinTop + 30);
                _ = map.AddDrawRectangle(dirty with { Right = 400 }, sender: map);
                _ = manager.InvalidateRectangle(index: 0, rectangle: dirty, sender: null);
                Assert.Equal((1, emulate ? 401 : 251), actual: (bar.BlitCount, bar.BlitList[0].Rectangle.Left));
            });
        }
    }

    private static List<string> SettingsFaults(MainForm form)
    {
        List<string> faults = [];
        GamePlayDialog dialog = form.UI.GamePlayDialog;
        for (int opening = 1; opening <= 2; opening++)
        {
            OpenFromMenu(form, menuName: "SettingsMenu", item: SettingsMenuGameplay);
            Assert.True(dialog.Window.Visible);
            WholeRedrawCheck.NoteFaults(form, place: $"settings-opening{opening}", faults);
            dialog.LanguageComboBox.Selected = opening;
            dialog.OKBtnClick();
            Assert.True(form.UI.MessageDialog.Window.Visible);
            TitleSceneSizeTests.Step(form);
            WholeRedrawCheck.NoteFaults(form, place: $"message-opening{opening}", faults);
            form.UI.MessageDialog.Window.Visible = false;
            TitleSceneSizeTests.Step(form);
            WholeRedrawCheck.NoteFaults(form, place: $"closed{opening}", faults);
        }

        return faults;
    }

    /// <summary>
    /// The start menu closes and the window opens in one frame, as after a press in a menu. Then the window closes and
    /// the message opens in one frame, as after a press on OK.
    /// </summary>
    [InstalledFact]
    public void WhatAWindowStandsOverIsCompleteAtItsFirstOpening()
        => BootEachImage(form =>
        {
            List<string> faults = [];
            WindowManager manager = form.UI.General.Manager;
            Menu startMenu = (Menu)form.UI.PopupWindows.FindComponent("StartMenu")!;
            Window message = form.UI.MessageDialog.Window;
            Dictionary<string, Action> openers = Openers(form);
            List<string> notOpened = [];
            foreach (Window window in manager.Children.OfType<Window>().Where(window => !window.Visible && window != message).ToArray())
            {
                string place = window.Owner!.GetType().Name;
                if (s_notInTheLoop.Contains(place))
                {
                    continue;
                }

                startMenu.Visible = true;
                TitleSceneSizeTests.Step(form);
                startMenu.Visible = false;
                if (openers.TryGetValue(place, out Action? open))
                {
                    open();
                }
                else
                {
                    window.Visible = true;
                }

                TitleSceneSizeTests.Step(form);
                if (!window.Visible)
                {
                    notOpened.Add(place);
                }

                WholeRedrawCheck.NoteFaults(form, place, faults, moving: s_moving.Contains(place) ? window : null);
                window.Visible = false;
                message.Visible = true;
                TitleSceneSizeTests.Step(form);
                WholeRedrawCheck.NoteFaults(form, place: $"{place}-message", faults);
                message.Visible = false;
                TitleSceneSizeTests.Step(form);
                WholeRedrawCheck.NoteFaults(form, place: $"{place}-closed", faults);
            }

            Assert.Empty(notOpened);
            SmallBattleWindowTests.Fight(form, partyCount: 2);
            WholeRedrawCheck.NoteFaults(form, place: nameof(FastBattleWindow), faults, moving: form.UI.FastBattleWindow.MainWindow);
            return faults;
        });

    // The intro closes by itself, and the two windows of a campaign open over the campaign map, where no bar and no
    // panel is. The battle comes after the other windows.
    private static readonly ImmutableHashSet<string> s_notInTheLoop =
    [
        nameof(FastBattleWindow), nameof(IntroScene), nameof(CampaignSettingsDialog), nameof(CampaignTransferDialog),
    ];

    // These have a picture that moves, so what they show is not compared.
    private static readonly ImmutableHashSet<string> s_moving = [nameof(CityScreen), nameof(ProductionScreen), nameof(FastBattleWindow)];

    // The windows that the game opens with an event, a unit or a place. The others show what they start with.
    internal static Dictionary<string, Action> Openers(MainForm form)
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        Player player = map.Players[map.SeatedPlayer];
        Hero leader = player.Leader!;
        Army army = (Army)leader.Owner!;
        int[] unitIds = [.. Enumerable.Range(0, count: army.Units.Count).Select(index => army.Units[index].UnitId)];
        City city = player.Structures.OfType<City>().First();
        return new()
        {
            [nameof(ArmyInfoDialog)] = () => ArmyInfoDialog.ShowArmyInfo(ui.ArmyInfoDialog, eventLog: ArmyInfo(), done: static _ => { }),
            [nameof(HeroInfoDialog)] = () => HeroInfoDialog.ShowHeroInfo(ui.HeroInfoDialog, eventLog: ArmyInfo(), done: static _ => { }),
            [nameof(HeroJoinDialog)] = () => HeroJoinDialog.ShowHeroJoin(ui.HeroJoinDialog, eventLog: Joining(new HeroJoinEventLog(null, holder: ui.Engine) { Player = map.SeatedPlayer, FirstUnitId = unitIds[0] }), done: static _ => { }),
            [nameof(PartyJoinDialog)] = () => PartyJoinDialog.ShowPartyJoin(ui.PartyJoinDialog, eventLog: Joining(new NegotiateRequestEventLog(null, holder: ui.Engine) { Player = map.SeatedPlayer, FirstUnitId = unitIds[0] }), done: static _ => { }),
            [nameof(HeroUpgradeDialog)] = () => SmallSetupWindowTests.OpenLevelUp(form),
            [nameof(CombatChoice)] = () => CombatChoice.ShowCombatType(ui.CombatChoice, eventLog: new(null, holder: ui.Engine) { AttackerPlayer = map.SeatedPlayer, Location = army.Location }, done: static _ => { }),
            [nameof(ArenaDialog)] = ShowArena,
            [nameof(UnitSelectionDialog)] = SelectUnit,
            [nameof(CastUnitSpellDialog)] = CastSpell,
            [nameof(NewTurnDialog)] = () => ui.NewTurnDialog.ShowNewTurn(new NewTurnEventLog(null, holder: map) { TurnPlayer = map.SeatedPlayer!.Value, Mode = NewTurnEventLogMode.Dialog, DialogStyle = NewTurnEventLogDialogStyles.Closeable, Text = "Turn" }, done: null),
            [nameof(WizardsTowerDialog)] = () => WizardsTowerDialog.ShowTower(ui.WizardsTowerDialog, eventLog: new(null, holder: map) { Tower = new WizardsTower(null) { Holder = map } }, done: static _ => { }),
            [nameof(CosmagicSurgeryDialog)] = () => ui.CosmagicSurgeryDialog.Execute(new CosmagicSurgerySpellCaster(null) { Holder = ui.Engine, CasterUnit = leader, CasterSpellId = SpellId.CosmagicSurgery, Target = leader }),
            [nameof(ProductionScreen)] = ShowShipyard,
            [nameof(CityScreen)] = () => ui.CityScreen.ShowCity(city),
            [nameof(RelationWindow)] = () => ui.RelationWindow.ShowRelations(map.SeatedPlayer),
            [nameof(UnitWindow)] = () =>
            {
                ui.General.SelectedUnit = leader;
                ui.UnitWindow.ShowUnit();
            },
            [nameof(ControlWindow)] = () => map.Selection.SelectLocationHexSprite(army.FindArmyHexSprite()!),
            [nameof(InfoWindow)] = () => map.Selection.SelectLocationHexSprite(city),
        };

        ArmyInfoEventLog ArmyInfo()
        {
            ArmyInfoEventLog log = new(null, holder: ui.Engine);
            log.ArmyView.Setup(army, units: TroopSelection.All(army));
            log.SelectCopies(TroopSelection.Of(log.ArmyView.Units, selected: [log.ArmyView.Units[0]]));
            return log;
        }

        TLog Joining<TLog>(TLog log) where TLog : JoinEventLog
        {
            log.SelectUnits(unitIds);
            log.UnitIds.AddRange(unitIds);
            return log;
        }

        void ShowArena()
        {
            Arena arena = new(null) { Holder = ui.Engine };
            arena.SetOwnerWithoutNotify(map.MapContainer.GetField(army.Location.X, army.Location.Y, army.Location.MapLevel));
            EnterArenaEventLog log = new(null, holder: ui.Engine) { Arena = arena };
            log.UnitIds.AddRange(unitIds);
            log.TrainableUnits = TroopSelection.Of(army.Units, selected: [army.Units[0]]);
            ArenaDialog.ShowArena(ui.ArenaDialog, eventLog: log, done: static _ => { });
        }

        void ShowShipyard()
        {
            Shipyard shipyard = SmallPlaceScreenTests.Structures<Shipyard>(map).First();
            shipyard.Player = map.SeatedPlayer;
            ui.ProductionScreen.ShowPlace(shipyard);
        }

        void SelectUnit()
        {
            HealingUnitSelector selector = new(ui.Engine);
            selector.Setup(army.Units[0], units: army.Units);
            ui.UnitSelectionDialog.Execute(new UnitSelectionActivation(null) { Holder = ui.Engine, Unit = army.Units[0], UnitSelector = selector });
        }

        void CastSpell()
        {
            UnitSpellCaster caster = new(null) { Holder = ui.Engine, CasterUnit = army.Units[0], CasterSpellId = SpellId.Bless, ValidUnits = TroopSelection.Of(army.Units, selected: [army.Units[0]]) };
            _ = caster.TargetUnits.AddUnit(army.Units[0]);
            MapEvents.ShowUnitSpellCaster(ui.CastUnitSpellDialog, caster: caster);
        }
    }

    // The player opens the start menu, rests on an item of it and presses an item of the submenu.
    private static void OpenFromMenu(MainForm form, string menuName, int item)
    {
        MenuBar bar = form.UI.TaskBar.WorldStartMenuBar;
        Press(form, bar.AbsoluteLeft + (bar.WinWidth / 2), bar.AbsoluteTop + (bar.WinHeight / 2));
        Menu startMenu = (Menu)form.UI.PopupWindows.FindComponent("StartMenu")!;
        Assert.True(startMenu.Visible);
        Menu subMenu = (Menu)form.UI.PopupWindows.FindComponent(menuName)!;
        (int x, int y) = ItemPlace(startMenu, item: subMenu.OwnerItem);
        form.MouseMove(shift: default, x, y);
        for (int i = 0; i < SubMenuFrames; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        Assert.True(subMenu.Visible);
        (x, y) = ItemPlace(subMenu, item);
        form.MouseMove(shift: default, x, y);
        TitleSceneSizeTests.Step(form);
        Press(form, x, y);
    }

    private static (int X, int Y) ItemPlace(Menu menu, int item)
        => (menu.WinLeft + (menu.WinWidth / 2), menu.WinTop + menu.FrameTop + (menu.ItemHeight * item) + (menu.ItemHeight / 2));

    private static void Press(MainForm form, int x, int y)
    {
        form.MouseDown(MouseButton.Left, shift: default, x, y);
        form.MouseUp(MouseButton.Left, shift: default, x, y);
        TitleSceneSizeTests.Step(form);
    }

    // Each image is a new start of the game, because a window opens for the first time only once in a run.
    private static void BootEachImage(Func<MainForm, List<string>> body)
    {
        List<string> faults = [];
        foreach ((int width, int height) in s_images)
        {
            BootWorld(width, height, body: form => faults.AddRange(body(form).Select(fault => $"{width}x{height} {fault}")));
        }

        Assert.True(faults.Count == 0, userMessage: string.Join('\n', values: faults));
    }

    private static void BootWorld(int width, int height, Action<MainForm> body)
        => WindowLayoutCheck.Boot(width, height, loadSave: true, body: (form, _) =>
        {
            for (int i = 0; i < WorldFrameLimit && form.UI.Engine.StrategicMapOrNull is null; i++)
            {
                TitleSceneSizeTests.Step(form);
            }

            form.UI.Engine.Hooks.SuppressAI = true;
            form.UI.NewTurnDialog.Window.Visible = false;
            TitleSceneSizeTests.Step(form);
            body(form);
        });
}
