using Aow.Game.Host;
using Aow.Platform;
using Assert = Xunit.Assert;

namespace Aow.Game.Tests;

public sealed class TouchGesturesTests
{
    // A 1212 by 480 image at twice its size on a 2424 by 1080 phone, with bars of 60 above and below.
    private static readonly DisplayViewport s_viewport = DisplayViewport.Fit(1212, imageHeight: 480, windowWidth: 2424, windowHeight: 1080);

    private readonly Recorder _recorder = new();
    private readonly TouchGestures _touch = new(new InputMapper());

    // Issue 814. The page goes with the finger, and one finger turns one page.
    [Theory]
    [InlineData(-1, "forward", FingerDragTarget.Mouse)]
    [InlineData(1, "back", FingerDragTarget.Mouse)]
    [InlineData(-1, "forward", FingerDragTarget.List)]
    public void ASwipeToTheSideTurnsOnePageOfABook(int side, string page, FingerDragTarget target)
    {
        _recorder.Drag = new FingerDrag(target, StepHeight: 20, TurnsPages: true);
        _touch.Down(finger: 7, milliseconds: 1_000, x: 401, y: 261, s_viewport, sink: _recorder);
        // 30 pixels of the image are not enough yet.
        _touch.Move(finger: 7, x: 401 + (side * 60), y: 271, s_viewport, sink: _recorder);
        Assert.Equal("move 200,100|at 200,100|move -1,-1", _recorder.Take());
        _touch.Move(finger: 7, x: 401 + (side * 80), y: 281, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 401 + (side * 300), y: 281, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 401 - (side * 100), y: 281, s_viewport, sink: _recorder);
        Pump(_touch, milliseconds: 3_000, s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 3_100, s_viewport, sink: _recorder);
        Assert.Equal($"page {page} 200,100", _recorder.Take());
        Assert.False(_touch.ContactActive);
    }

    // The first step is to the side, and then the finger goes down. It does what it did before books had swipes.
    [Theory]
    [InlineData(FingerDragTarget.Mouse, "down Left 200,100|move 215,200|move 215,205|up Left 215,205")]
    [InlineData(FingerDragTarget.List, "wheel 5 200,100")]
    public void AFingerThatTurnsDownOverABookDragsAndScrolls(FingerDragTarget target, string calls)
    {
        _recorder.Drag = new FingerDrag(target, StepHeight: 20, TurnsPages: true);
        _touch.Down(finger: 7, milliseconds: 1_000, x: 401, y: 261, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 431, y: 281, s_viewport, sink: _recorder);
        Assert.Equal("move 200,100|at 200,100|move -1,-1", _recorder.Take());
        _touch.Move(finger: 7, x: 431, y: 461, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 431, y: 471, s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 1_300, s_viewport, sink: _recorder);
        Assert.Equal(calls, _recorder.Take());
    }

    [Fact]
    public void AFingerThatGoesDownOverABookDragsAndScrollsAsBefore()
    {
        _recorder.Drag = new FingerDrag(FingerDragTarget.Mouse, TurnsPages: true);
        _touch.Down(finger: 7, milliseconds: 1_000, x: 401, y: 261, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 421, y: 361, s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 1_100, s_viewport, sink: _recorder);
        Assert.Equal("move 200,100|at 200,100|down Left 200,100|move 210,150|up Left 210,150", _recorder.Take());

        _recorder.Drag = new FingerDrag(FingerDragTarget.List, StepHeight: 20, TurnsPages: true);
        _touch.Down(finger: 7, milliseconds: 2_000, x: 401, y: 261, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 421, y: 361, s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 2_100, s_viewport, sink: _recorder);
        Assert.Equal("move 200,100|at 200,100|move -1,-1|wheel 2 200,100", _recorder.Take());
    }

    [Fact]
    public void TapClicksLeftAndReleasesAtTheNextPump()
    {
        Tap(1000);
        Assert.Equal("move 200,100|down Left 200,100", _recorder.Take());
        Pump(_touch, milliseconds: 1090, s_viewport, sink: _recorder);
        Assert.Equal("up Left 200,100", _recorder.Take());
        Assert.Equal((401f, 261f), _touch.Pointer);
    }

