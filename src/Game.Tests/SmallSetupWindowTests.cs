using System.Collections.Immutable;
using Aow.Game.Events;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Graphics;
using Aow.Platform;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 778. The title, the player setup, the leader setup and the level-up window on an image lower than 480 rows,
/// and the selection of a value with a finger.
/// </summary>
public sealed class SmallSetupWindowTests
{
    private static readonly ImmutableArray<string> s_statistics = ["Att", "Def", "Dam", "Res", "Hit", "Mov"];

    [InstalledFact]
    public void ThePlayerSetupKeepsItsButtonsAndHidesTheChat()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            SmallWindowTests.OpenFiles(form);
            FileDialogWindow files = form.UI.FileDialogWindow;
            Click(form, files.FileList.AbsoluteLeft + 20, files.FileList.AbsoluteTop + (files.FileList.ItemHeight * 3 / 2));
            Tap(form, control: files.OpenButton);
            Panel page = form.UI.ScenarioSetup.ScenarioSetupPanel;
            Assert.True(page.Visible);
            UIComponent chat = Find(page, name: "ChatPnl");
            CheckAllSizes(form, window: form.UI.TitleWindow.MainWindow, page: page, pictureName: "player-setup", check: height =>
            {
                Assert.Equal(height, page.WinHeight);
                Assert.False(chat.Visible);
                UIComponent settings = Find(page, name: "SettingsPnl");
                Assert.Equal((40, height - 50), (settings.WinTop, settings.WinHeight));
            });
            Assert.True(chat.Visible);
        });

    [InstalledFact]
    public void TheStepsOfTheLeaderSetupFitAndEachOpposingPairStandsInOneColumn()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            LeaderSetupWindow dialog = OpenLeader(form);
            Panel page = dialog.LeaderPanel;
            UIComponent portrait = dialog.LeaderMainPanel;
            CheckAllSizes(form, window: form.UI.TitleWindow.MainWindow, page: page, pictureName: "leader-1", check: height => CheckLeaderStep(dialog, imageHeight: height));

            Tap(form, control: dialog.NextButton);
            CheckAllSizes(form, window: form.UI.TitleWindow.MainWindow, page: page, pictureName: "leader-2", check: height =>
            {
                CheckLeaderStep(dialog, imageHeight: height);
                Assert.False(portrait.Visible);
                Assert.Equal(height - 100 - 64 - 38, dialog.SelectedAbilitiesList.WinHeight);
                Assert.Equal(dialog.SelectedAbilitiesList.WinHeight, dialog.AvailableAbilitiesList.WinHeight);
            });
            Assert.True(portrait.Visible);

            // The pane with the portrait comes back with the next step too.
            WindowLayoutCheck.Resize(form, 734, 372);
            Assert.False(portrait.Visible);
            Tap(form, control: dialog.NextButton);
            Assert.True(portrait.Visible);
            Tap(form, control: dialog.PreviousButton);
            Assert.False(portrait.Visible);
            Tap(form, control: dialog.NextButton);
            WindowLayoutCheck.Resize(form, 640, 480);

            CheckAllSizes(form, window: form.UI.TitleWindow.MainWindow, page: page, pictureName: "leader-3", check: height =>
            {
                CheckLeaderStep(dialog, imageHeight: height);
                foreach (MagicSphere sphere in (ReadOnlySpan<MagicSphere>)[MagicSphere.Fire, MagicSphere.Life, MagicSphere.Air])
                {
                    UIComponent upper = Find(page, name: $"Sel{sphere}");
                    UIComponent lower = Find(page, name: $"Sel{sphere.Opposite}");
                    Assert.Equal(upper.WinLeft, lower.WinLeft);
                    Assert.True(upper.WinTop + upper.WinHeight <= lower.WinTop);
                }
            });

            // A sphere and the pick of it go on with a tap each.
            WindowLayoutCheck.Resize(form, 734, 372);
            int picksCount = dialog.Leader.GetSpherePicks(MagicSphere.Fire);
            if (dialog.Leader.CanAddSphere(MagicSphere.Fire))
            {
                Tap(form, control: Find(page, name: "SelFire"));
                Assert.Equal(picksCount + 1, dialog.Leader.GetSpherePicks(MagicSphere.Fire));
            }
        });

    [InstalledFact]
    public void ACampaignLeaderHasTheRaceBesideTheName()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            LeaderSetupWindow dialog = SmallWindowTests.OpenCampaignLeader(form);
            CheckAllSizes(form, window: form.UI.TitleWindow.MainWindow, page: dialog.LeaderPanel, pictureName: "campaign-leader", check: height =>
            {
                Assert.True(dialog.RaceComboBox.WinLeft >= dialog.NameEdit.WinLeft + dialog.NameEdit.WinWidth);
                Assert.True(dialog.RaceComboBox.WinTop < dialog.NameEdit.WinTop + dialog.NameEdit.WinHeight);
                CheckLeaderStep(dialog, imageHeight: height);
            });

            // The next setup at the same size of the image has no race, and its name stands in the middle.
            WindowLayoutCheck.Resize(form, 734, 372);
            dialog.LeaderPanel.Visible = false;
            Assert.Same(dialog, ExecuteLeader(form));
            Assert.False(dialog.RaceComboBox.Visible);
            Assert.Equal((dialog.Phase1Panel.WinWidth - dialog.NameEdit.WinWidth) / 2, dialog.NameEdit.WinLeft);
        });

    [InstalledFact]
    public void TheLevelUpWindowKeepsItsValuesAndShortensItsLists()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            HeroUpgradeDialog dialog = OpenLevelUp(form);
            CheckAllSizes(form, window: dialog.Window, page: dialog.Window, pictureName: "level-up", check: height =>
            {
                Assert.Equal((0, height), (dialog.Window.WinTop, dialog.Window.WinHeight));
                Assert.True(Find(dialog.Window, name: "StatisicsPnl") is { } values
                    && values.WinTop + values.WinHeight <= Find(dialog.Window, name: "UpgradePnl").WinTop);
            });
        });

    [InstalledFact]
    public void AFingerSelectsAValueInTheLevelUpWindow()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, host) =>
        {
            HeroUpgradeDialog dialog = OpenLevelUp(form, extraLevelsCount: 3);
            CheckSelection(form, host, selection: new Selection(
                dialog.Window,
                SelectedList: dialog.SelectedAbilitiesList,
                AvailableList: dialog.AvailableAbilitiesList,
                RemoveButton: (Button)Find(dialog.Window, name: "RemoveBtn"),
                AddButton: (Button)Find(dialog.Window, name: "AddAbilityBtn"),
                Hero: () => dialog.EditedHero,
                Window: dialog.Window,
                PictureName: "level-up-touch"));
        });

    [InstalledFact]
    public void TheThirdTapSelectsDefenseInLeaderSetup()
        => WindowLayoutCheck.Boot(1_212, 480, body: static (form, host) =>
        {
            LeaderSetupWindow dialog = OpenLeader(form);
            Tap(form, control: dialog.NextButton);
            Tap(form, control: dialog.ClearButton);
            host.CursorShown = false;
            Steps(form, count: 2);
            TouchInput input = new(form);
            UIComponent attack = Find(dialog.Phase2Panel, name: "AttPnl");
            int defense = dialog.Leader.UnitDefense;
            input.Tap(attack);
            input.Tap(attack);
            input.Tap(Find(dialog.Phase2Panel, name: "DefPnl"));
            input.Tap(Find(dialog.Phase2Panel, name: "AddAbility"));
            Assert.Equal(defense + 1, dialog.Leader.UnitDefense);
        });

    [InstalledFact]
    public void QuickTapsSelectTheRightValueAndAbilityInLeaderSetup()
        => WindowLayoutCheck.Boot(1_212, 480, body: static (form, host) =>
        {
            LeaderSetupWindow dialog = OpenLeader(form);
            Tap(form, control: dialog.NextButton);
            CheckQuickTaps(form, host: host, pane: dialog.Phase2Panel, list: dialog.AvailableAbilitiesList);
        });

    [InstalledFact]
    public void QuickTapsSelectTheRightValueAndAbilityInHeroUpgrade()
        => WindowLayoutCheck.Boot(1_212, 480, loadSave: true, body: static (form, host) =>
        {
            HeroUpgradeDialog dialog = OpenLevelUp(form, extraLevelsCount: 3);
            CheckQuickTaps(form, host: host, pane: dialog.Window, list: dialog.AvailableAbilitiesList);
        });

    private static void CheckQuickTaps(MainForm form, HeadlessDisplayHost host, BaseWindow pane, ListBox list)
    {
        host.CursorShown = false;
        Steps(form, count: 2);
        TouchInput input = new(form);
        Panel attack = (Panel)Find(pane, name: "AttPnl");
        Panel defense = (Panel)Find(pane, name: "DefPnl");
        int texture = attack.ImageLibraryIndexTexture;
        int attackX = attack.AbsoluteLeft + (attack.WinWidth / 2);
        int attackY = attack.AbsoluteTop + (attack.WinHeight / 2);
        input.Hold(attackX, attackY);
        Assert.Equal(texture, attack.ImageLibraryIndexTexture);
        input.Swipe(attackX, attackY);
        Assert.Equal(texture, attack.ImageLibraryIndexTexture);
        foreach (Panel next in (ReadOnlySpan<Panel>)[attack, defense])
        {
            input.Tap(attack);
            input.Tap(attack);
            Assert.NotEqual(texture, attack.ImageLibraryIndexTexture);
            input.Tap(next);
            Assert.NotEqual(texture, next.ImageLibraryIndexTexture);
            input.Tap(next);
            Assert.NotEqual(texture, next.ImageLibraryIndexTexture);
        }

        int x = list.AbsoluteLeft + 20;
        int firstY = list.AbsoluteTop + list.BorderHeight + (list.ItemHeight / 2);
        foreach (int index in (ReadOnlySpan<int>)[0, 1])
        {
            input.Tap(x, firstY);
            input.Tap(x, firstY);
            Assert.Equal(0, list.Selected);
            int y = firstY + (index * list.ItemHeight);
            input.Tap(x, y);
            Assert.Equal(index, list.Selected);
            input.Tap(x, y);
            Assert.Equal(index, list.Selected);
        }
    }

    [InstalledFact]
    public void AFingerSelectsAValueInTheLeaderSetup()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, host) =>
        {
            LeaderSetupWindow dialog = OpenLeader(form);
            Tap(form, control: dialog.NextButton);
            Tap(form, control: dialog.ClearButton);
            CheckSelection(form, host, selection: new Selection(
                dialog.Phase2Panel,
                SelectedList: dialog.SelectedAbilitiesList,
                AvailableList: dialog.AvailableAbilitiesList,
                RemoveButton: (Button)Find(dialog.Phase2Panel, name: "RemoveAbility"),
                AddButton: (Button)Find(dialog.Phase2Panel, name: "AddAbility"),
                Hero: () => dialog.Leader,
                Window: form.UI.TitleWindow.MainWindow,
                PictureName: "leader-2-touch"));
        });

    [InstalledFact]
    public void TheSpheresOfTheTitleTakeAPressWhereTheyStand()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            TitleScene scene = form.UI.TitleScene;
            Steps(form, count: 100);
            foreach ((int width, int height) in (ReadOnlySpan<(int, int)>)[(640, 480), .. WindowLayoutCheck.SmallImages, (640, 480)])
            {
                WindowLayoutCheck.Resize(form, width, height);
                // On a narrow image the last name has no room beside the version, so it stays above it.
                int lowestRow = width < 700 ? scene.VersionLabel.AbsoluteTop : height;
                int sphereTop = Math.Min((height / 2) - 240 + 355, val2: lowestRow - 108);
                int sphereCenter = (width / 2) - 240;
                AssertHit(form, sphereCenter, sphereTop - 5, button: null);
                AssertHit(form, sphereCenter, sphereTop + 5, button: TitleScene.TitleButton.Scenario);
                AssertHit(form, sphereCenter + 480, sphereTop + 80, button: TitleScene.TitleButton.Exit);
                WindowLayoutCheck.Draw(form, pictureName: "title");
            }
        });

    private static void AssertHit(MainForm form, int x, int y, TitleScene.TitleButton? button)
    {
        form.MouseMove(ShiftStates.None, x, y);
        Steps(form, count: 2);
        Assert.Equal(button, form.UI.TitleScene.HitTest());
    }

    /// <summary>Step 2 of the leader setup or the level-up window, for the test that both share.</summary>
    private sealed record Selection(
        BaseWindow Pane,
        ListBox SelectedList,
        ListBox AvailableList,
        Button RemoveButton,
        Button AddButton,
        Func<Hero> Hero,
        BaseWindow Window,
        string PictureName);

    private static void CheckSelection(MainForm form, HeadlessDisplayHost host, Selection selection)
    {
        (string removeText, string addText) = (selection.RemoveButton.Text, selection.AddButton.Text);
        string[] full = WindowLayoutCheck.Layout(selection.Pane);
        ImmutableArray<string> covered = Covered(form, selection.Window);
        Button upArrow = (Button)Find(selection.Pane, name: "AttUp");
        BaseWindow row = (BaseWindow)Find(selection.Pane, name: "AttPnl");
        Label name = (Label)Find(row, name: "AttLbl");
        (Color nameColor, int texture) = (name.TextColor, row.ImageLibraryIndexTexture);

        // With a mouse a press on a row does nothing, and both lists have a selection of their own.
        Tap(form, control: name);
        Assert.Equal((texture, removeText, addText), (row.ImageLibraryIndexTexture, selection.RemoveButton.Text, selection.AddButton.Text));
        selection.AvailableList.Selected = 0;
        TapEntry(form, list: selection.SelectedList, index: 0);
        Assert.Equal((0, 0), (selection.SelectedList.Selected, selection.AvailableList.Selected));
        WindowLayoutCheck.AssertSameLayout(full, actual: WindowLayoutCheck.Layout(selection.Pane));

        foreach ((int width, int height) in (ReadOnlySpan<(int, int)>)[(640, 480), .. WindowLayoutCheck.SmallImages])
        {
            WindowLayoutCheck.Resize(form, width, height);
            host.CursorShown = false;
            Steps(form, count: 2);
            Assert.False(upArrow.Visible);
            Assert.True(selection.SelectedList.Selected < 0 || selection.AvailableList.Selected < 0);
            WindowLayoutCheck.Draw(form, pictureName: selection.PictureName);
            AssertNoNewFault(form, selection.Window, covered: covered);

            int raisedCount = 0;
            foreach (string statistic in s_statistics)
            {
                raisedCount += CheckValue(form, selection, statistic, texture: texture);
            }

            Assert.True(raisedCount > 0);
            Tap(form, control: name);

            WindowLayoutCheck.Draw(form, pictureName: $"{selection.PictureName}-value");
            AssertNoNewFault(form, selection.Window, covered: covered);

            // An entry of a list takes the selection from the value, and the other list from this one.
            TapEntry(form, list: selection.AvailableList, index: 0);
            Assert.Equal((-1, 0), (selection.SelectedList.Selected, selection.AvailableList.Selected));
            Assert.Equal((removeText, addText), (selection.RemoveButton.Text, selection.AddButton.Text));
            Assert.False(selection.RemoveButton.CaptureInput);
            Assert.True(selection.AddButton.CaptureInput);
            TapEntry(form, list: selection.SelectedList, index: 1);
            Assert.Equal((1, -1), (selection.SelectedList.Selected, selection.AvailableList.Selected));
            // The second ability of both heroes is fixed.
            Assert.False(selection.AddButton.CaptureInput || selection.RemoveButton.CaptureInput);
            CheckAbility(form, selection);
            WindowLayoutCheck.Draw(form, pictureName: $"{selection.PictureName}-entry");

            // A mouse in the open window brings the arrows and the texts back.
            Tap(form, control: name);
            Assert.NotEqual(texture, row.ImageLibraryIndexTexture);
            host.CursorShown = true;
            Steps(form, count: 2);
            Assert.True(upArrow.Visible);
            Assert.Equal((nameColor, texture), (name.TextColor, row.ImageLibraryIndexTexture));
            Assert.Equal((removeText, addText), (selection.RemoveButton.Text, selection.AddButton.Text));
            Assert.True(selection.RemoveButton.CaptureInput && selection.AddButton.CaptureInput);
        }

        WindowLayoutCheck.Resize(form, 640, 480);
        WindowLayoutCheck.AssertSameLayout(full, actual: WindowLayoutCheck.Layout(selection.Pane));
    }

    // Adds the first available ability and takes it back.
    private static void CheckAbility(MainForm form, Selection selection)
    {
        string added = selection.AvailableList.Items[0];
        int before = selection.SelectedList.Items.Count;
        TapEntry(form, list: selection.AvailableList, index: 0);
        Tap(form, control: selection.AddButton);
        Assert.Equal(before + 1, selection.SelectedList.Items.Count);
        Assert.True(selection.SelectedList.Selected < 0 || selection.AvailableList.Selected < 0);
        int index = Enumerable.Range(0, count: before + 1).First(i => selection.SelectedList.Items[i].StartsWith(added, comparisonType: StringComparison.Ordinal));
        selection.SelectedList.ListOffset = index;
        TapEntry(form, list: selection.SelectedList, index: index - selection.SelectedList.FirstShownItem);
        selection.SelectedList.ListOffset = 0;
        Assert.Equal((index, -1), (selection.SelectedList.Selected, selection.AvailableList.Selected));
        Assert.True(selection.RemoveButton.CaptureInput);
        Tap(form, control: selection.RemoveButton);
        Assert.Equal(before, selection.SelectedList.Items.Count);
    }

    // Raises the value to its end and lowers it to its end. A button is grey exactly where the arrow does nothing.
    private static int CheckValue(MainForm form, Selection selection, string statistic, int texture)
    {
        Hero hero = selection.Hero();
        BaseWindow row = (BaseWindow)Find(selection.Pane, name: $"{statistic}Pnl");
        int before = Value(hero, statistic);
        Tap(form, control: row);
        Assert.NotEqual(texture, row.ImageLibraryIndexTexture);
        Assert.Equal((-1, -1), (selection.SelectedList.Selected, selection.AvailableList.Selected));
        Assert.Equal((PortMessage.Translate(PortText.Decrease), PortMessage.Translate(PortText.Increase)), (selection.RemoveButton.Text, selection.AddButton.Text));
        int raisedCount = Press(form, selection, statistic, button: selection.AddButton, arrow: "Up", step: 1);
        int loweredCount = Press(form, selection, statistic, button: selection.RemoveButton, arrow: "Dn", step: -1);
        Assert.True(loweredCount >= raisedCount);
        while (Value(hero, statistic) < before)
        {
            Tap(form, control: selection.AddButton);
        }

        Assert.Equal(before, Value(hero, statistic));
        return raisedCount;
    }

    private static int Press(MainForm form, Selection selection, string statistic, Button button, string arrow, int step)
    {
        Hero hero = selection.Hero();
        int count = 0;
        int value = Value(hero, statistic);
        while (button.CaptureInput)
        {
            Tap(form, control: button);
            Assert.Equal(value + step, Value(hero, statistic));
            value += step;
            count++;
        }

        ((Button)Find(selection.Pane, name: $"{statistic}{arrow}")).RaiseClick();
        Assert.Equal(value, Value(hero, statistic));
        Tap(form, control: button);
        Assert.Equal(value, Value(hero, statistic));
        return count;
    }

    private static int Value(Hero hero, string statistic) => statistic switch
    {
        "Att" => hero.UnitAttack,
        "Def" => hero.UnitDefense,
        "Dam" => hero.UnitDamage,
        "Res" => hero.UnitResistance,
        "Hit" => hero.UnitHits,
        _ => hero.UnitMoves,
    };

    // The small images, then the full one with the same places as before.
    internal static void CheckAllSizes(MainForm form, BaseWindow window, BaseWindow page, string pictureName, Action<int> check)
    {
        WindowLayoutCheck.Draw(form, pictureName: pictureName);
        string[] full = SortedLayout(page);
        ImmutableArray<string> covered = Covered(form, window);
        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            WindowLayoutCheck.Resize(form, width, height);
            WindowLayoutCheck.Draw(form, pictureName: pictureName);
            AssertNoNewFault(form, window, covered: covered);
            check(height);
        }

        WindowLayoutCheck.Resize(form, 640, 480);
        WindowLayoutCheck.AssertSameLayout(full, actual: SortedLayout(page));
    }

    // The frames of the original lie over the pictures in them, on the full image too.
    private static ImmutableArray<string> Covered(MainForm form, BaseWindow window)
        => [.. WindowLayoutCheck.Faults(form, window).Where(fault => fault.Contains(" is covered by ", comparisonType: StringComparison.Ordinal)).Select(NameOf)];

    private static void AssertNoNewFault(MainForm form, BaseWindow window, ImmutableArray<string> covered)
        => Assert.Equal([], WindowLayoutCheck.Faults(form, window)
            .Where(fault => fault.Contains(" is outside ", comparisonType: StringComparison.Ordinal) || !covered.Contains(NameOf(fault))));

    private static string NameOf(string fault) => fault[..fault.IndexOf(' ', comparisonType: StringComparison.Ordinal)];

    private static void CheckLeaderStep(LeaderSetupWindow dialog, int imageHeight)
    {
        Assert.Equal(imageHeight, dialog.LeaderPanel.WinHeight);
        UIComponent buttons = Find(dialog.LeaderPanel, name: "ButtonPnl");
        Assert.Equal((imageHeight - 50, 40), (buttons.WinTop, buttons.WinHeight));
    }

    internal static LeaderSetupWindow OpenLeader(MainForm form)
    {
        // The campaign gives the leader. The setup of a scenario has more steps.
        SmallWindowTests.OpenCampaignLeader(form).LeaderPanel.Visible = false;
        form.UI.CampaignJoinDialog.CharacterGenerationPanel.Visible = false;
        return ExecuteLeader(form);
    }

    private static LeaderSetupWindow ExecuteLeader(MainForm form)
    {
        LeaderSetupControl control = new(null) { Holder = form.UI.Engine };
        control.OriginalLeader.Assign(form.UI.CampaignJoinDialog.Leader, form.UI.Engine);
        control.Leader.Assign(control.OriginalLeader, form.UI.Engine);
        form.UI.LeaderSetupWindow.Execute(control);
        Steps(form, count: 2);
        return form.UI.LeaderSetupWindow;
    }

    internal static HeroUpgradeDialog OpenLevelUp(MainForm form, int extraLevelsCount = 0, Hero? hero = null)
    {
        for (int i = 0; i < 60 && form.UI.Engine.StrategicMapOrNull is null; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        form.UI.NewTurnDialog.Window.Visible = false;
        StrategicMap map = form.UI.Engine.StrategicMap;
        Hero leader = hero ?? map.Players[map.SeatedPlayer]!.Leader!;
        // Each level gives points to spend, and the game spends some of them itself.
        if (extraLevelsCount > 0)
        {
            leader.SetLevel(leader.Level + extraLevelsCount);
        }

        HeroUpgradeEventLog log = new(null, holder: form.UI.Engine)
        {
            UnitId = leader.UnitId,
            OldLevel = 1,
            NewLevel = 2,
            Player = map.SeatedPlayer,
        };
        HeroUpgradeDialog.ShowHeroUpgrade(form.UI.HeroUpgradeDialog, eventLog: log, completed: static _ => { });
        Steps(form, count: 2);
        return form.UI.HeroUpgradeDialog;
    }

    // A panel that is shown again changes its place among the panels.
    private static string[] SortedLayout(BaseWindow window)
        => [.. WindowLayoutCheck.Layout(window).Order(comparer: StringComparer.Ordinal)];

    private static void Steps(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            TitleSceneSizeTests.Step(form);
        }
    }

    private static void TapEntry(MainForm form, ListBox list, int index)
        => Click(form, list.AbsoluteLeft + 20, list.AbsoluteTop + list.BorderHeight + (index * list.ItemHeight) + (list.ItemHeight / 2));

    internal static void Tap(MainForm form, UIComponent control)
        => Click(form, control.AbsoluteLeft + (control.WinWidth / 2), control.AbsoluteTop + (control.WinHeight / 2));

    private static void Click(MainForm form, int x, int y)
    {
        form.MouseMove(ShiftStates.None, x, y);
        TitleSceneSizeTests.Step(form);
        form.MouseDown(MouseButton.Left, shift: General.IsTouch ? ShiftStates.Left | ShiftStates.Finger | ShiftStates.Tap : ShiftStates.Left, x, y);
        TitleSceneSizeTests.Step(form);
        form.MouseUp(MouseButton.Left, shift: ShiftStates.None, x, y);
        Steps(form, count: 2);
    }

    internal static UIComponent Find(UIComponent parent, string name)
        => Walk(parent).First(control => control.Name == name);

    private static IEnumerable<UIComponent> Walk(UIComponent control)
        => control.Children.SelectMany(Walk).Prepend(control);
}
