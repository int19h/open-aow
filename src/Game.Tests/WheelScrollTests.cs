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

    private static readonly DisplayViewport s_smallViewport = new(200, 100, Scale: 1, Left: 0, Top: 0, OutputWidth: 200, OutputHeight: 100);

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

    // One whole number can be of fingers too, so the first one moves the map only as far as fingers go.
    [Fact]
    public void ANotchMovesThreeHexesAtAnyScale()
    {
        Turn(x: 0, y: -1);
        Assert.Equal((0, -10), _recorder.Way);
        // A tilted wheel.
        Turn(x: 2, y: 0);
        Assert.Equal((-192, -10), _recorder.Way);
        // The device is known from the gesture before.
        Pause();
        Turn(x: 0, y: -1);
        Assert.Equal((-192, -106), _recorder.Way);
    }

    [Fact]
    public void AWholeNumberInAGestureOfATrackpadIsNoNotch()
    {
        Turn(x: 0, y: 1);
        Turn(x: 0, y: 0.5f);
        Turn(x: 0, y: 1);
        Turn(x: 0, y: 1);
        Assert.Equal((0, 35), _recorder.Way);
        // The gesture after it opens with a whole number too.
        Pause();
        Turn(x: 0, y: 1);
        Turn(x: 0, y: 1.1f);
        Assert.Equal((0, 56), _recorder.Way);
    }

    // The steps of a trackpad lie on the grid of its driver: fifteenths of an increment on X11 and points on Wayland.
    [Theory]
    [InlineData("x11", 1 / 15f, 20, 13)]
    [InlineData("wayland", 0.1f, 20, 20)]
    [InlineData("wayland", 0.5f, 10, 50)]
    [InlineData("wayland", 0.2f, 10, 20)]
    [InlineData("cocoa", 0.3f, 10, 30)]
    public void StepsOnTheGridOfATrackpadNeverJump(string videoDriver, float amount, int count, int distance)
    {
        WheelScroll wheel = new(_input, unit: WheelUnit.Find(videoDriver)!.Value, view: _view);
        for (int i = 0; i < count; i++)
        {
            wheel.Turn(new WheelTurn(0, amount, MapX, RowY, Milliseconds: 1_000 + ((ulong)i * 10)), pixelsPerPoint: 1, viewport: s_smallViewport, sink: _recorder);
        }

        Assert.InRange(_recorder.Way.Y, low: distance - 1, high: distance);
    }

    [Fact]
    public void ShiftTurnsTheWheelSideways()
    {
        Turn(x: 0, y: -1, pointerX: ListX);
        Pause();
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

    // A list closes under the fingers. The events after they left move nothing, and the next second asks again.
    [Fact]
    public void AGestureWhoseWindowIsGoneWaits()
    {
        Turn(x: 0, y: 1, pointerX: ListX);
        _recorder.Place = GesturePlace.WindowGone;
        for (int i = 0; i < 20; i++)
        {
            _time += 40;
            Turn(x: 0, y: 0.5f);
            // The place is not asked again, also when a window is there again.
            _recorder.Place = GesturePlace.Same;
        }

        Assert.Equal((0, 0), _recorder.Way);
        _ = Assert.Single(_recorder.Rolls);
        for (int i = 0; i < 10; i++)
        {
            _time += 40;
            Turn(x: 0, y: 0.5f);
        }

        Assert.Equal((0, 45), _recorder.Way);
        Assert.Equal(2, _recorder.Questions);
    }

    [Fact]
    public void APauseAfterTheWindowIsGoneAsksAgain()
    {
        Turn(x: 0, y: 1, pointerX: ListX);
        _recorder.Place = GesturePlace.WindowGone;
        Turn(x: 0, y: 0.5f);
        _recorder.Place = GesturePlace.Same;
        Pause();
        Turn(x: 0, y: 0.5f);
        Assert.Equal((0, 5), _recorder.Way);
    }

    [Fact]
    public void AnotherSceneAsksAtOnce()
    {
        Turn(x: 0, y: 1, pointerX: ListX);
        _recorder.Place = GesturePlace.SceneChanged;
        Turn(x: 0, y: 0.5f);
        Assert.Equal((0, 5), _recorder.Way);
        _ = Assert.Single(_recorder.Rolls);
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

    // Steps of one size, in pixels of the image at scale 1 with one pixel for each point: the first, and the next one.
    [Theory]
    [InlineData("windows", 0.1f, 10, 10)]
    [InlineData("cocoa", 0.5f, 5, 5)]
    [InlineData("uikit", 0.5f, 5, 5)]
    [InlineData("uikit", 1f, 10, 10)]
    [InlineData("wayland", 0.4f, 4, 4)]
    [InlineData("x11", 0.4f, 4, 4)]
    [InlineData("android", 0.25f, 16, 16)]
    // The notches of a wheel.
    [InlineData("windows", 1f, 96, 96)]
    [InlineData("cocoa", 1f, 10, 96)]
    [InlineData("wayland", 1f, 10, 96)]
    [InlineData("x11", 1f, 10, 96)]
    [InlineData("android", 1f, 64, 96)]
    // A wheel with fine steps: eighths of a notch on Linux, and a quarter on Windows.
    [InlineData("wayland", 0.125f, 1, 12)]
    [InlineData("x11", 0.375f, 3, 36)]
    [InlineData("windows", 0.25f, 25, 25)]
    // A driver that is not known goes the short way.
    [InlineData("kmsdrm", 0.5f, 5, 5)]
    [InlineData(null, 1f, 10, 96)]
    public void TheUnitOfEachSystemMovesTheMapAsFarAsTheFingers(string? videoDriver, float amount, int first, int next)
    {
        WheelScroll wheel = new(_input, unit: WheelUnit.Find(videoDriver) ?? WheelUnit.Unknown, view: _view);
        WheelTurn turn = new(0, amount, MapX, RowY, Milliseconds: 1_000);
        wheel.Turn(turn, pixelsPerPoint: 1, viewport: s_smallViewport, sink: _recorder);
        Assert.Equal((0, first), _recorder.Way);
        wheel.Turn(turn, pixelsPerPoint: 1, viewport: s_smallViewport, sink: _recorder);
        Assert.InRange(_recorder.Way.Y, low: first + next, high: first + next + 1);
    }

    // SDL gives a scroll on X11 the time of the X server in milliseconds. A wheel that X11 sends as a button has the time of SDL.
    [Fact]
    public void AnEventOfX11HasItsTimeInMilliseconds()
    {
        Assert.Equal(123_456ul, TimeOf("x11", eventTime: 123_456));
        Assert.Equal(6_000ul, TimeOf("x11", eventTime: 6_000_000_000));
        Assert.Equal(5_000ul, TimeOf("wayland", eventTime: 5_000_000_000));
    }

    // The events of one swipe, 8 milliseconds apart. They can wait for a slow frame, and the pump can take them in
    // two parts a quarter of a second apart. Their own time counts, so that changes nothing.
    [Theory]
    [InlineData("x11", 1)]
    [InlineData("wayland", 1_000_000)]
    public void ASwipeThatWaitsForASlowFrameTurnsOnePage(string videoDriver, int unitsPerMillisecond)
    {
        for (int i = 0; i < 70; i++)
        {
            TurnAt(videoDriver, eventTime: (50_000ul + ((ulong)i * 8)) * (ulong)unitsPerMillisecond);
        }

        Assert.Equal([true], _recorder.Pages);
    }

    // Two swipes in one pump are still two.
    [Fact]
    public void TwoSwipesInOneSlowFrameTurnTwoPages()
    {
        for (int i = 0; i < 40; i++)
        {
            TurnAt("x11", eventTime: 50_000ul + ((ulong)i * 8) + (i < 20 ? 0ul : 400ul));
        }

        Assert.Equal([true, true], _recorder.Pages);
    }

    // The time of the X server starts again after 49 days. An older event by a few milliseconds is no new start.
    [Fact]
    public void ATimeThatStartsAgainEndsTheGesture()
    {
        TurnAt("x11", eventTime: uint.MaxValue - 20, pointerX: ListX);
        TurnAt("x11", eventTime: uint.MaxValue - 25, pointerX: MapX);
        Assert.Equal((0, 0), _recorder.Way);
        TurnAt("x11", eventTime: 10, pointerX: MapX);
        Assert.Equal((-6, 0), _recorder.Way);
    }

    private void TurnAt(string videoDriver, ulong eventTime, int pointerX = BookX)
    {
        _time = TimeOf(videoDriver, eventTime) - 10;
        Turn(x: 0.6f, y: 0, pointerX: pointerX);
    }

    private static ulong TimeOf(string videoDriver, ulong eventTime) => WheelUnit.Find(videoDriver)!.Value.Milliseconds(eventTime);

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
        for (float strength = 1.4f; strength > 0.15f; strength *= 0.96f)
        {
            Turn(x: strength, y: 0, pointerX: BookX);
        }

        // A hand needs some time to get fast.
        Swipe(strength: 0.3f, count: 5);
        Swipe(strength: 0.7f, count: 6);
        Swipe(strength: 1.3f, count: 15);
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

    // One swipe that gets weak for a moment, as the reviewer of issue 814 had it.
    [Fact]
    public void AnUnevenSwipeTurnsOnePage()
    {
        Push(strength: 0.6f, count: 10);
        Push(strength: 0.1f, count: 10);
        Push(strength: 0.6f, count: 15);
        FadeOut(strength: 0.6f, milliseconds: 1_000);
        Assert.Equal([true], _recorder.Pages);
    }

    [Fact]
    public void ASwipeThatWaitsBeforeThePageTurnsOnePage()
    {
        Push(strength: 0.5f, count: 7);
        Push(strength: 0.01f, count: 30);
        Assert.Empty(_recorder.Pages);
        Push(strength: 0.5f, count: 20);
        Assert.Equal([true], _recorder.Pages);
    }

    // The accepted loss: a second swipe that is gentler than the first counts as events of the first.
    [Fact]
    public void AGentlerSwipeInTheEventsOfTheOneBeforeIsLost()
    {
        Push(strength: 1.2f, count: 10);
        FadeOut(strength: 1.2f, milliseconds: 500);
        Push(strength: 0.4f, count: 15);
        FadeOut(strength: 0.4f, milliseconds: 1_000);
        Assert.Equal([true], _recorder.Pages);
        Pause();
        Push(strength: 0.4f, count: 15);
        Assert.Equal([true, true], _recorder.Pages);
    }

    // Events 8 milliseconds apart, as of a trackpad on a Mac.
    private void Push(float strength, int count)
    {
        for (int i = 0; i < count; i++)
        {
            TurnAfter(milliseconds: 8, x: strength);
        }
    }

    private void FadeOut(float strength, int milliseconds)
    {
        for (int time = 8; time < milliseconds; time += 8)
        {
            TurnAfter(milliseconds: 8, x: strength * MathF.Exp(-time / 325f));
        }
    }

    // The way up and down is the one of a wheel for every device. The book turns a page for a whole step.
    [Fact]
    public void AScrollUpOrDownGoesToTheBookAsBefore()
    {
        for (int i = 0; i < 4; i++)
        {
            // A wheel with fine steps gives a quarter of a notch.
            Turn(x: 0, y: -0.25f, pointerX: BookX);
        }

        Assert.Equal([(-1, BookX, RowY)], _recorder.Rolls);
        Assert.Empty(_recorder.Pages);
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

    private void TurnAfter(int milliseconds, float x)
    {
        _time += (ulong)milliseconds - 10;
        Turn(x, y: 0, pointerX: BookX);
    }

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

        // What the next questions about the place of a gesture find.
        public GesturePlace Place { get; set; }

        public Func<GesturePlace> WatchPlace(int x, int y)
        {
            // A new gesture starts in the scene that is there.
            Place = GesturePlace.Same;
            return () => Place;
        }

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
