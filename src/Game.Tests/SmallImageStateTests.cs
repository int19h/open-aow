using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 778. States that a player meets on an image lower than 480 rows and that the tests of the windows do not
/// open: a game over a network, a game by e-mail, a hero with no ability and one with every ability, a unit window
/// without items on the ground, and the longest names of the game data with English and with German texts.
/// </summary>
public sealed class SmallImageStateTests(ITestOutputHelper output)
{
    private const int HostId = 1;
    private const int GuestId = 2;

    [InstalledManifestTheory]
    [InlineData(GameSettings.Language.English)]
    [InlineData(GameSettings.Language.German)]
    public void AHostOfANetworkGameReachesEveryOption(GameSettings.Language language)
        => WindowLayoutCheck.Boot(640, 480, body: (form, _) =>
        {
            ScenarioSetup setup = OpenSetup(form, connection: PlayerConnectionType.Network, remoteId: HostId);
            Assert.True(setup.TacticalCombatComboBox.Visible && setup.PreferredRaceComboBox.Visible && setup.AlwaysViewTacticalCombatCheckBox.Visible);
            CheckSetup(form, setup, pictureName: $"player-setup-network{Suffix(language)}", check: () =>
            {
                foreach (ComboBox box in (ReadOnlySpan<ComboBox>)[setup.TacticalCombatComboBox, setup.PreferredRaceComboBox])
                {
                    int fieldTop = box.WinTop;
                    SmallWindowTests.Tap(form, control: box);
                    Assert.True(box.WinTop < fieldTop);
                    WindowLayoutCheck.Draw(form, pictureName: $"player-setup-network-{box.Name}");
                    // The second row of the list.
                    SmallWindowTests.Click(form, box.AbsoluteLeft + 20, box.AbsoluteTop + box.BorderHeight + (box.ItemHeight * 3 / 2));
                    Assert.Equal((fieldTop, 1), (box.WinTop, box.Selected));
                }

                bool isAlwaysShown = setup.SetupControl.Settings.AlwaysViewTacticalBattle;
                SmallWindowTests.Tap(form, control: setup.AlwaysViewTacticalCombatCheckBox);
                Assert.Equal(!isAlwaysShown, actual: setup.SetupControl.Settings.AlwaysViewTacticalBattle);
            });
        }, language: language);

