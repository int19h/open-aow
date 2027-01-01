using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Section 362 of deviations.md. A finger that starts a drag anywhere on the track of a slider or a scroll bar takes
/// the grip. A tap and the mouse keep the step toward the place of the press.
/// </summary>
public sealed class FingerGripTests
{
    [InstalledFact]
    public void ADragBesideTheGripOfASliderBringsTheGrip()
        => WithPowerSlider(static (form, slider) =>
        {
            TouchInput finger = new(form);
            // On the slider, and below it in the area that only a finger has.
            foreach (int below in (ReadOnlySpan<int>)[slider.WinHeight / 2, slider.WinHeight + 15])
            {
                slider.Position = 36;
                int y = slider.AbsoluteTop + below;
                finger.Drag((slider.AbsoluteLeft + 60, y), (slider.AbsoluteLeft + 50, y), (slider.AbsoluteLeft + 20, y));
                Assert.Equal(PositionAt(slider, place: 20), slider.Position);
                finger.Drag((slider.AbsoluteLeft + 5, y), (slider.AbsoluteLeft + 15, y), (slider.AbsoluteLeft + 45, y));
                Assert.Equal(PositionAt(slider, place: 45), slider.Position);
            }
        });

    [InstalledFact]
    public void ADragReachesBothEndsOfASlider()
        => WithPowerSlider(static (form, slider) =>
        {
            TouchInput finger = new(form);
            int y = slider.AbsoluteTop + (slider.WinHeight / 2);
            int right = slider.AbsoluteLeft + slider.WinWidth;
            // The last pixel of the track is enough, and more of the way changes nothing.
            foreach (int beyond in (ReadOnlySpan<int>)[0, 15])
            {
                finger.Drag((slider.AbsoluteLeft + 30, y), (right - 1 + beyond, y));
                Assert.Equal(slider.Max, slider.Position);
                finger.Drag((right - 5, y), (slider.AbsoluteLeft - beyond, y));
                Assert.Equal(slider.Min, slider.Position);
            }

            // The finger is far away from the slider and outside the window when it lifts.
            finger.Drag((slider.AbsoluteLeft + 30, y), (right + 300, y + 150));
            Assert.Equal(slider.Max, slider.Position);
            Assert.Equal(ScrollPart.None, slider.HeldPart);
        });

    [InstalledFact]
    public void ADragOnTheGripKeepsItsDistance()
        => WithPowerSlider(static (form, slider) =>
        {
            slider.Position = 50;
            TitleSceneSizeTests.Step(form);
            int room = slider.TrackLength - slider.ThumbLength;
            int grip = slider.AbsoluteLeft + GripScale.PlaceOf(50, first: slider.Min, last: slider.Max, room: room);
            int y = slider.AbsoluteTop + (slider.WinHeight / 2);
            foreach (int place in (ReadOnlySpan<int>)[0, slider.ThumbLength - 1])
            {
                slider.Position = 50;
                new TouchInput(form).Drag((grip + place, y), (grip + place + 15, y));
                Assert.Equal(GripScale.PositionOf(grip - slider.AbsoluteLeft + 15, first: slider.Min, last: slider.Max, room: room), slider.Position);
            }
        });

    [InstalledFact]
    public void ADragAcrossASliderSetsTheValueUnderTheFinger()
        => WithPowerSlider(static (form, slider) =>
        {
            slider.Position = 90;
            int x = slider.AbsoluteLeft + 20;
            new TouchInput(form).Drag((x, slider.AbsoluteTop + 2), (x, slider.AbsoluteTop + 40));
            Assert.Equal(PositionAt(slider, place: 20), slider.Position);
        });

    [InstalledFact]
    public void ATapAndAMouseKeepTheStep()
        => WithPowerSlider(static (form, slider) =>
        {
            int x = slider.AbsoluteLeft + 65;
            int y = slider.AbsoluteTop + (slider.WinHeight / 2);
            slider.Position = 20;
            new TouchInput(form).Tap(x, y);
            Assert.Equal(20 + slider.LargeChange, slider.Position);

            slider.Position = 20;
            form.MouseDown(MouseButton.Left, shift: ShiftStates.Left, x, y);
            form.MouseMove(ShiftStates.Left, x - 50, y);
            form.MouseUp(MouseButton.Left, shift: ShiftStates.None, x - 50, y);
            Assert.Equal(20 + slider.LargeChange, slider.Position);
        });

