using Aow.Game.Host;
using Aow.Platform;
using Assert = Xunit.Assert;

namespace Aow.Game.Tests;

public sealed class ScreenViewTests
{
    // A 1212 by 480 image at twice its size on a 2424 by 1080 phone, with bars of 60 above and below.
    private static readonly DisplayViewport s_viewport = DisplayViewport.Fit(1212, imageHeight: 480, windowWidth: 2424, windowHeight: 1080);

    private readonly ScreenView _view = new();

    [Fact]
    public void WithoutAPinchTheViewIsTheViewport()
    {
        Assert.Equal((0f, 60f, 2424f, 960f), _view.Place(s_viewport));
        Assert.Equal((700f, 300f), _view.ToImage(700, 300));
        Assert.False(_view.Down(finger: 1, x: 700, y: 300, mayPinch: true));
        Assert.False(_view.Move(finger: 1, x: 900, y: 300));
        Assert.False(_view.Up(1));
        Assert.Equal((0, 0), _view.TakePan());
    }

    [Fact]
    public void PinchKeepsTheImagePointUnderTheMidpoint()
    {
        Pinch();
        Assert.InRange(_view.Zoom, 1.99f, 2.01f);
        (float imageX, float imageY) = _view.ToImage(1000, 540);
        Assert.InRange(imageX, 999.9f, 1000.1f);
        Assert.InRange(imageY, 539.9f, 540.1f);
        Assert.InRange(_view.Place(s_viewport).Width, 4824f, 4872f);
    }

    // Issue 824. The glass turns, and the magnified part of the image stays in its middle.
    [Fact]
    public void AnotherSizeKeepsTheImagePointInTheMiddleOfTheGlass()
    {
        DisplayViewport landscape = DisplayViewport.Fit(1133, imageHeight: 744, windowWidth: 2266, windowHeight: 1488);
        DisplayViewport upright = DisplayViewport.Fit(744, imageHeight: 1133, windowWidth: 1488, windowHeight: 2266);
        _view.Follow(landscape);
        _view.Magnify(3, x: 900, y: 800, viewport: landscape);
        (float x, float y) = FromMiddle(landscape);
        foreach (DisplayViewport viewport in (DisplayViewport[])[upright, landscape])
        {
            (float X, float Y) before = _view.ToImage(0, 0);
            (float X, float Y, float Width, float Height) place = _view.Place(viewport);
            // The place alone moves nothing, so a waiting event is still on the old glass.
            Assert.Equal(before, _view.ToImage(0, 0));
            _view.Follow(viewport);
            Assert.Equal(place, _view.Place(viewport));
            (float newX, float newY) = FromMiddle(viewport);
            Assert.InRange(newX, x - 1, x + 1);
            Assert.InRange(newY, y - 1, y + 1);
        }
    }

    private (float X, float Y) FromMiddle(DisplayViewport viewport)
    {
        (float x, float y) = _view.ToImage(viewport.OutputWidth / 2f, viewport.OutputHeight / 2f);
        return (x - (viewport.OutputWidth / 2f), y - (viewport.OutputHeight / 2f));
    }

    [Fact]
    public void ViewStopsAtTheImageAndTheRestMovesTheMap()
    {
        Pinch();
        // The view can move right by about 1000 pixels, and the fingers move further.
        _ = _view.Move(finger: 1, x: 2200, y: 500);
        _ = _view.Move(finger: 2, x: 2600, y: 500);
        _view.Apply(s_viewport);
        (float x, _, _, _) = _view.Place(s_viewport);
        Assert.Equal(0f, x);
        Assert.True(_view.TakePan().X > 0);
        Assert.Equal(0, _view.TakePan().X);
    }

    [Fact]
    public void TwoFingersPanTheMapAtTheWholeImage()
    {
        _ = _view.Down(finger: 1, x: 800, y: 500, mayPinch: true);
        _ = _view.Down(finger: 2, x: 1200, y: 500, mayPinch: true);
        _ = _view.Move(finger: 1, x: 800, y: 540);
        _ = _view.Move(finger: 2, x: 1200, y: 540);
        _view.Apply(s_viewport);
        Assert.True(_view.Up(1));
        Assert.True(_view.Up(2));
        Assert.Equal(1f, _view.Zoom);
        Assert.Equal((0f, 60f, 2424f, 960f), _view.Place(s_viewport));
        Assert.Equal((0, 20), _view.TakePan());
    }

