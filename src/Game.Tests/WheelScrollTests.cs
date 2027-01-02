using Aow.Game.Host;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 814. Two fingers on a trackpad and the wheel of a mouse move the map in both directions.</summary>
public sealed class WheelScrollTests
{
    private const int MapX = 100, ListX = 10, RowY = 50, ShiftKey = 1;

    // The output has the image at twice its size.
    private static readonly DisplayViewport s_viewport = new(200, 100, Scale: 2, Left: 0, Top: 0, OutputWidth: 400, OutputHeight: 200);
    // One unit is ten points, and one point is two output pixels, so a unit is ten pixels of the image.
    private static readonly WheelUnit s_unit = new(Points: 10, NotchParts: 1);

    private readonly InputMapper _input = new();
    private readonly ScreenView _view = new();
    private readonly Recorder _recorder = new();
    private readonly WheelScroll _wheel;
    private ulong _time = 1_000;

    public WheelScrollTests() => _wheel = new WheelScroll(_input, unit: s_unit, view: _view);

    [Fact]
    public void FractionsMoveTheMapInBothDirectionsAndLoseNothing()
    {
        for (int i = 0; i < 10; i++)
        {
            Turn(x: -0.25f, y: 0.15f);
        }

        Assert.Equal((25, 15), _recorder.Way);
        Assert.Empty(_recorder.Rolls);
    }

    [Fact]
    public void FingersThatGoRightAndDownBringTheMapAlong()
    {
        // SDL gives a positive x for a scroll to the right, which shows what is there, so the map goes left.
        Turn(x: 0.5f, y: -0.5f);
        Assert.Equal((-5, -5), _recorder.Way);
    }

    // A content that the fingers push down shows what is above, on the map and in a list.
    [Fact]
    public void TheMapAndAListGoTheSameWay()
    {
        Turn(x: -0.5f, y: 1.5f);
        Assert.Equal((5, 15), _recorder.Way);
        Pause();
        Turn(x: 0, y: 1.5f, pointerX: ListX);
        Assert.Equal([(1, ListX, RowY)], _recorder.Rolls);
    }

    // Two fingers reach each part of a magnified picture, and then the map goes on.
    [Fact]
    public void AMagnifiedPictureMovesBeforeTheMap()
    {
        _view.Magnify(2, 0, 0, s_viewport);
        Turn(x: 5.5f, y: -2.5f);
        Assert.Equal((0, 0), _recorder.Way);
        Assert.Equal((-220f, -100f, 800f, 400f), _view.Place(s_viewport));
        // The picture has 45 and 25 pixels left to its end.
        Turn(x: 6.5f, y: -3.5f);
        Assert.Equal((-400f, -200f, 800f, 400f), _view.Place(s_viewport));
        Assert.Equal((-20, -10), _recorder.Way);
        // A list scrolls at any size of the picture.
        Pause();
        Turn(x: 0, y: 1, pointerX: ListX);
        Assert.Equal([(1, ListX, RowY)], _recorder.Rolls);
        Assert.Equal((-400f, -200f, 800f, 400f), _view.Place(s_viewport));
    }

    [Fact]
    public void ANotchMovesThreeHexesAtAnyScale()
    {
        Turn(x: 0, y: -1);
        Assert.Equal((0, -96), _recorder.Way);
        // A tilted wheel.
        Turn(x: 2, y: 0);
        Assert.Equal((-192, -96), _recorder.Way);
    }

    [Fact]
    public void AWholeNumberInAGestureOfATrackpadIsNoNotch()
    {
        Turn(x: 0, y: 0.5f);
        Turn(x: 0, y: 1);
        Assert.Equal((0, 15), _recorder.Way);
        // After a pause the next one is a wheel again.
        Pause();
        Turn(x: 0, y: 1);
        Assert.Equal((0, 111), _recorder.Way);
    }

    [Fact]
    public void ShiftTurnsTheWheelSideways()
    {
        _input.SetModifiers(ShiftKey);
        Turn(x: 0, y: -1);
        // Down with the wheel shows what is to the right.
        Assert.Equal((-96, 0), _recorder.Way);
        // macOS turned the axis itself. It is not turned back.
        Turn(x: 1, y: 0);
        Assert.Equal((-192, 0), _recorder.Way);
        // A tilted wheel stays sideways too.
        Turn(x: -1, y: 0);
        Assert.Equal((-96, 0), _recorder.Way);
    }

    [Fact]
    public void AListTakesTheWheelAsBefore()
    {
        Turn(x: 0.5f, y: 0.5f, pointerX: ListX);
        Turn(x: 0.5f, y: 0.5f, pointerX: ListX);
        Turn(x: 0, y: -1, pointerX: ListX);
        Assert.Equal([(1, ListX, RowY), (-1, ListX, RowY)], _recorder.Rolls);
        Assert.Equal((0, 0), _recorder.Way);
    }