    [Fact]
    public void HoldPressesRightUntilTheFingerLifts()
    {
        _touch.Down(finger: 7, milliseconds: 1000, x: 401, y: 261, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 410, y: 265, s_viewport, sink: _recorder);
        Pump(_touch, milliseconds: 1449, s_viewport, sink: _recorder);
        Assert.Equal("move 200,100", _recorder.Take());
        Pump(_touch, milliseconds: 1450, s_viewport, sink: _recorder);
        Pump(_touch, milliseconds: 1480, s_viewport, sink: _recorder);
        Assert.Equal("down Right 200,100", _recorder.Take());
        _touch.Up(finger: 7, milliseconds: 2000, s_viewport, sink: _recorder);
        Pump(_touch, milliseconds: 2030, s_viewport, sink: _recorder);
        Assert.Equal("up Right 200,100", _recorder.Take());
    }

    [Fact]
    public void DragPressesLeftWhereTheFingerStarted()
    {
        _touch.Down(finger: 7, milliseconds: 1000, x: 401, y: 261, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 601, y: 361, s_viewport, sink: _recorder);
        Pump(_touch, milliseconds: 3000, s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 3100, s_viewport, sink: _recorder);
        Assert.Equal("move 200,100|down Left 200,100|move 300,150|up Left 300,150", _recorder.Take());
    }

    [Fact]
    public void CancellingADragOrHoldReleasesOutsideTheImage()
    {
        _touch.Down(7, milliseconds: 1_000, x: 401, y: 261, viewport: s_viewport, sink: _recorder);
        _touch.Move(7, x: 601, y: 361, viewport: s_viewport, sink: _recorder);
        _touch.Cancel(7, milliseconds: 1_200, viewport: s_viewport, sink: _recorder);
        Assert.Equal("move 200,100|down Left 200,100|move 300,150|up Left -1,-1", _recorder.Take());

        _touch.Down(8, milliseconds: 2_000, x: 401, y: 261, viewport: s_viewport, sink: _recorder);
        _touch.SettleHold(2_450, viewport: s_viewport, sink: _recorder);
        _touch.Cancel(8, milliseconds: 2_500, viewport: s_viewport, sink: _recorder);
        Assert.Equal("move 200,100|down Right 200,100|up Right -1,-1", _recorder.Take());
    }

    [Fact]
    public void TwoNearbyTapsAreADoubleClick()
    {
        Tap(1000);
        Pump(_touch, milliseconds: 1090, s_viewport, sink: _recorder);
        _ = _recorder.Take();
        Tap(1300, x: 440, y: 290);
        Assert.Equal("move 220,115|move 200,100|double 200,100|down Left 200,100", _recorder.Take());
        Pump(_touch, milliseconds: 1390, s_viewport, sink: _recorder);
        _ = _recorder.Take();
        Tap(2_500, x: 440, y: 290);
        Assert.Equal("move 220,115|down Left 220,115", _recorder.Take());
    }

    [Fact]
    public void FourQuickTapsMakeTwoSeparatePairs()
    {
        Tap(1_000);
        Tap(1_300);
        Pump(_touch, milliseconds: 1_390, viewport: s_viewport, sink: _recorder);
        _ = _recorder.Take();
        Tap(1_600, x: 440, y: 290);
        Assert.Equal("move 220,115|down Left 220,115", _recorder.Take());
        Pump(_touch, milliseconds: 1_690, viewport: s_viewport, sink: _recorder);
        _ = _recorder.Take();
        Tap(1_900);
        Assert.Equal("move 200,100|move 220,115|double 220,115|down Left 220,115", _recorder.Take());
    }

    [Theory]
    [InlineData(FingerDragTarget.Mouse)]
    [InlineData(FingerDragTarget.Map)]
    [InlineData(FingerDragTarget.List)]
    public void ADragBreaksThePairEvenAtTheSamePoint(FingerDragTarget target)
    {
        _recorder.Drag = new FingerDrag(target, StepHeight: 20);
        Tap(1_000);
        _touch.Down(7, milliseconds: 1_100, x: 401, y: 261, viewport: s_viewport, sink: _recorder);
        _touch.Move(7, x: 501, y: 261, viewport: s_viewport, sink: _recorder);
        _touch.Up(7, milliseconds: 1_200, viewport: s_viewport, sink: _recorder);
        Assert.DoesNotContain("double", _recorder.Take());
        Tap(1_300, x: 440, y: 290);
        Assert.Equal("move 220,115|down Left 220,115", _recorder.Take());
        Tap(1_400);
        Assert.Equal("up Left 220,115|move 200,100|move 220,115|double 220,115|down Left 220,115", _recorder.Take());
    }