    [InstalledFact]
    public void ASliderThatCannotMoveRaisesNoChange()
        => WithPowerSlider(static (form, slider) =>
        {
            int changes = 0;
            slider.Changed += (_, _) => changes++;
            int y = slider.AbsoluteTop + (slider.WinHeight / 2);
            slider.Position = 20;
            slider.CaptureInput = false;
            new TouchInput(form).Drag((slider.AbsoluteLeft + 60, y), (slider.AbsoluteLeft + 30, y));
            Assert.Equal((20, 0), (slider.Position, changes));
            slider.CaptureInput = true;

            // The press itself changes nothing when the value under the finger is the value of the slider.
            slider.Position = PositionAt(slider, place: 30);
            form.MouseDown(MouseButton.Left, shift: ShiftStates.Left | ShiftStates.Finger, slider.AbsoluteLeft + 30, y);
            form.MouseUp(MouseButton.Left, shift: ShiftStates.None, slider.AbsoluteLeft + 30, y);
            Assert.Equal((PositionAt(slider, place: 30), 0), (slider.Position, changes));

            slider.NumberVisible = slider.PositionCount;
            slider.Position = slider.Min;
            TitleSceneSizeTests.Step(form);
            new TouchInput(form).Drag((slider.AbsoluteLeft + 60, y), (slider.AbsoluteLeft + 30, y));
            Assert.Equal(slider.Min, slider.Position);
        });

    [InstalledFact]
    public void AnotherFingerDoesNotMoveTheGrip()
        => WithPowerSlider(static (form, slider) =>
        {
            int y = slider.AbsoluteTop + (slider.WinHeight / 2);
            new TouchInput(form).DragWithAnotherFinger((slider.AbsoluteLeft + 60, y), end: (slider.AbsoluteLeft + 20, y), other: (slider.AbsoluteLeft + 70, y));
            Assert.Equal(PositionAt(slider, place: 20), slider.Position);
        });

    [InstalledFact]
    public void TheBarOfAListFollowsAFinger()
        => WindowLayoutCheck.Boot(1_212, 480, loadSave: true, body: static (form, host) =>
        {
            host.CursorShown = false;
            _ = SmallWindowTests.Map(form);
            SoundDialog dialog = SmallSoundWindowTests.Open(form);
            SmallSoundWindowTests.ShowTab(form, dialog, index: 0);
            SmallWindowTests.Steps(form, count: 2);
            VerticalScrollBar bar = dialog.SongScrollBar;
            int highest = bar.Max + 1 - bar.NumberVisible;
            Assert.True(highest > 3, userMessage: $"{highest}");
            int x = bar.AbsoluteLeft + (bar.WinWidth / 2);
            int arrow = (bar.WinHeight - bar.TrackLength) / 2;
            int first = bar.AbsoluteTop + arrow + 2;
            int last = bar.AbsoluteTop + bar.WinHeight - arrow - 3;
            TouchInput finger = new(form);
            finger.Drag((x, last), (x, last - 30), (x, last));
            Assert.Equal(highest, bar.Position);
            Assert.Equal(highest, dialog.SongList.ListOffset);
            finger.Drag((x, first + 40), (x, first + 10), (x, first));
            Assert.Equal(bar.Min, bar.Position);
            Assert.Equal(0, dialog.SongList.ListOffset);

            // An arrow is no track. A drag that starts on it stays one step.
            bar.Position = 3;
            finger.Drag((x, bar.AbsoluteTop + 3), (x, bar.AbsoluteTop + 60));
            Assert.Equal(3 - bar.SmallChange, bar.Position);
        });

    /// <summary>The lowest chance is 1. In the original the grip stands beside its place then, and a drag begins with a jump.</summary>
    [InstalledFact]
    public void ASliderThatStartsAtOneHasBothEnds()
        => WindowLayoutCheck.Boot(1_212, 480, loadSave: true, body: static (form, host) =>
        {
            HorizontalScrollBar slider = SmallDisjunctionWindowTests.Open(form).ChanceSlider;
            int y = slider.AbsoluteTop + (slider.WinHeight / 2);
            // The dialog sets the highest chance again after a change, so each drag starts with the small range.
            foreach ((int place, int expected) in (ReadOnlySpan<(int, int)>)[(slider.WinWidth - 1, 5), (0, 1)])
            {
                (slider.Max, slider.Position) = (5, 3);
                SmallWindowTests.Steps(form, count: 2);
                Assert.Equal((1, 5), (slider.Min, slider.Max));
                int grip = slider.AbsoluteLeft + GripScale.PlaceOf(3, first: 1, last: 5, room: slider.TrackLength - slider.ThumbLength) + (slider.ThumbLength / 2);
                host.CursorShown = true;
                Move(form, source: ShiftStates.Left, start: (grip, y), end: (grip, y));
                Assert.Equal(3, slider.Position);
                host.CursorShown = false;
                new TouchInput(form).Drag((grip, y), (slider.AbsoluteLeft + place, y));
                Assert.Equal(expected, slider.Position);
            }
        });