    [Fact]
    public void AGestureThatStartsOnTheMapStaysWithItOverAList()
    {
        Turn(x: 0, y: 0.5f);
        Turn(x: 0, y: 0.5f, pointerX: ListX);
        _time += WheelScroll.GestureMilliseconds - 20;
        Turn(x: 0, y: 0.5f, pointerX: ListX);
        Assert.Equal((0, 15), _recorder.Way);
        Assert.Empty(_recorder.Rolls);

        Pause();
        Turn(x: 0, y: 1, pointerX: ListX);
        Assert.Equal((0, 15), _recorder.Way);
        Assert.Equal([(1, ListX, RowY)], _recorder.Rolls);
    }

    [Fact]
    public void AGestureThatStartsOnAListStaysWithItOverTheMap()
    {
        Turn(x: 0, y: 1, pointerX: ListX);
        Turn(x: 0, y: 1);
        Assert.Equal([(1, ListX, RowY), (1, ListX, RowY)], _recorder.Rolls);
        Assert.Equal((0, 0), _recorder.Way);

        Pause();
        Turn(x: 0, y: 1);
        Assert.Equal((0, 96), _recorder.Way);
    }

    // SDL sends an event of zeros on Linux when the fingers leave the trackpad.
    [Fact]
    public void AnEventOfZerosEndsTheGesture()
    {
        Turn(x: 0, y: 0.5f);
        Turn(x: 0, y: 0);
        Turn(x: 0, y: 1, pointerX: ListX);
        Assert.Equal((0, 5), _recorder.Way);
        Assert.Equal([(1, ListX, RowY)], _recorder.Rolls);
    }

    [Fact]
    public void AnEventOutsideOfThePictureDoesNothing()
    {
        Turn(x: 0.5f, y: 0.5f, pointerX: -1);
        Turn(x: 1, y: 1, pointerX: s_viewport.Width);
        Assert.Equal((0, 0), _recorder.Way);
        Assert.Empty(_recorder.Rolls);
        Assert.Equal(0, _recorder.Questions);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void ADragWithAButtonKeepsTheMapStill(byte button)
    {
        _input.Button(button, down: true, milliseconds: _time, MapX * 2, RowY * 2, s_viewport, sink: _recorder);
        Turn(x: 0.5f, y: 1);
        Assert.Equal((0, 0), _recorder.Way);
        Assert.Equal([(1, MapX, RowY)], _recorder.Rolls);

        _input.Button(button, down: false, milliseconds: _time, MapX * 2, RowY * 2, s_viewport, sink: _recorder);
        Turn(x: 0.5f, y: 0.5f);
        Assert.Equal((-5, 5), _recorder.Way);
    }

    [Fact]
    public void ALostFocusEndsTheGesture()
    {
        Turn(x: 0, y: 0.5f);
        _wheel.Reset();
        Turn(x: 0, y: 1, pointerX: ListX);
        Assert.Equal([(1, ListX, RowY)], _recorder.Rolls);
    }

    [Fact]
    public void AJumpOfACounterStaysInRange()
    {
        Turn(x: 2e9f, y: -2e9f);
        Turn(x: 2e9f, y: -2e9f);
        Assert.InRange(_recorder.Way.X, low: -1_000_000, high: -1_000);
        Assert.InRange(_recorder.Way.Y, low: -1_000_000, high: -1_000);
    }

    // One slow step of two fingers and one notch, in pixels of the image at scale 1 with one pixel for each point.
    [Theory]
    [InlineData("windows", 0.1f, 10)]
    [InlineData("cocoa", 0.5f, 5)]
    [InlineData("uikit", 0.5f, 5)]
    [InlineData("uikit", 1f, 10)]
    [InlineData("wayland", 0.33f, 3)]
    [InlineData("x11", 0.43f, 6)]
    [InlineData("android", 0.3f, 19)]
    [InlineData("windows", 1f, 96)]
    [InlineData("cocoa", 1f, 96)]
    [InlineData("wayland", 1f, 96)]
    [InlineData("x11", 1f, 96)]
    [InlineData("android", 1f, 96)]
    // A wheel with fine notches on Linux: an eighth and a twelfth of a notch.
    [InlineData("wayland", 0.125f, 12)]
    [InlineData("x11", 1 / 12f, 8)]
    public void TheUnitOfEachSystemMovesTheMapAsFarAsTheFingers(string videoDriver, float amount, int distance)
    {
        WheelScroll wheel = new(_input, unit: WheelUnit.Of(videoDriver), view: _view);
        DisplayViewport viewport = new(200, 100, Scale: 1, Left: 0, Top: 0, OutputWidth: 200, OutputHeight: 100);
        wheel.Turn(new WheelTurn(0, amount, MapX, RowY, Milliseconds: 1_000), pixelsPerPoint: 1, viewport, sink: _recorder);
        Assert.Equal((0, distance), _recorder.Way);
    }

    private const int BookX = 60;

    [Fact]
    public void AScrollToTheSideTurnsOnePageWithTheFingers()
    {
        // The fingers go left, 100 pixels in all.
        Swipe(strength: 0.5f, count: 20);
        Assert.Equal([true], _recorder.Pages);
        Pause();
        Swipe(strength: -0.5f, count: 20);
        Assert.Equal([true, false], _recorder.Pages);
        Assert.Empty(_recorder.Rolls);
        Assert.Equal((0, 0), _recorder.Way);
    }

    [Fact]
    public void TheEventsAfterTheFingersLeftTurnNoPage()
    {
        Swipe(strength: 1.5f, count: 15);
        for (float strength = 1.4f; strength > 0.02f; strength *= 0.93f)
        {
            Turn(x: strength, y: 0, pointerX: BookX);
        }

        // The last ones come further apart.
        for (int i = 0; i < 6; i++)
        {
            _time += 90;
            Turn(x: 0.1f, y: 0, pointerX: BookX);
        }

        Assert.Equal([true], _recorder.Pages);
    }

    [Fact]
    public void ANewSwipeInTheEventsOfTheOneBeforeTurnsTheNextPage()
    {
        Swipe(strength: 1.5f, count: 15);
        for (float strength = 1.4f; strength > 0.2f; strength *= 0.9f)
        {
            Turn(x: strength, y: 0, pointerX: BookX);
        }

        Swipe(strength: 1.2f, count: 15);
        Assert.Equal([true, true], _recorder.Pages);
        // Without weak events between them, the time that the fingers need to start again is enough.
        _time += 200;
        Swipe(strength: 1.5f, count: 15);
        Assert.Equal([true, true, true], _recorder.Pages);
        _time += 200;
        Swipe(strength: -1.5f, count: 15);
        Assert.Equal([true, true, true, false], _recorder.Pages);
    }

    [Fact]
    public void ATiltedWheelAndShiftTurnOnePageForEachTurn()
    {
        for (int i = 0; i < 5; i++)
        {
            Turn(x: 1, y: 0, pointerX: BookX);
            _time += 120;
        }

        Assert.Equal([true], _recorder.Pages);
        Pause();
        _input.SetModifiers(ShiftKey);
        Turn(x: 0, y: 1, pointerX: BookX);
        Assert.Equal([true, false], _recorder.Pages);
        Assert.Empty(_recorder.Rolls);
    }

    [Fact]
    public void AWheelWithNotchesGoesToTheBookAsBefore()
    {
        Turn(x: 0, y: -1, pointerX: BookX);
        Turn(x: 0, y: -1, pointerX: BookX);
        Assert.Equal([(-1, BookX, RowY), (-1, BookX, RowY)], _recorder.Rolls);
        Assert.Empty(_recorder.Pages);
    }

    [Fact]
    public void AScrollUpOrDownWithATrackpadTurnsOnePageToo()
    {
        for (int i = 0; i < 40; i++)
        {
            Turn(x: 0, y: -0.5f, pointerX: BookX);
        }

        Assert.Equal([true], _recorder.Pages);
        Assert.Empty(_recorder.Rolls);
    }

    // A text in a book takes the way down, and a little to the side on that way turns no page.
    [Fact]
    public void ATextInABookScrollsAndTurnsByTheLongerWay()
    {
        _recorder.BookTarget = FingerDragTarget.List;
        for (int i = 0; i < 20; i++)
        {
            Turn(x: 0.3f, y: -0.5f, pointerX: BookX);
        }

        Assert.Empty(_recorder.Pages);
        Assert.Equal(10, _recorder.Rolls.Count);
        Pause();
        _recorder.Rolls.Clear();
        for (int i = 0; i < 20; i++)
        {
            Turn(x: 0.5f, y: -0.3f, pointerX: BookX);
        }

        Assert.Equal([true], _recorder.Pages);
        Assert.Empty(_recorder.Rolls);
    }

    private void Swipe(float strength, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Turn(x: strength, y: 0.05f, pointerX: BookX);
        }
    }

