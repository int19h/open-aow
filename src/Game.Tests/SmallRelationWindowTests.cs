using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 778. The relations on an image lower than 480 rows. The row of icons between the leaders and the races is a
/// badge on each portrait, and every control is in the image.
/// </summary>
public sealed class SmallRelationWindowTests
{
    private const int LeaderRowTop = 10;
    private const int RaceRowTop = 123;
    private const int SmallHeight = 370;

    [InstalledFact]
    public void TwoLeadersFit() => Look(leaderCount: 2);

    [InstalledFact]
    public void SevenLeadersFit() => Look(leaderCount: 7);

    [InstalledFact]
    public void TwelveLeadersFit() => Look(leaderCount: 12);

    [InstalledFact]
    public void AnActionTakesOnlyTaps()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            StrategicMap map = Meet(form, leaderCount: 4);
            RelationWindow relations = form.UI.RelationWindow;
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                relations.ShowRelations(map.SeatedPlayer);
                TitleSceneSizeTests.Step(form);
                AssertPortraits(relations, raisedRace: null);
                Tap(form, control: relations.Player2CheckBox);
                Assert.Equal(1, relations.SelectedIndex);

                // The name of the leader and the relation, which the tool tip of the icon has on a full image.
                Assert.Equal(1, relations.Player2CheckBox.ToolTipText.Count);
                Assert.Equal(2, relations.Player3CheckBox.ToolTipText.Count);
                Assert.Equal(relations.Player3Image.ToolTipText[0], relations.Player3CheckBox.ToolTipText[1]);

