using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 778. The sliders and the arrows that are too small for a finger take a press beside their edges. The mouse
/// does not get these areas, and a control beside a slider or an arrow keeps its own presses.
/// </summary>
public sealed class WindowTouchAreaTests
{
    [InstalledFact]
    public void TheSlidersTakeAFinger()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, host) =>
        {
            foreach ((int width, int height) in (ReadOnlySpan<(int, int)>)[(640, 480), (734, 372)])
            {
                WindowLayoutCheck.Resize(form, width, height);
                DisjunctionDialog disjunction = SmallDisjunctionWindowTests.Open(form);
                CheckSlider(form, host, slider: disjunction.ChanceSlider, distance: 15);
                disjunction.Window.Visible = false;

                SoundDialog sound = SmallSoundWindowTests.Open(form);
                CheckSlider(form, host, slider: sound.MusicVolumeSlider, distance: -15);
                CheckSlider(form, host, slider: sound.EffectsVolumeSlider, distance: 10);
                // Between the two sliders the nearest one has the press.
                int left = sound.MusicVolumeSlider.AbsoluteLeft + 5;
                (sound.MusicVolumeSlider.Position, sound.EffectsVolumeSlider.Position) = (50, 50);
                PressWithFinger(form, host, left, sound.EffectsVolumeSlider.AbsoluteTop - 4);
                Assert.Equal(50, sound.MusicVolumeSlider.Position);
                Assert.True(sound.EffectsVolumeSlider.Position < 50);
                sound.Window.Visible = false;

                PowerDialog power = form.UI.PowerDialog;
                power.Execute();
                TitleSceneSizeTests.Step(form);
                CheckSlider(form, host, slider: power.PowerSlider, distance: 15);
                power.Window.Visible = false;
            }
        });

    [InstalledFact]
    public void TheSlidersOfAnOfferTakeAFinger()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, host) =>
        {
            StrategicMap map = SmallRelationWindowTests.Meet(form, leaderCount: 4);
            RelationWindow relations = form.UI.RelationWindow;
            foreach ((int width, int height) in (ReadOnlySpan<(int, int)>)[(640, 480), (734, 372)])
            {
                WindowLayoutCheck.Resize(form, width, height);
                relations.ShowRelations(map.SeatedPlayer);
                TitleSceneSizeTests.Step(form);
                SmallWindowTests.Tap(form, control: relations.Player2CheckBox);
                SmallWindowTests.Click(form, relations.ActionsList.AbsoluteLeft + 40, relations.ActionsList.AbsoluteTop + 10);
                SmallWindowTests.Tap(form, control: relations.SelectActionButton);
                Assert.True(relations.SendBribePanel.Visible);
                (relations.BribeGoldSlider.Max, relations.BribeManaSlider.Max) = (100, 100);
                CheckSlider(form, host, slider: relations.BribeGoldSlider, distance: 15);
                CheckSlider(form, host, slider: relations.BribeManaSlider, distance: -15);
                relations.MainWindow.Visible = false;
            }
        });

    [InstalledFact]
    public void TheSlidersOfABattleTakeAFinger()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, host) =>
        {
            SmallBattleWindowTests.Fight(form, partyCount: 2);
            FastBattleWindow battle = form.UI.FastBattleWindow;
            battle.PauseBtnClick();
            foreach ((int width, int height) in (ReadOnlySpan<(int, int)>)[(640, 480), (734, 372)])
            {
                WindowLayoutCheck.Resize(form, width, height);
                // The slider shows the place in the battle, so the battle goes back to its start first.
                battle.SequencePositionSlider.Position = 0;
                battle.SequencePositionSldChange();
                CheckSlider(form, host, slider: battle.SequencePositionSlider, distance: 15);
                CheckSlider(form, host, slider: battle.SequenceSpeedSlider, distance: 15);
            }

            // The button three rows above the slider keeps its presses.
            HorizontalScrollBar position = battle.SequencePositionSlider;
            Button end = (Button)battle.FindComponent("FinalView")!;
            int before = position.Position;
            PressWithFinger(form, host, end.AbsoluteLeft + 5, end.AbsoluteTop + end.WinHeight - 2);
            Assert.NotEqual(before, position.Position);
            Assert.Equal(position.Max, position.Position);
        });

    [InstalledFact]
    public void TheArrowsTakeAFinger()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, host) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            (_, Hero hero, _) = SmallUnitWindowTests.Subjects(map);
            ShowPartyInTheArrows(form, party: (Army)hero.Owner!);
            Item[] items = SmallUnitWindowTests.PutItemsOnTheGround(map, hero: hero, count: 13);
            foreach ((int width, int height) in (ReadOnlySpan<(int, int)>)[(640, 480), (734, 372)])
            {
                WindowLayoutCheck.Resize(form, width, height);
                CheckGround(form, host, hero, items);
                CheckUnitArrows(form, host);
                CheckFoundItems(form, host, items);
                CheckFaces(form, host, hero);
            }
        });

    [InstalledFact]
    public void AControlThatCannotTakeAPressGetsNoneFromItsArea()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, host) =>
        {
            _ = SmallWindowTests.Map(form);
            PowerDialog dialog = form.UI.PowerDialog;
            HorizontalScrollBar slider = dialog.PowerSlider;
            Panel panel = (Panel)slider.OwnerComponent!;
            (string Name, Action Change)[] changes =
            [
                ("no width", () => slider.WinWidth = 0),
                ("no height", () => slider.WinHeight = 0),
                ("no area", () => (slider.WinWidth, slider.WinHeight) = (0, 0)),
                ("hidden", () => slider.Visible = false),
                ("disabled", () => slider.CaptureInput = false),
                ("hidden panel", () => panel.Visible = false),
                ("disabled panel", () => panel.CaptureInput = false),
                ("without a window", () => slider.SetOwner(null)),
                ("closed window", () => dialog.Window.Visible = false),
                ("covered window", () => SmallSoundWindowTests.Open(form)),
            ];
            foreach ((string name, Action change) in changes)
            {
                dialog.Execute();
                TitleSceneSizeTests.Step(form);
                int width = slider.WinWidth;
                int height = slider.WinHeight;
                int x = slider.AbsoluteLeft + width - 5;
                int y = slider.AbsoluteTop + height + 15;
                slider.Position = 0;
                host.CursorShown = false;
                change();
                // The window has no time to lay out the control again before the press.
                PressAt(form, x, y);
                PressAt(form, dialog.Window.AbsoluteLeft + 5, dialog.Window.AbsoluteTop + dialog.Window.WinHeight - 5);
                PressAt(form, 1, 1);
                Assert.True(slider.Position == 0, userMessage: name);

                form.UI.SoundDialog.Window.Visible = false;
                slider.SetOwner(panel);
                (slider.WinWidth, slider.WinHeight) = (width, height);
                (slider.Visible, slider.CaptureInput, panel.Visible, panel.CaptureInput, dialog.Window.Visible) = (true, true, true, true, true);
                TitleSceneSizeTests.Step(form);
                PressAt(form, x, y);
                Assert.True(slider.Position > 0, userMessage: $"after {name}");

                // The control goes away while the finger is down.
                slider.Position = 0;
                form.MouseDown(MouseButton.Left, shift: ShiftStates.Left, x, y);
                slider.WinWidth = 0;
                form.MouseMove(ShiftStates.Left, x + 1, y);
                form.MouseUp(MouseButton.Left, shift: ShiftStates.None, x + 1, y);
                slider.WinWidth = width;
                dialog.Window.Visible = false;
                host.CursorShown = true;
                TitleSceneSizeTests.Step(form);
            }
        });

    [InstalledFact]
    public void AFingerPressesEverywhereWhileTheWindowsAreClosed()
    {
        // Before a window opens for the first time, its controls have no size from their pictures.
        WindowLayoutCheck.Boot(640, 480, body: static (form, host) => PressEverywhere(form, host));
        WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, host) =>
        {
            _ = SmallWindowTests.Map(form);
            PressEverywhere(form, host);
        });
    }

    private static void PressEverywhere(MainForm form, HeadlessDisplayHost host)
    {
        TitleSceneSizeTests.Step(form);
        host.CursorShown = false;
        Window[] windows = [.. form.UI.General.Manager.Children.OfType<Window>().Where(static window => window.TouchAreas is not null && !window.Visible)];
        Assert.True(windows.Length >= 9, userMessage: $"{windows.Length} windows have touch areas");
        foreach (Window window in windows)
        {
            foreach (UIComponent control in WindowLayoutCheck.Walk(window))
            {
                (int X, int Y) point = (control.AbsoluteLeft, control.AbsoluteTop);
                Assert.Equal(point, window.TouchAreas!.Press(window, point.X, point.Y));
                Assert.Equal(point, window.TouchAreas.Release(point.X, point.Y));
            }
        }

        for (int y = 5; y < 480; y += 50)
        {
            PressAt(form, 5, y);
        }
    }

    private static void PressAt(MainForm form, int x, int y)
    {
        form.MouseDown(MouseButton.Left, shift: ShiftStates.Left, x, y);
        form.MouseUp(MouseButton.Left, shift: ShiftStates.None, x, y);
    }

    // The arrows of the unit window go through the units that the side panel shows.
    private static void ShowPartyInTheArrows(MainForm form, Army party)
    {
        General general = form.UI.General;
        general.UnitList = party;
        for (int i = 0; i < general.SelectedUnits.Length; i++)
        {
            general.SelectedUnits[i] = i < party.Units.Count ? i : -1;
        }
    }

    private static void CheckGround(MainForm form, HeadlessDisplayHost host, Hero hero, Item[] items)
    {
        UnitWindow dialog = SmallUnitWindowTests.OpenItems(form, hero: hero);
        CheckBox first = dialog.Ground1CheckBox;
        Button next = dialog.GroundNextButton;
        Button previous = dialog.GroundPreviousButton;
        Assert.Equal(items[0].ItemId, first.Tag);

        // Above and below the arrow is nothing else.
        PressWithMouse(form, host, next.AbsoluteLeft + 5, next.AbsoluteTop - 10);
        Assert.Equal(items[0].ItemId, first.Tag);
        PressWithFinger(form, host, next.AbsoluteLeft + 5, next.AbsoluteTop - 10);
        Assert.NotEqual(items[0].ItemId, first.Tag);

        // The slot beside the arrow keeps its own press.
        int shown = first.Tag;
        PressWithFinger(form, host, first.AbsoluteLeft + 1, first.AbsoluteTop + (first.WinHeight / 2));
        Assert.Equal((true, shown), (first.Checked, first.Tag));
        PressWithFinger(form, host, first.AbsoluteLeft + 1, first.AbsoluteTop + (first.WinHeight / 2));
        Assert.False(first.Checked);
        PressWithFinger(form, host, previous.AbsoluteLeft + 5, previous.AbsoluteTop + previous.WinHeight + 10);
        Assert.Equal(items[0].ItemId, first.Tag);
    }

    private static void CheckUnitArrows(MainForm form, HeadlessDisplayHost host)
    {
        UnitWindow dialog = form.UI.UnitWindow;
        Troop shown = form.UI.General.SelectedUnit!;
        foreach (Button arrow in (ReadOnlySpan<Button>)[dialog.NextUnitButton, dialog.PreviousUnitButton])
        {
            Assert.True(arrow.Visible);
            PressWithMouse(form, host, arrow.AbsoluteLeft + 5, arrow.AbsoluteTop - 10);
            Assert.Same(shown, form.UI.General.SelectedUnit);
            PressWithFinger(form, host, arrow.AbsoluteLeft + 5, arrow.AbsoluteTop - 10);
            Assert.NotSame(shown, form.UI.General.SelectedUnit);
            shown = form.UI.General.SelectedUnit!;
        }

        dialog.MainWindow.Visible = false;
    }

    private static void CheckFoundItems(MainForm form, HeadlessDisplayHost host, Item[] items)
    {
        ItemsFoundDialog dialog = form.UI.ItemsFoundDialog;
        ItemExplorationSiteEventLog log = new(null, holder: form.UI.Engine.StrategicMap) { Title = "Items", Location = new MapCoordinate(1, 1, 0) };
        log.ItemIds.AddRange(items.Select(static item => item.ItemId));
        ItemsFoundDialog.ShowItemsFound(dialog, eventValue: log, done: null);
        TitleSceneSizeTests.Step(form);
        CheckArrow(form, host, arrow: dialog.RightButton, x: dialog.RightButton.WinWidth + 10, y: 5, read: Offset);
        CheckArrow(form, host, arrow: dialog.LeftButton, x: -10, y: 5, read: Offset);
        Assert.Equal(0, Offset());
        dialog.Window.Visible = false;

        int Offset() => (int)MemberNames.Field(typeof(ItemsFoundDialog), name: "_itemOffset")!.GetValue(dialog)!;
    }

    private static void CheckFaces(MainForm form, HeadlessDisplayHost host, Hero hero)
    {
        CosmagicSurgeryDialog dialog = form.UI.CosmagicSurgeryDialog;
        CosmagicSurgerySpellCaster caster = new(null)
        {
            Holder = form.UI.Engine,
            CasterUnit = hero,
            CasterSpellId = SpellId.CosmagicSurgery,
            Target = hero,
        };
        dialog.Execute(caster);
        TitleSceneSizeTests.Step(form);
        foreach (string name in (ReadOnlySpan<string>)["NextFaceBtn", "PrevFaceBtn"])
        {
            Button arrow = dialog.Window.Children.OfType<Button>().Single(button => button.Name == name);
            CheckArrow(form, host, arrow: arrow, x: 10, y: arrow.WinHeight + 10, read: () => caster.FaceIndex);
        }

        dialog.Window.Visible = false;
    }

    // The mouse beside the arrow does nothing, and the finger moves by one.
    private static void CheckArrow(MainForm form, HeadlessDisplayHost host, Button arrow, int x, int y, Func<int> read)
    {
        int before = read();
        PressWithMouse(form, host, arrow.AbsoluteLeft + x, arrow.AbsoluteTop + y);
        Assert.Equal(before, read());
        PressWithFinger(form, host, arrow.AbsoluteLeft + x, arrow.AbsoluteTop + y);
        Assert.NotEqual(before, read());
    }

    // The distance counts from the lower edge, and a negative one from the upper edge.
    private static void CheckSlider(MainForm form, HeadlessDisplayHost host, HorizontalScrollBar slider, int distance)
    {
        Assert.True(slider.Max > slider.Min, userMessage: slider.Name);
        slider.Position = slider.Min;
        TitleSceneSizeTests.Step(form);
        int x = slider.AbsoluteLeft + slider.WinWidth - 5;
        int y = distance < 0 ? slider.AbsoluteTop + distance : slider.AbsoluteTop + slider.WinHeight + distance;
        PressWithMouse(form, host, x, y);
        Assert.Equal(slider.Min, slider.Position);
        PressWithFinger(form, host, x, y);
        Assert.True(slider.Position > slider.Min, userMessage: slider.Name);
    }

    private static void PressWithMouse(MainForm form, HeadlessDisplayHost host, int x, int y)
    {
        host.CursorShown = true;
        SmallWindowTests.Click(form, x, y);
    }

    private static void PressWithFinger(MainForm form, HeadlessDisplayHost host, int x, int y)
    {
        host.CursorShown = false;
        SmallWindowTests.Click(form, x, y);
        host.CursorShown = true;
    }
}
