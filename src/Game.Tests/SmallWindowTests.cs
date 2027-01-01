using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 778. Windows with a place of their own on an image lower than 480 rows, and the lists that open upwards.</summary>
public sealed class SmallWindowTests
{
    // The pages of the title window come up from below for this many frames at most.
    private const int MenuFrameCount = 60;

    [InstalledFact]
    public void TheBackButtonOfTheGameTypePageLiesBelowTheUpperPane()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            MultiWindow dialog = OpenGameType(form);
            Panel page = dialog.MultiPanel;
            UIComponent back = Find(page, name: "BackButn");
            string[] full = SortedLayout(page);
            Assert.Equal((480, 414), (page.WinHeight, dialog.BottomPanel.WinTop));
            WindowLayoutCheck.Check(form, window: form.UI.TitleWindow.MainWindow, pictureName: "game-type");
            BaseWindow[] panes = [dialog.GamePanel, dialog.TcpPanel, dialog.JoinPanel, dialog.EmailPanel, dialog.LanPanel, (BaseWindow)Find(page, name: "MsgPnl")];
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                Assert.Equal((height, Math.Min(292, val2: height - 48)), (page.WinHeight, dialog.BottomPanel.WinTop));
                foreach (BaseWindow pane in panes)
                {
                    foreach (BaseWindow other in panes)
                    {
                        other.Visible = other == pane;
                    }

                    WindowLayoutCheck.Check(form, window: form.UI.TitleWindow.MainWindow, pictureName: $"game-type-{pane.Name}");
                    Assert.Equal(0, pane.AbsoluteTop);
                }