    [Fact]
    public void ATapThenADragOnTheSamePlaceSendsNoDouble()
    {
        Tap(1_000);
        Pump(_touch, milliseconds: 1_090, viewport: s_viewport, sink: _recorder);
        _ = _recorder.Take();
        _recorder.Drag = new FingerDrag(FingerDragTarget.Mouse, StepHeight: 20);
        _touch.Down(finger: 7, milliseconds: 1_200, x: 401, y: 261, viewport: s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 601, y: 261, viewport: s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 1_300, viewport: s_viewport, sink: _recorder);
        Assert.False(_recorder.PressedDouble);
        string log = _recorder.Take();
        Assert.Contains("down Left", log);
        Assert.DoesNotContain("double", log);
    }

    [Fact]
    public void ACancelledFingerBreaksThePair()
    {
        Tap(1_000);
        _touch.Down(7, milliseconds: 1_200, x: 401, y: 261, viewport: s_viewport, sink: _recorder);
        _touch.Cancel(7, milliseconds: 1_250, viewport: s_viewport, sink: _recorder);
        _ = _recorder.Take();
        Tap(1_400, x: 440, y: 290);
        Assert.Equal("move 220,115|down Left 220,115", _recorder.Take());
    }

    [Fact]
    public void AHoldBreaksThePair()
    {
        _touch.Down(7, milliseconds: 1_000, x: 401, y: 261, viewport: s_viewport, sink: _recorder);
        _touch.Up(7, milliseconds: 1_010, viewport: s_viewport, sink: _recorder);
        _touch.Down(7, milliseconds: 1_020, x: 401, y: 261, viewport: s_viewport, sink: _recorder);
        _touch.SettleHold(1_470, viewport: s_viewport, sink: _recorder);
        _touch.Up(7, milliseconds: 1_480, viewport: s_viewport, sink: _recorder);
        _ = _recorder.Take();
        Tap(1_500, x: 440, y: 290);
        Assert.Equal("move 220,115|down Left 220,115", _recorder.Take());
    }

    // Issue 721. A second tap inside the double-tap radius clicks where the first tap was.
    // Travel is measured from where this finger came down, so one more pixel stays a tap.
    // The double token is the place the receiver holds when that click arrives.
    [Theory]
    [InlineData(1f, FingerDragTarget.Map)]
    [InlineData(1f, FingerDragTarget.List)]
    [InlineData(1f, FingerDragTarget.Mouse)]
    [InlineData(2f, FingerDragTarget.Map)]
    [InlineData(2f, FingerDragTarget.List)]
    [InlineData(2f, FingerDragTarget.Mouse)]
    public void ASecondTapMeasuresMovementFromWhereTheFingerCameDown(float magnification, FingerDragTarget target)
    {
        _touch.Magnification = magnification;
        _recorder.Drag = target == FingerDragTarget.List ? new FingerDrag(target, StepHeight: 20) : new FingerDrag(target);
        const float firstX = 401;
        const float firstY = 261;
        Tap(1000, x: firstX, y: firstY);
        Pump(_touch, milliseconds: 1090, viewport: s_viewport, sink: _recorder);
        _ = _recorder.Take();

        float slop = Math.Max(8, s_viewport.OutputWidth / 100f) / magnification;
        float secondX = firstX + (slop * 2);
        _touch.Down(finger: 7, milliseconds: 1400, x: secondX, y: firstY, viewport: s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: secondX + 1, y: firstY, viewport: s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 1460, viewport: s_viewport, sink: _recorder);

        (int cameDownX, int cameDownY, _) = s_viewport.Map(secondX, firstY);
        (int clickX, int clickY, _) = s_viewport.Map(firstX, firstY);
        Assert.Equal($"move {cameDownX},{cameDownY}|move {clickX},{clickY}|double {clickX},{clickY}|down Left {clickX},{clickY}", _recorder.Take());
    }