                Tap(form, relations.ActionsList.AbsoluteLeft + 40, relations.ActionsList.AbsoluteTop + 10);
                Assert.Equal(0, relations.ActionsList.Selected);
                Tap(form, control: relations.SelectActionButton);
                Assert.True(relations.SendBribePanel.Visible);
                Examine(form, window: relations.MainWindow, pictureName: "relations-offer");
                Tap(form, control: relations.SendBribePanel.Children.OfType<Button>().MaxBy(static button => button.WinLeft)!);
                Assert.False(relations.SendBribePanel.Visible);
                Assert.True(relations.NewActionPanel.Visible);
                Tap(form, control: relations.NewActionPanel.Children.OfType<Button>().Single(static button => button.Name == "AExit"));
                Assert.False(relations.MainWindow.Visible);
            }
        });

    private static void Look(int leaderCount)
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: (form, _) =>
        {
            StrategicMap map = Meet(form, leaderCount);
            RelationWindow relations = form.UI.RelationWindow;
            Window window = relations.MainWindow;
            relations.ShowRelations(map.SeatedPlayer);
            TitleSceneSizeTests.Step(form);
            Assert.Equal(leaderCount, relations.Players.Count);
            string name = $"relations-{leaderCount}";
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, 640, 480);
                Tap(form, control: relations.Race3CheckBox);
                Examine(form, window: window, pictureName: $"{name}-race3");
                ExaminePanels(form, relations, name);
                Tap(form, control: relations.Player1CheckBox);
                Examine(form, window: window, pictureName: $"{name}-leader1");
                string[] fullFirst = WindowLayoutCheck.Layout(window);
                Tap(form, control: relations.Player2CheckBox);
                Examine(form, window: window, pictureName: $"{name}-leader2");
                string[] full = WindowLayoutCheck.Layout(window);

                // The window stays open while the image changes, and the selection stays.
                WindowLayoutCheck.Resize(form, width, height);
                Assert.Equal(1, relations.SelectedIndex);
                AssertPortraits(relations, raisedRace: null);
                Examine(form, window: window, pictureName: $"{name}-leader2");
                Tap(form, control: relations.Race3CheckBox);
                Assert.Equal(22, relations.SelectedIndex);
                AssertPortraits(relations, raisedRace: relations.Race3CheckBox);
                Examine(form, window: window, pictureName: $"{name}-race3");
                ExaminePanels(form, relations, name);

                Tap(form, control: relations.Player2CheckBox);
                WindowLayoutCheck.Resize(form, 640, 480);
                TitleSceneSizeTests.Step(form);
                WindowLayoutCheck.Draw(form, pictureName: $"{name}-leader2-again");
                AssertSameControls(full, actual: WindowLayoutCheck.Layout(window));

                // A selection that the player makes on the small image has its place on the full one.
                WindowLayoutCheck.Resize(form, width, height);
                Tap(form, control: relations.Player1CheckBox);
                Examine(form, window: window, pictureName: $"{name}-leader1");
                WindowLayoutCheck.Resize(form, 640, 480);
                TitleSceneSizeTests.Step(form);
                WindowLayoutCheck.Draw(form, pictureName: $"{name}-leader1-again");
                AssertSameControls(fullFirst, actual: WindowLayoutCheck.Layout(window));
            }
        });

    // The frame of the large portrait lies under its shadow, at every size. It takes no press.
    private static void Examine(MainForm form, Window window, string pictureName)
    {
        WindowLayoutCheck.Draw(form, pictureName);
        Assert.DoesNotContain(WindowLayoutCheck.Faults(form, window), filter: static fault => !fault.Contains("/FaceFr ", comparisonType: StringComparison.Ordinal));
    }

    // The panels that take the place of the list of actions.
    private static void ExaminePanels(MainForm form, RelationWindow relations, string name)
    {
        relations.NewActionPanel.Visible = false;
        foreach (Panel panel in (Panel[])[relations.SendBribePanel, relations.MessageEditPanel, relations.ReceivedMessagePanel, relations.IncomingPanel, relations.IncomingInfoPanel])
        {
            panel.Visible = true;
            Examine(form, window: relations.MainWindow, pictureName: $"{name}-{panel.Name}");
            panel.Visible = false;
        }

        relations.NewActionPanel.Visible = true;
    }

    private static void AssertPortraits(RelationWindow relations, CheckBox? raisedRace)
    {
        // A very low image shows the relations of the races as badges, and the selected race stays in its row.
        bool hasRaceIcons = relations.MainWindow.WinHeight >= SmallHeight - 12;
        Assert.All(relations.SlotImages[12..], action: image => Assert.Equal(hasRaceIcons, actual: image.Visible));
        foreach (CheckBox portrait in relations.SlotCheckBoxes)
        {
            int row = relations.SlotCheckBoxes.IndexOf(portrait) < 12 ? LeaderRowTop : RaceRowTop - (SmallHeight - relations.MainWindow.WinHeight);
            Assert.Equal(portrait == raisedRace && hasRaceIcons ? row - 10 : row, portrait.WinTop);
        }

        Assert.DoesNotContain(relations.SlotImages[..12], static image => image.Visible);
    }

    private static void AssertSameControls(string[] expected, string[] actual)
        => WindowLayoutCheck.AssertSameLayout([.. Shown(expected)], actual: [.. Shown(actual)]);

    // A hidden control keeps the text of an earlier selection, and a text gives a label its place and its width.
    private static IEnumerable<string> Shown(string[] layout)
    {
        string[] hidden = [.. layout.Where(static line => line.EndsWith(" False", comparisonType: StringComparison.Ordinal)).Select(static line => line.Split(' ')[0])];
        return layout.Where(line => !hidden.Any(place => line.Split(' ')[0] == place || line.StartsWith(place + "/", comparisonType: StringComparison.Ordinal)));
    }

    private static void Tap(MainForm form, UIComponent control)
        => Tap(form, control.AbsoluteLeft + (control.WinWidth / 2), control.AbsoluteTop + (control.WinHeight / 2));

    private static void Tap(MainForm form, int x, int y)
    {
        form.MouseDown(MouseButton.Left, shift: default, x, y);
        form.MouseUp(MouseButton.Left, shift: default, x, y);
        TitleSceneSizeTests.Step(form);
    }

    // The players 1 to leaderCount are in the game and know each other. Their relations go through peace, war,
    // alliance and unknown.
    internal static StrategicMap Meet(MainForm form, int leaderCount)
    {
        UIContext ui = form.UI;
        for (int i = 0; i < 60 && ui.Engine.StrategicMapOrNull is null; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        ui.Engine.Hooks.SuppressAI = true;
        ui.NewTurnDialog.Window.Visible = false;
        TitleSceneSizeTests.Step(form);
        StrategicMap map = ui.Engine.StrategicMap;
        PlayerId[] all = [.. map.Players.GameIds];
        Assert.Equal(12, all.Length);
        PlayerId[] leaders = [map.SeatedPlayer!.Value, .. all.Where(player => player != map.SeatedPlayer).Take(leaderCount - 1)];
        foreach (PlayerId player in all)
        {
            map.Players[player].Status = leaders.Contains(player) ? PlayerStatus.Playing : PlayerStatus.Terminated;
        }

        for (int i = 0; i < leaders.Length; i++)
        {
            Player player = map.Players[leaders[i]];
            if (player.Leader is null)
            {
                Leader leader = new(null) { Holder = map.Engine, Player = leaders[i], HeroName = $"Leader {i}" };
                leader.SetHeroResourceIndex(i);
                player.Leader = leader;
            }

            for (int j = 0; j < i; j++)
            {
                player.PlayerSeen(leaders[j]);
                map.Players[leaders[j]].PlayerSeen(leaders[i]);
                map.Players.SetDiplomaticRelation(leaders[i], otherPlayer: leaders[j], relation: (DiplomaticRelation)((i + j) % 4));
            }
        }

        return map;
    }
}