                panes[^1].Visible = false;
                dialog.GamePanel.Visible = true;
            }

            WindowLayoutCheck.Resize(form, 640, 480);
            WindowLayoutCheck.AssertSameLayout(full, actual: SortedLayout(page));
            WindowLayoutCheck.Resize(form, 734, 372);
            Tap(form, control: back);
            Assert.False(page.Visible);
        });

    [InstalledFact]
    public void AGameThatStartsOnASmallImageOpensTheGameTypePageInPlace()
        => WindowLayoutCheck.Boot(734, 372, body: static (form, _) =>
        {
            MultiWindow dialog = OpenGameType(form);
            Assert.Equal((0, 292), (dialog.GamePanel.WinTop, dialog.BottomPanel.WinTop));
            WindowLayoutCheck.Resize(form, 640, 480);
            Assert.Equal((0, 414), (dialog.GamePanel.WinTop, dialog.BottomPanel.WinTop));
        });

    [InstalledFact]
    public void TheFileDialogShowsTheNameAndTheInfoPane()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            OpenFiles(form);
            FileDialogWindow dialog = form.UI.FileDialogWindow;
            WindowLayoutCheck.Check(form, window: dialog.Window, pictureName: "open-file");
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                Assert.Equal(Math.Min(363, val2: height), dialog.Window.WinHeight);
                WindowLayoutCheck.Check(form, window: dialog.Window, pictureName: "open-file");
            }
        });

    [InstalledFact]
    public void TheCombatSelectionKeepsItsHeightAndThenItsMapGetsLower()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            StrategicMap map = Map(form);
            Hero leader = map.Players[map.SeatedPlayer]!.Leader!;
            CombatTypeRequestEventLog request = new(null, holder: form.UI.Engine)
            {
                AttackerPlayer = map.SeatedPlayer,
                Location = ((Army)leader.Owner!).Location,
            };
            CombatChoice dialog = form.UI.CombatChoice;
            CombatChoice.ShowCombatType(dialog, eventValue: request, done: static _ => { });
            WindowLayoutCheck.Check(form, window: dialog.Window, pictureName: "combat-selection");
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                int shownHeight = Math.Min(350, val2: height);
                Assert.Equal((shownHeight, (height / 2) - (shownHeight / 2)), (dialog.Window.WinHeight, dialog.Window.WinTop));
                WindowLayoutCheck.Check(form, window: dialog.Window, pictureName: "combat-selection");
            }
        });

    [InstalledFact]
    public void TheHeroWindowsKeepTheirHeightAndHangTheirEmptyRowsOffTheImage()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            StrategicMap map = Map(form);
            Hero leader = map.Players[map.SeatedPlayer]!.Leader!;
            Army army = (Army)leader.Owner!;
            ArmyInfoEventLog log = new(null, holder: form.UI.Engine);
            log.ArmyView.Setup(army, units: TroopSelection.All(army));
            log.SelectCopies(TroopSelection.Of(log.ArmyView.Units, selected: [log.ArmyView.Units[0]]));
            HeroInfoDialog.ShowHeroInfo(form.UI.HeroInfoDialog, eventValue: log, done: static _ => { });
            CheckHeroWindow(form, window: form.UI.HeroInfoDialog.Window, pictureName: "hero-info");
            form.UI.HeroInfoDialog.Window.Visible = false;

            HeroJoinEventLog join = new(null, holder: form.UI.Engine) { Player = map.SeatedPlayer, FirstUnitId = leader.UnitId };
            int[] unitIds = [.. Enumerable.Range(0, count: army.Units.Count).Select(index => army.Units[index].UnitId)];
            join.SelectUnits(unitIds);
            join.UnitIds.AddRange(unitIds);
            HeroJoinDialog.ShowHeroJoin(form.UI.HeroJoinDialog, eventValue: join, done: static _ => { });
            CheckHeroWindow(form, window: form.UI.HeroJoinDialog.Window, pictureName: "hero-join");
        });

    [InstalledFact]
    public void TheRaceListOfTheCampaignLeaderOpensUpwards()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            LeaderSetupWindow dialog = OpenCampaignLeader(form);
            ComboBox box = dialog.RaceComboBox;
            int fieldTop = box.WinTop;
            int fieldHeight = box.WinHeight;
            Tap(form, control: box);
            Assert.Equal(fieldTop, box.WinTop);
            Assert.True(box.WinHeight > fieldHeight);
            WindowLayoutCheck.Draw(form, pictureName: "campaign-leader-races");

            // The list below the field closes with the first small image. After that the list opens above the field.
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                // The race stands beside the name there.
                int smallFieldTop = dialog.NameEdit.WinTop + 2;
                Assert.Equal((smallFieldTop, fieldHeight), (box.WinTop, box.WinHeight));
                TapField(form, box: box, fieldHeight: fieldHeight);
                Assert.True(box.WinHeight > fieldHeight);
                Assert.Equal(smallFieldTop + fieldHeight, box.WinTop + box.WinHeight);
                AssertListIsInFront(form, box: box);
                WindowLayoutCheck.Draw(form, pictureName: "campaign-leader-races");
            }

            // The full image gets the place of the field back while the list is open.
            WindowLayoutCheck.Resize(form, 640, 480);
            Assert.Equal((fieldTop, fieldHeight), (box.WinTop, box.WinHeight));

            // A tap on a row chooses it, and a tap on the field closes the list.
            WindowLayoutCheck.Resize(form, 734, 372);
            fieldTop = box.WinTop;
            box.Selected = 0;
            TapField(form, box: box, fieldHeight: fieldHeight);
            const int row = 2;
            int priority = dialog.NameEdit.Priority;
            Assert.True(box.Priority > priority);
            Click(form, box.AbsoluteLeft + 20, box.AbsoluteTop + box.BorderHeight + (row * box.ItemHeight) + (box.ItemHeight / 2));
            Assert.Equal(row, box.Selected);
            Assert.True(box.Priority < priority);
            Assert.Equal((fieldTop, fieldHeight), (box.WinTop, box.WinHeight));
            TapField(form, box: box, fieldHeight: fieldHeight);
            Assert.True(box.WinHeight > fieldHeight);
            TapField(form, box: box, fieldHeight: fieldHeight);
            Assert.Equal((fieldTop, fieldHeight), (box.WinTop, box.WinHeight));
        });

    [InstalledFact]
    public void EveryListOfThePlayerSetupThatHasNoRoomBelowOpensUpwards()
        => WindowLayoutCheck.Boot(734, 372, body: static (form, _) =>
        {
            OpenFiles(form);
            FileDialogWindow files = form.UI.FileDialogWindow;
            Click(form, files.FileList.AbsoluteLeft + 20, files.FileList.AbsoluteTop + (files.FileList.ItemHeight * 3 / 2));
            Tap(form, control: files.OpenButton);
            Panel page = form.UI.ScenarioSetup.ScenarioSetupPanel;
            Assert.True(page.Visible);
            int upwardCount = 0;
            ComboBox[] boxes = [.. Walk(page).OfType<ComboBox>().Where(box => box.Items.Count > 0 && box.AbsoluteTop + box.WinHeight <= 372 && IsShown(box))];
            WindowLayoutCheck.Draw(form, pictureName: "player-setup");
            Assert.True(boxes.Length > 0, userMessage: string.Join('\n', values: WindowLayoutCheck.Layout(page).Where(line => line.Contains("CB", comparisonType: StringComparison.Ordinal))));
            foreach (ComboBox box in boxes)
            {
                int fieldTop = box.WinTop;
                int fieldHeight = box.WinHeight;
                int priority = box.Priority;
                Tap(form, control: box);
                Assert.True(box.WinHeight > fieldHeight, userMessage: box.Name);
                Assert.True(box.AbsoluteTop >= 0 && box.AbsoluteTop + box.WinHeight <= 372, userMessage: box.Name);
                if (box.WinTop < fieldTop)
                {
                    upwardCount++;
                    AssertListIsInFront(form, box: box);
                    WindowLayoutCheck.Draw(form, pictureName: $"player-setup-{box.Name}");
                }

                TapField(form, box: box, fieldHeight: fieldHeight);
                Assert.Equal((fieldTop, fieldHeight, priority), (box.WinTop, box.WinHeight, box.Priority));
            }

            Assert.True(upwardCount > 0);
        });

    private static void CheckHeroWindow(MainForm form, Window window, string pictureName)
    {
        const int fullHeight = 376;
        Assert.Equal((fullHeight, 28), (window.WinHeight, window.WinTop));
        WindowLayoutCheck.Check(form, window: window, pictureName: pictureName);
        string[] full = Controls(window);
        Assert.Equal(window.EmptyBottomRows, EmptyRowCount(window));
        int drawnHeight = fullHeight - window.EmptyBottomRows;
        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            WindowLayoutCheck.Resize(form, width, height);
            int shownHeight = Math.Min(drawnHeight, val2: height);
            Assert.Equal((shownHeight + window.EmptyBottomRows, (height - shownHeight) / 2), (window.WinHeight, window.WinTop));
            // A shorter window lifts the controls that are bound to its lower edge and changes nothing else.
            int lift = drawnHeight - shownHeight;
            IEnumerable<UIComponent> lifted = window.Children.Where(control => lift > 0 && control.Visible && control.Alignment.AlignHeight == AlignHeight.Bottom);
            Assert.Equal(lifted.Select(control => $"{WindowLayoutCheck.Place(control)} {control.WinLeft},{control.WinTop + lift} {control.WinWidth}x{control.WinHeight} {control.Visible}"), full.Except(Controls(window)));
            WindowLayoutCheck.Check(form, window: window, pictureName: pictureName);
        }

        WindowLayoutCheck.Resize(form, 640, 480);
        Assert.Equal((fullHeight, 28), (window.WinHeight, window.WinTop));
    }

    // A panel that is shown again changes its place among the panels.
    private static string[] SortedLayout(BaseWindow window)
        => [.. WindowLayoutCheck.Layout(window).Order(comparer: StringComparer.Ordinal)];

    // The controls without the window itself, which has another place on each image.
    private static string[] Controls(Window window) => WindowLayoutCheck.Layout(window)[1..];

    private static int EmptyRowCount(Window window)
    {
        Surface surface = window.BackSurface!;
        SurfaceLock surfaceLock = surface.Lock();
        LockedSurface rows = surfaceLock.Surface;
        int count = 0;
        ReadOnlySpan<byte> corner = rows.Data.AsSpan(rows.DataIndex + ((window.WinHeight - 1) * rows.Pitch), length: 2);
        while (count < window.WinHeight && IsEmpty(rows.Data.AsSpan(rows.DataIndex + ((window.WinHeight - 1 - count) * rows.Pitch), length: window.WinWidth * 2), empty: corner))
        {
            count++;
        }

        _ = surface.Unlock();
        return count;
    }

    private static bool IsEmpty(ReadOnlySpan<byte> row, ReadOnlySpan<byte> empty)
    {
        for (int i = 0; i < row.Length; i += 2)
        {
            if (!row[i..(i + 2)].SequenceEqual(empty))
            {
                return false;
            }
        }

        return true;
    }

    internal static StrategicMap Map(MainForm form)
    {
        for (int i = 0; i < 60 && form.UI.Engine.StrategicMapOrNull is null; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        form.UI.NewTurnDialog.Window.Visible = false;
        TitleSceneSizeTests.Step(form);
        return form.UI.Engine.StrategicMap;
    }

    internal static MultiWindow OpenGameType(MainForm form)
    {
        TitleSceneSizeTests.Step(form);
        form.UI.TitleScene.HideScene();
        form.UI.MultiWindow.Execute("");
        Steps(form, count: MenuFrameCount);
        return form.UI.MultiWindow;
    }

    internal static void OpenFiles(MainForm form)
    {
        MultiWindow dialog = OpenGameType(form);
        Tap(form, control: Find(dialog.MultiPanel, name: "SingleBtn"));
        Steps(form, count: MenuFrameCount);
        Assert.True(form.UI.FileDialogWindow.Window.Visible);
    }

    internal static LeaderSetupWindow OpenCampaignLeader(MainForm form)
    {
        TitleSceneSizeTests.Step(form);
        form.UI.TitleScene.HideScene();
        form.UI.TitleWindow.MainWindow.Visible = true;
        form.UI.TitleWindow.TitlePanel.Visible = false;
        form.UI.FactionSelectionWindow.LStartClick(0);
        form.UI.CampaignJoinDialog.CustomizeLeader();
        Steps(form, count: 2);
        return form.UI.LeaderSetupWindow;
    }

    private static void Steps(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            TitleSceneSizeTests.Step(form);
        }
    }

    internal static void Tap(MainForm form, UIComponent control)
        => Click(form, control.AbsoluteLeft + (control.WinWidth / 2), control.AbsoluteTop + (control.WinHeight / 2));

    // Each row of the list belongs to the box or to its scroll bar, and to no control that the list covers.
    private static void AssertListIsInFront(MainForm form, ComboBox box)
    {
        for (int y = box.AbsoluteTop; y < box.AbsoluteTop + box.WinHeight; y++)
        {
            UIComponent window = form.UI.General.Manager.WindowUnder(box.AbsoluteLeft + 20, y)!;
            Assert.Same(box, WindowLayoutCheck.PressReceiver(window, box.AbsoluteLeft + 20, y));
        }
    }

    // An open list is a part of the box. The field is its lower end when the list lies above.
    private static void TapField(MainForm form, ComboBox box, int fieldHeight)
    {
        bool isAbove = box.WinHeight > fieldHeight && WindowLayoutCheck.PressReceiver(box, box.AbsoluteLeft + 5, box.AbsoluteTop) is not null;
        int top = isAbove ? box.AbsoluteTop + box.WinHeight - fieldHeight : box.AbsoluteTop;
        Click(form, box.AbsoluteLeft + 20, top + (fieldHeight / 2));
    }

    internal static void Click(MainForm form, int x, int y)
    {
        form.MouseMove(ShiftStates.None, x, y);
        TitleSceneSizeTests.Step(form);
        form.MouseDown(MouseButton.Left, shift: General.IsTouch ? ShiftStates.Left | ShiftStates.Finger | ShiftStates.Tap : ShiftStates.Left, x, y);
        TitleSceneSizeTests.Step(form);
        form.MouseUp(MouseButton.Left, shift: ShiftStates.None, x, y);
        Steps(form, count: 2);
    }

    private static bool IsShown(UIComponent control)
        => control.Visible && (control.OwnerComponent is null or WindowManager || IsShown(control.OwnerComponent));

    private static UIComponent Find(UIComponent parent, string name)
        => Walk(parent).First(control => control.Name == name);

    private static IEnumerable<UIComponent> Walk(UIComponent control)
        => control.Children.SelectMany(Walk).Prepend(control);
}