    [Fact]
    public void FingerHeldAtTheEdgeScrollsAndItsLiftEndsTheScroll()
    {
        _touch.Down(finger: 7, milliseconds: 1000, x: 0, y: 500, s_viewport, sink: _recorder);
        Pump(_touch, milliseconds: 3000, s_viewport, sink: _recorder);
        Assert.Equal("move 0,220", _recorder.Take());
        Assert.Equal((0f, 500f), _touch.Pointer);
        _touch.Up(finger: 7, milliseconds: 3100, s_viewport, sink: _recorder);
        Pump(_touch, milliseconds: 3130, s_viewport, sink: _recorder);
        Assert.Equal("move -1,-1", _recorder.Take());
        Assert.Null(_touch.Pointer);
    }

    [Fact]
    public void SecondFingerAndACancelledTouchClickNothing()
    {
        _touch.Down(finger: 7, milliseconds: 1000, x: 401, y: 261, s_viewport, sink: _recorder);
        _touch.Down(finger: 8, milliseconds: 1010, x: 900, y: 600, s_viewport, sink: _recorder);
        _touch.Up(finger: 8, milliseconds: 1020, s_viewport, sink: _recorder);
        _touch.Cancel(finger: 7, milliseconds: 1030, s_viewport, sink: _recorder);
        Pump(_touch, milliseconds: 3000, s_viewport, sink: _recorder);
        Assert.Equal("move 200,100", _recorder.Take());
    }

    [Fact]
    public void AFingerOnTheMapMovesItAndPressesNothing()
    {
        _recorder.Drag = new FingerDrag(FingerDragTarget.Map);
        _touch.Down(finger: 7, milliseconds: 1000, x: 401, y: 261, s_viewport, sink: _recorder);
        // Within the tolerance of a tap.
        _touch.Move(finger: 7, x: 405, y: 261, s_viewport, sink: _recorder);
        Assert.Equal("move 200,100", _recorder.Take());
        _touch.Move(finger: 7, x: 501, y: 262, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 501, y: 263, s_viewport, sink: _recorder);
        // A finger that scrolls to the edge does not start the scroll at the edge too.
        _touch.Move(finger: 7, x: 0, y: 263, s_viewport, sink: _recorder);
        Assert.True(_touch.IsActive);
        Assert.Null(_touch.Pointer);
        Pump(_touch, milliseconds: 5000, s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 5100, s_viewport, sink: _recorder);
        Pump(_touch, milliseconds: 5130, s_viewport, sink: _recorder);
        Assert.Equal("at 200,100|move -1,-1|pan 50,0|pan 0,1|pan -250,0", _recorder.Take());
    }

    [Fact]
    public void AFingerOnAListRollsTheWheelOneStepForEachRow()
    {
        _recorder.Drag = new FingerDrag(FingerDragTarget.List, StepHeight: 20);
        _touch.Down(finger: 7, milliseconds: 1000, x: 401, y: 261, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 401, y: 221, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 700, y: 200, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 700, y: 181, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 700, y: 301, s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 2000, s_viewport, sink: _recorder);
        // Every step goes to the list where the finger started.
        Assert.Equal("move 200,100|at 200,100|move -1,-1|wheel -1 200,100|wheel -1 200,100|wheel 3 200,100", _recorder.Take());
    }

    // Another application takes the screen in the middle of a gesture, so the finger never lifts for this one.
    [Theory]
    [InlineData(true, "up Left -1,-1")]
    [InlineData(false, "up Right -1,-1")]
    public void TheLossOfTheFocusReleasesTheHeldButtonOnce(bool drags, string released)
    {
        InputMapper input = new();
        TouchGestures touch = new(input, isPhone: true);
        touch.Down(finger: 7, milliseconds: 1000, x: 401, y: 261, s_viewport, sink: _recorder);
        if (drags)
        {
            touch.Move(finger: 7, x: 601, y: 361, s_viewport, sink: _recorder);
        }

        Pump(touch, milliseconds: 2000, s_viewport, sink: _recorder);
        _ = _recorder.Take();
        input.ReleaseButtons(_recorder);
        input.Reset();
        touch.Reset();
        Assert.Equal(released, _recorder.Take());
        input.ReleaseButtons(_recorder);
        touch.Up(finger: 7, milliseconds: 2100, s_viewport, sink: _recorder);
        Pump(touch, milliseconds: 2130, s_viewport, sink: _recorder);
        Assert.Equal("", _recorder.Take());
    }