    [InstalledFact]
    public void APressThatStaysOnTheGripTellsNoChange()
        => WithPowerSlider(static (form, slider) =>
        {
            int changes = 0;
            slider.Changed += (_, _) => changes++;
            int room = slider.TrackLength - slider.ThumbLength;
            int y = slider.AbsoluteTop + (slider.WinHeight / 2);
            // The track has fewer places than positions, so some positions share their place.
            for (int position = slider.Min; position <= slider.Max; position++)
            {
                slider.Position = position;
                int grip = slider.AbsoluteLeft + GripScale.PlaceOf(position, first: slider.Min, last: slider.Max, room: room) + 2;
                Move(form, source: ShiftStates.Left | ShiftStates.Finger, start: (grip, y), end: (grip, y));
                Move(form, source: ShiftStates.Left, start: (grip, y), end: (grip, y));
                Assert.Equal((position, 0), (slider.Position, changes));
            }

            // At the end of the track more of the way is no change either.
            Move(form, source: ShiftStates.Left, start: (slider.AbsoluteLeft + slider.WinWidth - 3, y), end: (slider.AbsoluteLeft + slider.WinWidth + 40, y));
            Assert.Equal((slider.Max, 0), (slider.Position, changes));
        });

    [InstalledFact]
    public void AWindowThatGoesAwayLetsGoOfThePress()
        => WithPowerSlider(static (form, slider) =>
        {
            PowerDialog dialog = form.UI.PowerDialog;
            int y = slider.AbsoluteTop + (slider.WinHeight / 2);
            slider.Position = 50;
            form.MouseDown(MouseButton.Left, shift: ShiftStates.Left | ShiftStates.Finger, slider.AbsoluteLeft + 20, y);
            Assert.Equal(ScrollPart.Tab, slider.HeldPart);
            Reopen(form, dialog);
            int position = slider.Position;
            form.MouseMove(ShiftStates.None, slider.AbsoluteLeft + 60, y);
            Assert.Equal((ScrollPart.None, position), (slider.HeldPart, slider.Position));

            Button button = WindowLayoutCheck.Walk(dialog.Window).OfType<Button>().First(static button => button.Visible);
            int clicks = 0;
            button.Clicked += (_, _) => clicks++;
            (int x, int buttonY) = (button.AbsoluteLeft + (button.WinWidth / 2), button.AbsoluteTop + (button.WinHeight / 2));
            form.MouseDown(MouseButton.Left, shift: ShiftStates.Left, x, buttonY);
            Assert.True(button.IsMouseDown);
            Reopen(form, dialog);
            form.MouseUp(MouseButton.Left, shift: ShiftStates.None, x, buttonY);
            Assert.Equal((false, 0), (button.IsMouseDown, clicks));
        });

    [InstalledFact]
    public void AListLetsGoOfItsBarWhenItsWindowGoesAway()
        => WindowLayoutCheck.Boot(1_212, 480, loadSave: true, body: static (form, host) =>
        {
            host.CursorShown = true;
            _ = SmallWindowTests.Map(form);
            SoundDialog dialog = SmallSoundWindowTests.Open(form);
            SmallSoundWindowTests.ShowTab(form, dialog, index: 0);
            SmallWindowTests.Steps(form, count: 2);
            VerticalScrollBar bar = dialog.SongScrollBar;
            form.MouseDown(MouseButton.Left, shift: ShiftStates.Left, bar.AbsoluteLeft + 5, bar.AbsoluteTop + bar.WinHeight - 5);
            Assert.Equal(ScrollPart.IncrementButton, bar.HeldPart);
            dialog.Window.Visible = false;
            TitleSceneSizeTests.Step(form);
            dialog.Window.Visible = true;
            int position = bar.Position;
            SmallWindowTests.Steps(form, count: 20);
            Assert.Equal((ScrollPart.None, position), (bar.HeldPart, bar.Position));
        });

    private static void Reopen(MainForm form, PowerDialog dialog)
    {
        dialog.Window.Visible = false;
        TitleSceneSizeTests.Step(form);
        dialog.Window.Visible = true;
        SmallWindowTests.Steps(form, count: 2);
    }

    private static void Move(MainForm form, ShiftStates source, (int X, int Y) start, (int X, int Y) end)
    {
        form.MouseDown(MouseButton.Left, shift: source, start.X, start.Y);
        form.MouseMove(ShiftStates.Left, end.X, end.Y);
        form.MouseUp(MouseButton.Left, shift: ShiftStates.None, end.X, end.Y);
    }

    private static void WithPowerSlider(Action<MainForm, HorizontalScrollBar> body)
        => WindowLayoutCheck.Boot(1_212, 480, loadSave: true, body: (form, host) =>
        {
            _ = SmallWindowTests.Map(form);
            PowerDialog dialog = form.UI.PowerDialog;
            dialog.Execute();
            host.CursorShown = false;
            SmallWindowTests.Steps(form, count: 2);
            body(form, dialog.PowerSlider);
        });

    // The value with the middle of the grip at this distance from the left edge.
    private static int PositionAt(HorizontalScrollBar slider, int place)
        => GripScale.PositionOf(place - (slider.ThumbLength / 2), first: slider.Min, last: slider.Max + 1 - slider.NumberVisible, room: slider.TrackLength - slider.ThumbLength);
}
