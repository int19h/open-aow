using Aow.Platform;
using Assert = Xunit.Assert;

namespace Aow.Game.Tests;

public sealed class TrackpadPinchTests
{
    // X11 and Wayland count from the start of the pinch, and the others from the event before.
    [Theory]
    [InlineData("wayland", 1.2f, 1.5f, 3f, 0.75f)]
    [InlineData("x11", 1.2f, 1.5f, 3f, 0.75f)]
    [InlineData("cocoa", 1.2f, 1.25f, 2f, 0.25f)]
    [InlineData("android", 1.2f, 1.25f, 2f, 0.25f)]
    public void TheFactorsOfAPinchAreStepsOnEachSystem(string videoDriver, float first, float second, float third, float fourth)
    {
        TrackpadPinch pinch = new(videoDriver);
        for (int i = 0; i < 2; i++)
        {
            // The second pinch starts from 1 again.
            pinch.Begin(hasFingers: false);
            Assert.Equal(1.2f, pinch.Update(first)!.Value, tolerance: 0.001f);
            Assert.Equal(1.25f, pinch.Update(second)!.Value, tolerance: 0.001f);
            Assert.Equal(2f, pinch.Update(third)!.Value, tolerance: 0.001f);
            Assert.Equal(0.25f, pinch.Update(fourth)!.Value, tolerance: 0.001f);
            Assert.True(pinch.End());
        }
    }

    // A start can come twice. The system goes on to count from the first one.
    [Theory]
    [InlineData("wayland", 1.6f / 1.5f)]
    [InlineData("cocoa", 1.6f)]
    public void ASecondStartWithoutAnEndGoesOn(string videoDriver, float factor)
    {
        TrackpadPinch pinch = new(videoDriver);
        pinch.Begin(hasFingers: false);
        _ = pinch.Update(1.5f);
        pinch.Begin(hasFingers: false);
        Assert.Equal(factor, pinch.Update(1.6f)!.Value, tolerance: 0.001f);
    }

    [Fact]
    public void APinchOfFingersOnTheGlassAndANumberThatIsNoScaleGiveNothing()
    {
        TrackpadPinch pinch = new("android");
        Assert.Null(pinch.Update(2));
        pinch.Begin(hasFingers: true);
        Assert.Null(pinch.Update(2));
        Assert.False(pinch.End());
        pinch.Begin(hasFingers: false);
        Assert.All((float[])[0, -1, float.NaN, float.PositiveInfinity], scale => Assert.Null(pinch.Update(scale)));
        Assert.Equal(2, pinch.Update(2));
    }
}