    [Fact]
    public void TheLossOfTheFocusReleasesBothButtonsOfTheMouse()
    {
        InputMapper input = new();
        input.Button(1, down: true, milliseconds: 1000, 401, 261, s_viewport, sink: _recorder);
        input.Button(3, down: true, milliseconds: 1010, 401, 261, s_viewport, sink: _recorder);
        _ = _recorder.Take();
        input.ReleaseButtons(_recorder);
        Assert.Equal("up Left -1,-1|up Right -1,-1", _recorder.Take());
    }

    [Fact]
    public void ASecondFingerTurnsAScrollIntoAPinch()
    {
        _recorder.Drag = new FingerDrag(FingerDragTarget.Map);
        _touch.Down(finger: 7, milliseconds: 1000, x: 401, y: 261, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 501, y: 261, s_viewport, sink: _recorder);
        Assert.True(_touch.CanYield);
        _touch.Yield(s_viewport, sink: _recorder);
        _ = _recorder.Take();
        _touch.Move(finger: 7, x: 601, y: 261, s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 1500, s_viewport, sink: _recorder);
        Assert.Equal("", _recorder.Take());
    }

    [Fact]
    public void APhoneShowsNoPointerBeforeTheFirstTouch()
    {
        TouchGestures phone = new(new InputMapper(), isPhone: true);
        Assert.True(phone.IsActive);
        Assert.Null(phone.Pointer);
        phone.MouseUsed();
        Assert.False(phone.IsActive);
        phone.Reset();
        Assert.True(phone.IsActive);
        Assert.False(_touch.IsActive);
    }

    [Fact]
    public void AMouseThatIsGoneLeavesThePhoneToTheFinger()
    {
        TouchGestures phone = new(new InputMapper(), isPhone: true);
        phone.MouseUsed();
        phone.MouseRemoved();
        Assert.True(phone.IsActive);
        Assert.Null(phone.Pointer);
        _touch.MouseRemoved();
        Assert.False(_touch.IsActive);
    }

    // The host releases a pending tap, then settles a hold. A drain with no queued event does both from one time.
    private static void Pump(TouchGestures touch, ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        touch.ReleasePendingTap(milliseconds, viewport, sink);
        touch.SettleHold(milliseconds, viewport, sink);
    }

    private void Tap(ulong milliseconds, float x = 401, float y = 261)
    {
        _touch.Down(finger: 7, milliseconds: milliseconds, x, y, s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: milliseconds + 60, s_viewport, sink: _recorder);
    }

    private sealed class Recorder : IDisplayEvents
    {
        private readonly List<string> _calls = [];
        private int _x, _y;

        public bool PressedDouble { get; private set; }

        public void MouseDown(MouseButton button, ShiftStates shift, int x, int y)
        {
            if (shift.Contains(ShiftStates.Double))
            {
                PressedDouble = true;
            }

            _calls.Add($"down {button} {x},{y}");
        }

        public void MouseUp(MouseButton button, ShiftStates shift, int x, int y) => _calls.Add($"up {button} {x},{y}");

        public void MouseMove(ShiftStates shift, int x, int y)
        {
            (_x, _y) = (x, y);
            _calls.Add($"move {x},{y}");
        }

        // The double click carries no place. This is the place the receiver holds at that moment.
        public void DoubleClick()
        {
            PressedDouble = true;
            _calls.Add($"double {_x},{_y}");
        }

        public FingerDrag Drag { get; set; }

        public FingerDrag DragAt(int x, int y)
        {
            if (Drag != default)
            {
                _calls.Add($"at {x},{y}");
            }

            return Drag;
        }

        public void Pan(int x, int y) => _calls.Add($"pan {x},{y}");

        public void TurnPage(bool isForward, int x, int y) => _calls.Add($"page {(isForward ? "forward" : "back")} {x},{y}");

        public void MouseWheel(int steps, ShiftStates shift, int x, int y) => _calls.Add($"wheel {steps} {x},{y}");

        public string Take()
        {
            string calls = string.Join('|', values: _calls);
            _calls.Clear();
            PressedDouble = false;
            return calls;
        }
    }
}
