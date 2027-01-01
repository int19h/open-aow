using System.Buffers.Binary;
using System.Collections.Immutable;
using Aow.Game.Combat;
using Aow.Game.Draw;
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
public sealed class FirstOpening799Tests
{
    // The start menu opens a submenu when the mouse rested on its item for five updates.
    private const int SubMenuFrames = 12;
    private const int WorldFrameLimit = 60;
    private const int SettingsMenuGameplay = 2;

    private static readonly ImmutableArray<(int Width, int Height)> s_images = [(720, 360), (734, 372), (640, 480)];

    [InstalledFact]
    public void TheTaskBarIsCompleteUnderTheGameSettingsAndTheirMessage()
        => BootEachImage(form =>
        {
            List<string> faults = [];
            GamePlayDialog dialog = form.UI.GamePlayDialog;
            for (int opening = 1; opening <= 2; opening++)
            {
                OpenFromMenu(form, menuName: "SettingsMenu", item: SettingsMenuGameplay);
                Assert.True(dialog.Window.Visible);
                NoteFaults(form, place: $"settings-opening{opening}", faults);
                dialog.LanguageComboBox.Selected = opening;
                dialog.OKBtnClick();
                Assert.True(form.UI.MessageDialog.Window.Visible);
                TitleSceneSizeTests.Step(form);
                NoteFaults(form, place: $"message-opening{opening}", faults);
                form.UI.MessageDialog.Window.Visible = false;
                TitleSceneSizeTests.Step(form);
                NoteFaults(form, place: $"closed{opening}", faults);
            }

            return faults;
        });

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
                if (s_neverOpen.Contains(place))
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

                NoteFaults(form, place, faults);
                window.Visible = false;
                message.Visible = true;
                TitleSceneSizeTests.Step(form);
                NoteFaults(form, place: $"{place}-message", faults);
                message.Visible = false;
                TitleSceneSizeTests.Step(form);
                NoteFaults(form, place: $"{place}-closed", faults);
            }

            Assert.Empty(notOpened);
            return faults;
        });

    // These need a battle, a campaign, a spell or a building that the save does not have, or they close by themselves.
    private static readonly ImmutableHashSet<string> s_neverOpen =
    [
        nameof(FastBattleWindow), nameof(IntroScene), nameof(CampaignSettingsDialog), nameof(CampaignTransferDialog),
        nameof(CosmagicSurgeryDialog), nameof(WizardsTowerDialog), nameof(ProductionScreen), nameof(NewTurnDialog),
    ];

    // The windows that the game opens with an event, a unit or a place. The others show what they start with.
    private static Dictionary<string, Action> Openers(MainForm form)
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

    // The bar and the side panels have no picture that moves, except for the flag of the current player.
    private static void NoteFaults(MainForm form, string place, List<string> faults)
    {
        WindowManager manager = form.UI.General.Manager;
        WindowLayoutCheck.Draw(form, pictureName: $"first-{place}");
        ushort[] shown = Pixels(form);
        manager.IsDrawn = false;
        WindowLayoutCheck.Draw(form, pictureName: $"first-{place}-whole");
        ushort[] whole = Pixels(form);
        Rect flags = AreaOf(form.UI.TaskBar.PlayerIndicatorFrame);
        Window[] still = [form.UI.TaskBar.TaskWindow, form.UI.ScannerWindow.MainWindow, form.UI.ControlWindow.MainWindow, form.UI.InfoWindow.MainWindow, form.UI.PlayerInfoWindow.MainWindow];
        foreach (Window window in still.Where(static window => window.Visible))
        {
            Rect area = AreaOf(window);
            (int Count, int Left, int Top, int Right, int Bottom) difference = (0, int.MaxValue, int.MaxValue, -1, -1);
            for (int y = Math.Max(0, val2: area.Top); y < Math.Min(manager.WinHeight, val2: area.Bottom); y++)
            {
                for (int x = Math.Max(0, val2: area.Left); x < Math.Min(manager.WinWidth, val2: area.Right); x++)
                {
                    bool isFlag = x >= flags.Left && x < flags.Right && y >= flags.Top && y < flags.Bottom;
                    if (!isFlag && shown[(y * manager.WinWidth) + x] != whole[(y * manager.WinWidth) + x])
                    {
                        difference = (difference.Count + 1, Math.Min(difference.Left, val2: x), Math.Min(difference.Top, val2: y), Math.Max(difference.Right, val2: x), Math.Max(difference.Bottom, val2: y));
                    }
                }
            }

            if (difference.Count > 0)
            {
                faults.Add($"{place}: {difference.Count} pixels of {window.Name} are wrong, at {difference.Left},{difference.Top} to {difference.Right},{difference.Bottom}, first {shown[(difference.Top * manager.WinWidth) + difference.Left]:x4} and not {whole[(difference.Top * manager.WinWidth) + difference.Left]:x4}");
            }
        }
    }

    private static Rect AreaOf(UIComponent control)
        => new(control.AbsoluteLeft, control.AbsoluteTop, control.AbsoluteLeft + control.WinWidth, control.AbsoluteTop + control.WinHeight);

    private static ushort[] Pixels(MainForm form)
    {
        Surface back = form.Display.ActiveDisplayController!.GetSurface(1)!;
        SurfaceLock surfaceLock = back.Lock();
        Assert.True(surfaceLock.IsReady);
        LockedSurface surface = surfaceLock.Surface;
        ushort[] pixels = new ushort[surface.Width * surface.Height];
        for (int y = 0; y < surface.Height; y++)
        {
            for (int x = 0; x < surface.Width; x++)
            {
                pixels[(y * surface.Width) + x] = BinaryPrimitives.ReadUInt16LittleEndian(surface.Data.AsSpan(surface.DataIndex + (y * surface.Pitch) + (x * 2)));
            }
        }

        _ = back.Unlock();
        return pixels;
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
