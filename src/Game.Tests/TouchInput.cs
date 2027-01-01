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

    /// <summary>A finger that goes from the first place over the others and lifts at the last one.</summary>
    public void Drag(params ReadOnlySpan<(int X, int Y)> places)
    {
        Down(places[0].X, places[0].Y);
        foreach ((int x, int y) in places[1..])
        {
            Move(x, y);
        }

        _touch.Up(1, milliseconds: _time + 150, viewport: s_viewport, sink: form);
        TitleSceneSizeTests.Step(form);
        _time += 300;
    }

    /// <summary>The same with a second finger that comes down and goes its own way in the middle.</summary>
    public void DragWithAnotherFinger((int X, int Y) start, (int X, int Y) end, (int X, int Y) other)
    {
        Down(start.X, start.Y);
        Move(end.X, end.Y);
        _touch.Down(2, milliseconds: _time + 100, x: OnGlass(other).X, y: OnGlass(other).Y, viewport: s_viewport, sink: form);
        _touch.Move(2, x: OnGlass(start).X, y: OnGlass(start).Y, viewport: s_viewport, sink: form);
        TitleSceneSizeTests.Step(form);
        _touch.Up(2, milliseconds: _time + 120, viewport: s_viewport, sink: form);
        _touch.Up(1, milliseconds: _time + 150, viewport: s_viewport, sink: form);
        TitleSceneSizeTests.Step(form);
        _time += 300;
    }

    private void Move(int x, int y)
    {
        _touch.Move(1, x: OnGlass((x, y)).X, y: OnGlass((x, y)).Y, viewport: s_viewport, sink: form);
        TitleSceneSizeTests.Step(form);
    }

    private static (float X, float Y) OnGlass((int X, int Y) place)
        => (s_viewport.Left + (place.X * s_viewport.Scale), s_viewport.Top + (place.Y * s_viewport.Scale));

    private void Down(int x, int y)
        => _touch.Down(1, milliseconds: _time, x: s_viewport.Left + (x * s_viewport.Scale), y: s_viewport.Top + (y * s_viewport.Scale), viewport: s_viewport, sink: form);
}
