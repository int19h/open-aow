using Aow.Game.Host;
using Aow.Game.UI.Controls;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>One finger on the phone image, through the input mapper to the open window.</summary>
internal sealed class TouchInput(MainForm form)
{
    private const int SwipePixels = 100;
    private static readonly DisplayViewport s_viewport = DisplayViewport.Fit(1_212, imageHeight: 480, windowWidth: 2_424, windowHeight: 1_080);

    /// <summary>The pixels of the image that <see cref="Swipe"/> goes to the right.</summary>
    public static int SwipeLength => SwipePixels / s_viewport.Scale;

    private readonly TouchGestures _touch = new(new InputMapper(), isPhone: true);
    private ulong _time = 1_000;

    public void Tap(UIComponent control)
        => Tap(control.AbsoluteLeft + (control.WinWidth / 2), control.AbsoluteTop + (control.WinHeight / 2));

    public void Tap(int x, int y)
    {
        Down(x, y);
        _touch.Up(1, milliseconds: _time + 60, viewport: s_viewport, sink: form);
        TitleSceneSizeTests.Step(form);
        _touch.ReleasePendingTap(_time + 90, viewport: s_viewport, sink: form);
        TitleSceneSizeTests.Step(form);
        _time += 300;
    }

    public void Hold(int x, int y)
    {
        Down(x, y);
        _touch.SettleHold(_time + TouchGestures.HoldMilliseconds, viewport: s_viewport, sink: form);
        TitleSceneSizeTests.Step(form);
        _touch.Up(1, milliseconds: _time + 600, viewport: s_viewport, sink: form);
        _time += 800;
    }

    public void Swipe(int x, int y)
    {
        Down(x, y);
        _touch.Move(1, x: s_viewport.Left + (x * s_viewport.Scale) + SwipePixels, y: s_viewport.Top + (y * s_viewport.Scale), viewport: s_viewport, sink: form);
        TitleSceneSizeTests.Step(form);
        _touch.Up(1, milliseconds: _time + 150, viewport: s_viewport, sink: form);
        _time += 300;
    }

    private void Down(int x, int y)
        => _touch.Down(1, milliseconds: _time, x: s_viewport.Left + (x * s_viewport.Scale), y: s_viewport.Top + (y * s_viewport.Scale), viewport: s_viewport, sink: form);
}