    [InstalledFact]
    public void AGuestOfANetworkGameChoosesOnlyThePreferredSide()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            ScenarioSetup setup = OpenSetup(form, connection: PlayerConnectionType.Network, remoteId: HostId);
            setup.SetupControl.Settings.HostRemoteId = GuestId;
            ScenarioSetup.UpdateScenarioSetup(setup);
            CheckSetup(form, setup, pictureName: "player-setup-guest", check: () =>
            {
                TacticalCombatAvailability availability = setup.SetupControl.Settings.TacticalBattleAvailability;
                int fieldTop = setup.TacticalCombatComboBox.WinTop;
                SmallWindowTests.Tap(form, control: setup.TacticalCombatComboBox);
                SmallWindowTests.Tap(form, control: setup.AlwaysViewTacticalCombatCheckBox);
                Assert.Equal((fieldTop, availability), (setup.TacticalCombatComboBox.WinTop, setup.SetupControl.Settings.TacticalBattleAvailability));
                fieldTop = setup.PreferredRaceComboBox.WinTop;
                SmallWindowTests.Tap(form, control: setup.PreferredRaceComboBox);
                Assert.True(setup.PreferredRaceComboBox.WinTop < fieldTop);
                SmallWindowTests.Click(form, setup.PreferredRaceComboBox.AbsoluteLeft + 20, setup.PreferredRaceComboBox.AbsoluteTop + setup.PreferredRaceComboBox.WinHeight - 8);
            });
            Assert.True(setup.TacticalCombatComboBox.CaptureInput && setup.AlwaysViewTacticalCombatCheckBox.CaptureInput);
        });

    [InstalledFact]
    public void AGameByEmailHasTheOptionsOfALocalOne()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            ScenarioSetup setup = OpenSetup(form, connection: PlayerConnectionType.Email, remoteId: 0);
            Assert.False(setup.TacticalCombatComboBox.Visible || setup.PreferredRaceComboBox.Visible);
            CheckSetup(form, setup, pictureName: "player-setup-email", check: static () => { });
        });

    [InstalledFact]
    public void TheLevelUpWindowTakesAHeroWithNoAbilityAndOneWithEveryAbility()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            (Troop _, Hero hero, Hero _) = SmallUnitWindowTests.Subjects(map);
            Assert.Equal(1, hero.Level);
            HeroUpgradeDialog dialog = SmallSetupWindowTests.OpenLevelUp(form, hero: hero);
            // The race gives every hero some abilities, so the test takes them out of the open window.
            foreach (AbilityId ability in dialog.EditedHero.OwnAbilities.Select(static ability => ability.AbilityId).ToArray())
            {
                dialog.EditedHero.RemoveOwnAbility(ability);
            }

            dialog.RefreshAbilities();
            Assert.Equal([], dialog.SelectedAbilitiesList.Items);
            CheckLevelUp(form, dialog, pictureName: "level-up-no-ability");
            dialog.Window.Visible = false;

            // No game gives one hero every ability. The points are far below zero then, which does not matter here.
            AbilityControl control = map.Engine.GamePack.AbilityControl;
            foreach (Ability ability in Enumerable.Range(1, count: control.Count - 1).Select(index => control[AbilityId.FromInt32(index)]).OfType<Ability>().Where(static ability => ability.SelectionTypes.Contains(AbilitySelectionTypes.HeroUpgrade)))
            {
                while (ability.CanExpand(hero) && hero.ExpandAbility(ability.AbilityId))
                {
                }
            }

            dialog = SmallSetupWindowTests.OpenLevelUp(form, hero: hero);
            Assert.Equal([], dialog.AvailableAbilitiesList.Items);
            Assert.True(dialog.SelectedAbilitiesList.Items.Count >= 20);
            CheckLevelUp(form, dialog, pictureName: "level-up-every-ability");
        });

    [InstalledManifestTheory]
    [InlineData(GameSettings.Language.English)]
    [InlineData(GameSettings.Language.German)]
    public void TheLongestNamesFitInTheWindowsOfAGame(GameSettings.Language language)
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, language: language, body: (form, _) =>
        {
            string suffix = Suffix(language);
            StrategicMap map = SmallRelationWindowTests.Meet(form, leaderCount: 12);
            GamePack pack = map.Engine.GamePack;
            string heroName = Longest(Enumerable.Range(0, count: pack.HeroLibraries.Count).SelectMany(index => pack.HeroLibraries[index]).Select(static hero => hero.HeroName)
                .Concat(pack.HeroLibraries.SystemLibrary.Select(static hero => hero.HeroName))
                .Concat(Enumerable.Range(0, count: map.HeroControl.Count).Select(index => map.HeroControl[index].HeroName)));
            foreach (PlayerId player in map.Players.GameIds)
            {
                map.Players[player].Leader?.HeroName = heroName;
            }

            City[] cities = [.. SmallPlaceScreenTests.Structures<City>(map)];
            City city = cities.OrderByDescending(static city => city.Name.Length).First();
            (Troop _, Hero hero, Hero _) = SmallUnitWindowTests.Subjects(map);
            hero.HeroName = heroName;
            string unitName = LongestUnitName(pack);
            Unit unit = OneArmyPerHex682Tests.NewUnit(map, name: unitName);
            unit.Player = map.SeatedPlayer!.Value;
            Assert.True(((Army)hero.Owner!).AddUnit(unit));
            output.WriteLine($"{language}: hero {heroName}, unit {unitName}, city {city.Name}");

            RelationWindow relations = form.UI.RelationWindow;
            relations.ShowRelations(map.SeatedPlayer);
            SmallWindowTests.Tap(form, control: relations.Player2CheckBox);
            CheckState(form, window: relations.MainWindow, pictureName: $"names-relations-leader{suffix}");
            SmallWindowTests.Tap(form, control: relations.Race3CheckBox);
            CheckState(form, window: relations.MainWindow, pictureName: $"names-relations-race{suffix}");
            relations.MainWindow.Visible = false;

            UnitWindow units = form.UI.UnitWindow;
            foreach ((Troop troop, string name) in new (Troop, string)[] { (unit, "unit"), (hero, "hero") })
            {
                foreach (UnitWindow.UnitTab tab in Enum.GetValues<UnitWindow.UnitTab>())
                {
                    if (troop is Unit && tab == UnitWindow.UnitTab.Items)
                    {
                        continue;
                    }

                    CheckState(form, window: units.MainWindow, pictureName: $"names-{name}-{tab}{suffix}", open: () =>
                    {
                        form.UI.General.SelectedUnit = troop;
                        units.ShowUnit();
                        units.SelectTab(tab);
                    });
                }
            }

            units.MainWindow.Visible = false;
            city.SetPlayer(map.SeatedPlayer);
            form.UI.CityScreen.ShowCity(city);
            CheckState(form, window: form.UI.CityScreen.Window, pictureName: $"names-city{suffix}");
            SmallWindowTests.Tap(form, control: form.UI.CityScreen.CityButton1);
            CheckState(form, window: form.UI.CityScreen.Window, pictureName: $"names-city-orders{suffix}");
            SmallWindowTests.Tap(form, control: form.UI.CityScreen.Action4CheckBox);
            CheckState(form, window: form.UI.CityScreen.Window, pictureName: $"names-city-migrate{suffix}");
            form.UI.CityScreen.Window.Visible = false;

            CityRebelDialog.ShowRebellion(form.UI.CityRebelDialog, eventValue: new CityRebellionEventLog(null, holder: map.Engine) { CityName = city.Name, Location = city.Location }, done: static _ => { });
            CheckState(form, window: form.UI.CityRebelDialog.RebelWindow, pictureName: $"names-rebellion{suffix}");
            form.UI.CityRebelDialog.RebelWindow.Visible = false;

            HeroJoinEventLog join = new(null, holder: map.Engine) { Player = map.SeatedPlayer, FirstUnitId = hero.UnitId };
            join.SelectUnits([hero.UnitId, unit.UnitId]);
            join.UnitIds.AddRange([hero.UnitId, unit.UnitId]);
            HeroJoinDialog.ShowHeroJoin(form.UI.HeroJoinDialog, eventValue: join, done: static _ => { });
            CheckState(form, window: form.UI.HeroJoinDialog.Window, pictureName: $"names-hero-join{suffix}");
            form.UI.HeroJoinDialog.Window.Visible = false;

            HeroUpgradeDialog levelUp = SmallSetupWindowTests.OpenLevelUp(form);
            CheckState(form, window: levelUp.Window, pictureName: $"names-level-up{suffix}");
            levelUp.Window.Visible = false;

            Player seatedPlayer = map.Players[map.SeatedPlayer];
            typeof(Player).GetProperty(nameof(Player.GameOverStatus))!.SetValue(seatedPlayer, value: GameOverStatus.Lost);
            PyreScreen end = form.UI.PyreScreen;
            end.ShowGameOver(new GameOverEventLog(null, holder: map.Engine) { Player = map.SeatedPlayer!.Value }, done: null);
            CheckState(form, window: form.UI.TitleWindow.MainWindow, pictureName: $"names-defeat{suffix}");
            SmallWindowTests.Tap(form, control: end.DeadPanel);
            Assert.True(form.UI.ResultsWindow.ResultsPanel.Visible);
            CheckState(form, window: form.UI.TitleWindow.MainWindow, pictureName: $"names-results{suffix}");
        });

    [InstalledManifestTheory]
    [InlineData(GameSettings.Language.English)]
    [InlineData(GameSettings.Language.German)]
    public void TheTextsOfABattleFit(GameSettings.Language language)
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, language: language, body: (form, _) =>
        {
            GamePack pack = SmallWindowTests.Map(form).Engine.GamePack;
            SmallBattleWindowTests.Fight(form, partyCount: 7, unitName: LongestUnitName(pack));
            FastBattleWindow battle = form.UI.FastBattleWindow;
            battle.PauseBtnClick();
            CheckState(form, window: battle.MainWindow, pictureName: $"names-battle{Suffix(language)}");
            battle.FinalViewClick();
            battle.PlayBtnClick();
            for (int i = 0; i < 60; i++)
            {
                TitleSceneSizeTests.Step(form);
            }

            CheckState(form, window: battle.MainWindow, pictureName: $"names-battle-end{Suffix(language)}");
        });

    private sealed class SilentTransport : ISetupTransport
    {
        public void SendMap(ReadOnlyMemory<byte> image, PlayerId recipient)
        {
        }

        public bool SendData(ReadOnlyMemory<byte> data, PlayerId recipient) => true;
    }

    // Opens the player setup of a scenario the way the page of the game types does.
    private static ScenarioSetup OpenSetup(MainForm form, PlayerConnectionType connection, int remoteId)
    {
        MultiWindow types = SmallWindowTests.OpenGameType(form);
        types.MultiPanel.Visible = false;
        // No platform has the network yet, and its transport throws. This one drops what the host sends, which is enough
        // for the look of the page.
        SetupEvents events = form.UI.SetupEvents;
        SetupControl control = new(events, host: events, transport: new SilentTransport());
        events.SetupControl = control;
        control.SettingChanged += _ => ScenarioSetup.UpdateScenarioSetup(form.UI.ScenarioSetup);
        _ = control.BeginHosting("Host", mode: connection, remoteId: remoteId);
        form.UI.ScenarioSetup.Execute(control);
        for (int i = 0; i < 5; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        FileDialogWindow files = form.UI.FileDialogWindow;
        SmallWindowTests.Click(form, files.FileList.AbsoluteLeft + 20, files.FileList.AbsoluteTop + (files.FileList.ItemHeight * 3 / 2));
        SmallWindowTests.Tap(form, control: files.OpenButton);
        Assert.True(form.UI.ScenarioSetup.ScenarioSetupPanel.Visible);
        return form.UI.ScenarioSetup;
    }

    private static void CheckSetup(MainForm form, ScenarioSetup setup, string pictureName, Action check)
    {
        Window window = form.UI.TitleWindow.MainWindow;
        WindowLayoutCheck.Draw(form, pictureName: pictureName);
        string[] fullFaults = Names(form, window);
        string[] full = SortedLayout(setup.ScenarioSetupPanel);
        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            WindowLayoutCheck.Resize(form, width, height);
            WindowLayoutCheck.Draw(form, pictureName: pictureName);
            Assert.Equal([], WindowLayoutCheck.Faults(form, window).Where(fault => !fullFaults.Contains(NameOf(fault))));
        }

        WindowLayoutCheck.Resize(form, 640, 480);
        TitleSceneSizeTests.Step(form);
        WindowLayoutCheck.AssertSameLayout(full, actual: SortedLayout(setup.ScenarioSetupPanel));
        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            WindowLayoutCheck.Resize(form, width, height);
            check();
        }

        WindowLayoutCheck.Resize(form, 640, 480);
    }

    // The lists take a tap with nothing in them, and they scroll to their last row.
    private static void CheckLevelUp(MainForm form, HeroUpgradeDialog dialog, string pictureName)
    {
        CheckState(form, window: dialog.Window, pictureName: pictureName);
        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            WindowLayoutCheck.Resize(form, width, height);
            foreach ((ListBox list, VerticalScrollBar bar) in new[] { (dialog.SelectedAbilitiesList, dialog.SelectedAbilitiesScrollBar), (dialog.AvailableAbilitiesList, dialog.AvailableAbilitiesScrollBar) })
            {
                SmallWindowTests.Tap(form, control: list);
                // The last tap on the lower arrow moves nothing.
                int position;
                do
                {
                    position = list.FirstShownItem;
                    SmallWindowTests.Click(form, bar.AbsoluteLeft + (bar.WinWidth / 2), bar.AbsoluteTop + bar.WinHeight - 5);
                }
                while (bar.Visible && list.FirstShownItem > position);
                Assert.Equal(Math.Max(0, val2: list.Items.Count - list.VisibleRows), list.FirstShownItem);
            }

            WindowLayoutCheck.Draw(form, pictureName: $"{pictureName}-last-row");
            SmallWindowTests.Tap(form, control: (UIComponent)dialog.FindComponent("RemoveBtn")!);
            SmallWindowTests.Tap(form, control: (UIComponent)dialog.FindComponent("AddAbilityBtn")!);
            Assert.True(dialog.Window.Visible);
        }

        WindowLayoutCheck.Resize(form, 640, 480);
    }

    private static string Suffix(GameSettings.Language language) => language == GameSettings.Language.German ? "-german" : "";

    private static string LongestUnitName(GamePack pack)
        => Longest(Enumerable.Range(0, count: pack.UnitResources.Count).Select(index => pack.UnitResources.GetUnitResourceOrNull(index)?.GetUnitName()));

    private static string Longest(IEnumerable<string?> names) => names.OfType<string>().MaxBy(static name => name.Length)!;

    private static string[] SortedLayout(BaseWindow window)
        => [.. WindowLayoutCheck.Layout(window).Order(comparer: StringComparer.Ordinal)];

    // A control that is on the full image and takes a press there is on the small one and takes a press too.
    private static void CheckState(MainForm form, Window window, string pictureName, Action? open = null)
    {
        WindowLayoutCheck.Resize(form, 640, 480);
        open?.Invoke();
        WindowLayoutCheck.Draw(form, pictureName: pictureName);
        string[] full = Names(form, window);
        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            WindowLayoutCheck.Resize(form, width, height);
            open?.Invoke();
            WindowLayoutCheck.Draw(form, pictureName: pictureName);
            Assert.Equal(height == 320 ? KnownAtTheLowestHeight(pictureName) : [], Names(form, window).Except(full));
        }

        WindowLayoutCheck.Resize(form, 640, 480);
        open?.Invoke();
        TitleSceneSizeTests.Step(form);
    }

    // The ornament in front of the picture of a city ends behind the panel below the picture on the lowest image. The
    // text about the spheres of a hero lies below the spheres on the empty rows of their panel there.
    private static string[] KnownAtTheLowestHeight(string pictureName) => pictureName.Replace("-german", newValue: "", comparisonType: StringComparison.Ordinal) switch
    {
        "names-city-orders" or "names-city-migrate" => ["CityScreen/Dlg/Oval"],
        "names-hero-Details" => ["UnitWindow/UnitWin/DetailsPanel/T2Leader/SphereLbl"],
        _ => [],
    };

    private static string[] Names(MainForm form, Window window)
        => [.. WindowLayoutCheck.Faults(form, window).Select(NameOf)];

    private static string NameOf(string fault) => fault[..fault.IndexOf(' ', comparisonType: StringComparison.Ordinal)];
}
