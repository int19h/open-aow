using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Platform;
using Aow.Rtl;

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
            finger.Drag((slider.AbsoluteLeft + 30, y), (right - 1, y), (right + 15, y));
            Assert.Equal(slider.Max, slider.Position);
            finger.Drag((right - 5, y), (slider.AbsoluteLeft, y), (slider.AbsoluteLeft - 15, y));
            Assert.Equal(slider.Min, slider.Position);
            // The finger is far away from the slider and outside the window when it lifts.
            finger.Drag((slider.AbsoluteLeft + 30, y), (right + 300, y + 150));
            Assert.Equal(slider.Max, slider.Position);
            Assert.Equal(0, slider.HeldPart);
        });

    [InstalledFact]
    public void ADragOnTheGripKeepsItsDistance()
        => WithPowerSlider(static (form, slider) =>
        {
            slider.Position = 50;
            TitleSceneSizeTests.Step(form);
            int grip = slider.AbsoluteLeft + (slider.TrackLength * slider.Position / slider.PositionCount);
            int y = slider.AbsoluteTop + (slider.WinHeight / 2);
            foreach (int place in (ReadOnlySpan<int>)[0, slider.ThumbLength - 1])
            {
                slider.Position = 50;
                new TouchInput(form).Drag((grip + place, y), (grip + place + 15, y));
                Assert.InRange(slider.Position, 50 + (15 * slider.PositionCount / slider.TrackLength) - 2, 50 + (15 * slider.PositionCount / slider.TrackLength) + 1);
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
        => ((place - (slider.ThumbLength / 2)) * slider.PositionCount / slider.TrackLength) + slider.Min;
}