    [Fact]
    public void PinchTogetherShowsTheWholeImageAgain()
    {
        Pinch();
        _ = _view.Move(finger: 1, x: 900, y: 500);
        _ = _view.Move(finger: 2, x: 1100, y: 500);
        _view.Apply(s_viewport);
        _ = _view.Up(1);
        _ = _view.Up(2);
        Assert.Equal((0f, 60f, 2424f, 960f), _view.Place(s_viewport));
    }

    [Fact]
    public void SecondFingerIsIgnoredWhileAButtonIsDown()
    {
        Assert.False(_view.Down(finger: 1, x: 800, y: 500, mayPinch: true));
        Assert.True(_view.Down(finger: 2, x: 1200, y: 500, mayPinch: false));
        Assert.False(_view.Move(finger: 1, x: 100, y: 500));
        Assert.Equal(1f, _view.Zoom);
    }

    [Fact]
    public void KeyboardLiftsALowFieldOnly()
    {
        _view.LiftAbove(top: 20, bottom: 40, s_viewport);
        Assert.Equal((0f, 60f, 2424f, 960f), _view.Place(s_viewport));
        _view.LiftAbove(top: 400, bottom: 420, s_viewport);
        // Row 400 is at 860 on the glass and moves to a tenth of its height, 108.
        Assert.Equal((500f, 860f), _view.ToImage(500, 108));
        _view.Lower();
        Assert.Equal((500f, 108f), _view.ToImage(500, 108));
    }

    // From 400 pixels apart to 800, about the point 1000, 540, which is the middle row.
    // Issue 814. A trackpad gives steps of a factor about the pointer.
    [Fact]
    public void StepsOfAFactorKeepTheImagePointAtTheirPlace()
    {
        (float imageX, float imageY) = _view.ToImage(1000, 540);
        for (int i = 0; i < 20; i++)
        {
            _view.Magnify(1.035f, 1000, 540, s_viewport);
        }

        _view.EndMagnify();
        Assert.InRange(_view.Zoom, 1.98f, 2f);
        (float x, float y) = _view.ToImage(1000, 540);
        Assert.InRange(x, imageX - 1, imageX + 1);
        Assert.InRange(y, imageY - 1, imageY + 1);
        _view.Magnify(100, 1000, 540, s_viewport);
        Assert.Equal(ScreenView.MaximumZoom, _view.Zoom);
    }

    [Fact]
    public void APinchThatEndsCloseToTheWholeImageShowsTheWholeImage()
    {
        _view.Magnify(3, 2000, 900, s_viewport);
        _view.Magnify(0.35f, 2000, 900, s_viewport);
        Assert.InRange(_view.Zoom, 1.04f, 1.06f);
        _view.EndMagnify();
        Assert.Equal((0f, 60f, 2424f, 960f), _view.Place(s_viewport));
        // A smaller image than the whole one does not exist.
        _view.Magnify(0.5f, 2000, 900, s_viewport);
        Assert.Equal((0f, 60f, 2424f, 960f), _view.Place(s_viewport));
    }

    // A finger on the glass holds the end of a pinch back, and its lift brings it. A lost focus does too.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFingerBetweenTheEndOfAPinchLeavesNoSmallZoom(bool lifts)
    {
        _view.Magnify(1.05f, 1000, 540, s_viewport);
        Assert.False(_view.Down(finger: 1, x: 700, y: 300, mayPinch: true));
        _view.EndMagnify();
        Assert.InRange(_view.Zoom, 1.04f, 1.06f);
        if (lifts)
        {
            Assert.False(_view.Up(1));
        }
        else
        {
            _view.ReleaseFingers();
        }

        Assert.Equal((0f, 60f, 2424f, 960f), _view.Place(s_viewport));
    }

    private void Pinch()
    {
        _ = _view.Down(finger: 1, x: 800, y: 540, mayPinch: true);
        _ = _view.Down(finger: 2, x: 1200, y: 540, mayPinch: true);
        for (int step = 1; step <= 200; step++)
        {
            _ = _view.Move(finger: 1, x: 800 - step, y: 540);
            _ = _view.Move(finger: 2, x: 1200 + step, y: 540);
            _view.Apply(s_viewport);
        }
    }
}