    private void Pause() => _time += WheelScroll.GestureMilliseconds + 1;

    private void Turn(float x, float y, int pointerX = MapX)
    {
        _time += 10;
        _wheel.Turn(new WheelTurn(x, y, pointerX * s_viewport.Scale, RowY * s_viewport.Scale, Milliseconds: _time), pixelsPerPoint: 2, s_viewport, sink: _recorder);
    }

    // A list at the left, a book beside it, and then the map.
    private sealed class Recorder : IDisplayEvents
    {
        public (int X, int Y) Way { get; private set; }
        public List<(int Steps, int X, int Y)> Rolls { get; } = [];
        public int Questions { get; private set; }
        public List<bool> Pages { get; } = [];
        public FingerDragTarget BookTarget { get; set; }

        public FingerDrag DragAt(int x, int y)
        {
            Questions++;
            return x switch
            {
                < BookX => new FingerDrag(FingerDragTarget.List, StepHeight: 20),
                < MapX => new FingerDrag(BookTarget, TurnsPages: true),
                _ => new FingerDrag(FingerDragTarget.Map),
            };
        }

        public void TurnPage(bool isForward, int x, int y)
        {
            Assert.Equal((BookX, RowY), (x, y));
            Pages.Add(isForward);
        }

        public void Pan(int x, int y) => Way = (Way.X + x, Way.Y + y);

        public void MouseWheel(int steps, ShiftStates shift, int x, int y) => Rolls.Add((steps, x, y));
    }
}
