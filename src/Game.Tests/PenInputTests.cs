using Aow.Game.Host;
using Aow.Platform;

namespace Aow.Game.Tests;

public sealed class PenInputTests
{
    private const ulong PenFinger = 1;
    private const ulong RealFinger = 7;
    private const byte RightButton = 3;
    private static readonly DisplayViewport s_viewport = new(100, 100, Scale: 1, Left: 0, Top: 0, OutputWidth: 100, OutputHeight: 100);
    private static readonly DisplayViewport s_largerScale = new(50, 50, Scale: 2, Left: 0, Top: 0, OutputWidth: 100, OutputHeight: 100);

    private readonly InputMapper _input = new();
    private readonly TouchGestures _touch;
    private readonly PenInput _pen;
    private readonly Recorder _recorder = new();

    public PenInputTests()
    {
        _touch = new TouchGestures(_input);
        _pen = new PenInput(_input, _touch);
    }

    [Fact]
    public void HoverShowsThePointerWithoutAllowingEdgeScroll()
    {
        _pen.Hover(0, 40, s_viewport, sink: _recorder);

        Assert.True(_pen.IsHovering);
        Assert.Equal((0f, 40f), _pen.Pointer);
        Assert.False(_pen.EdgeScrollAllowed);
        Assert.Equal("move 0,40", _recorder.Take());
    }

    [Fact]
    public void ASecondSqueezeReleasesTheOldButtonAndStartsAtTheNewPlace()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _pen.Hover(40, 50, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_001, s_viewport, sink: _recorder);

        Assert.Equal("move 20,30|move 20,30|down Right 20,30|move 40,50|up Right 20,30|move 40,50|down Right 40,50", _recorder.Take());
        _pen.SqueezeEnd(milliseconds: 1_100, s_viewport, sink: _recorder);
        _pen.SqueezeEnd(milliseconds: 1_101, s_viewport, sink: _recorder);
        Assert.Equal("up Right 40,50", _recorder.Take());
    }

    [Fact]
    public void SqueezeContinueFiveTimesDoesNotRepeatThePress()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.Squeeze(PencilSqueezeAction.Begin, enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        for (int i = 0; i < 5; i++)
        {
            _pen.Squeeze(PencilSqueezeAction.Continue, enabled: true, milliseconds: 1_010 + (ulong)i, s_viewport, sink: _recorder);
        }

        _pen.Squeeze(PencilSqueezeAction.End, enabled: true, milliseconds: 1_100, s_viewport, sink: _recorder);

        Assert.Equal("move 20,30|move 20,30|down Right 20,30|up Right 20,30", _recorder.Take());
        Assert.Equal(ShiftStates.Right, Assert.Single(_recorder.DownStates));
        Assert.Equal(ShiftStates.None, Assert.Single(_recorder.UpStates));
    }

    [Fact]
    public void DoubleTapIsOneRightClickAtTheHoverPlace()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.DoubleTap(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);

        Assert.Equal("move 20,30|down Right 20,30|up Right 20,30", _recorder.Take());
    }

    [Fact]
    public void TwoPencilDoubleTapsStayIndependentRightClicks()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.DoubleTap(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _pen.DoubleTap(enabled: true, milliseconds: 1_100, s_viewport, sink: _recorder);

        Assert.Equal("move 20,30|down Right 20,30|up Right 20,30|move 20,30|down Right 20,30|up Right 20,30", _recorder.Take());
    }

    [Fact]
    public void DoubleTapDuringSqueezeReleasesWithoutClicking()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.DoubleTap(enabled: true, milliseconds: 1_100, s_viewport, sink: _recorder);
        Assert.Equal("up Right 20,30", _recorder.Take());
        _pen.SqueezeEnd(milliseconds: 1_200, s_viewport, sink: _recorder);
        Assert.Equal("", _recorder.Take());
    }

    [Fact]
    public void WithoutHoverSqueezeAndDoubleTapUseTheLastTipPlace()
    {
        _pen.Tip(down: true, 10, 15, s_viewport, sink: _recorder);
        _pen.Tip(down: false, 10, 15, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _pen.SqueezeEnd(milliseconds: 1_100, s_viewport, sink: _recorder);
        _pen.DoubleTap(enabled: true, milliseconds: 1_200, s_viewport, sink: _recorder);

        Assert.Equal("move 10,15|down Right 10,15|up Right 10,15|move 10,15|down Right 10,15|up Right 10,15", _recorder.Take());
    }

    [Fact]
    public void HoverWinsOverTheLastTipPlace()
    {
        _pen.Tip(down: true, 10, 15, s_viewport, sink: _recorder);
        _pen.Tip(down: false, 10, 15, s_viewport, sink: _recorder);
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.DoubleTap(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);

        Assert.Equal("move 20,30|down Right 20,30|up Right 20,30", _recorder.Take());
    }

    [Fact]
    public void NoTouchOrHoverSinceStartMeansNoAction()
    {
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _pen.DoubleTap(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);

        Assert.Equal("", _recorder.Take());
    }

    [Fact]
    public void SettingsThatAreOffSuppressBothActions()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.SqueezeBegin(enabled: false, milliseconds: 1_000, s_viewport, sink: _recorder);
        _pen.DoubleTap(enabled: false, milliseconds: 1_000, s_viewport, sink: _recorder);

        Assert.Equal("", _recorder.Take());
    }

    [Fact]
    public void SqueezeCancelsAContactBeforeItCanTap()
    {
        PenContactDown(milliseconds: 1_000);

        _pen.SqueezeBegin(enabled: true, milliseconds: 1_100, s_viewport, sink: _recorder);
        _touch.Move(PenFinger, x: 90, y: 50, s_viewport, sink: _recorder);
        _touch.SettleHold(milliseconds: 2_000, s_viewport, sink: _recorder);
        _touch.Up(PenFinger, milliseconds: 2_100, s_viewport, sink: _recorder);
        _pen.SqueezeEnd(milliseconds: 2_200, s_viewport, sink: _recorder);

        string calls = _recorder.Take();
        Assert.Equal("move 40,50|move 40,50|down Right 40,50|up Right 40,50", calls);
        Assert.DoesNotContain("Left", calls);
    }

    [Fact]
    public void SqueezeDoesNotCancelARealFingerContact()
    {
        _pen.Tip(down: true, 10, 15, s_viewport, sink: _recorder);
        _pen.Tip(down: false, 10, 15, s_viewport, sink: _recorder);
        _touch.Down(RealFinger, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);

        _pen.SqueezeBegin(enabled: true, milliseconds: 1_100, s_viewport, sink: _recorder);

        Assert.True(_touch.ContactActive);
        Assert.Equal("move 40,50|move 10,15|down Right 10,15", _recorder.Take());
        _touch.Up(RealFinger, milliseconds: 1_200, s_viewport, sink: _recorder);
        _pen.SqueezeEnd(milliseconds: 1_300, s_viewport, sink: _recorder);
        Assert.Equal("down Left 40,50|up Right 10,15", _recorder.Take());
    }

    [Fact]
    public void SimultaneousRealFingerHoldBlocksSqueezeWithoutCancellingEitherContact()
    {
        _touch.Down(RealFinger, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);
        _touch.SettleHold(milliseconds: 1_450, s_viewport, sink: _recorder);
        _pen.Tip(down: true, 90, 50, s_viewport, sink: _recorder);
        _pen.FingerDown(PenFinger, isPen: true, sink: _recorder);
        _touch.Down(PenFinger, milliseconds: 1_100, x: 90, y: 50, s_viewport, sink: _recorder);

        _pen.SqueezeBegin(enabled: true, milliseconds: 1_200, s_viewport, sink: _recorder);

        Assert.Equal(RealFinger, _touch.ActiveFinger);
        Assert.Equal("move 40,50|down Right 40,50", _recorder.Take());
        _touch.Up(RealFinger, milliseconds: 1_300, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_400, s_viewport, sink: _recorder);
        _pen.SqueezeEnd(milliseconds: 1_500, s_viewport, sink: _recorder);
        Assert.Equal("up Right 90,50|move 90,50|down Right 90,50|up Right 90,50", _recorder.Take());
    }

    [Fact]
    public void SqueezeDoesNotCancelADifferentActiveFinger()
    {
        _touch.Down(RealFinger, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);
        _pen.Tip(down: true, 90, 50, s_viewport, sink: _recorder);
        _pen.FingerDown(PenFinger, isPen: true, sink: _recorder);
        _touch.Down(PenFinger, milliseconds: 1_100, x: 90, y: 50, s_viewport, sink: _recorder);

        _pen.SqueezeBegin(enabled: true, milliseconds: 1_200, s_viewport, sink: _recorder);

        Assert.Equal(RealFinger, _touch.ActiveFinger);
        Assert.Equal("move 40,50|move 90,50|down Right 90,50", _recorder.Take());
        _touch.Up(RealFinger, milliseconds: 1_300, s_viewport, sink: _recorder);
        Assert.Equal("down Left 40,50", _recorder.Take());
    }

    [Fact]
    public void SqueezeCancelsADragAndTheRestOfTheContactDoesNothing()
    {
        PenContactDown(milliseconds: 1_000);
        _touch.Move(PenFinger, x: 90, y: 50, s_viewport, sink: _recorder);
        _pen.Tip(down: true, 90, 50, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.SqueezeBegin(enabled: true, milliseconds: 1_100, s_viewport, sink: _recorder);
        _touch.Move(PenFinger, x: 95, y: 50, s_viewport, sink: _recorder);
        _touch.Up(PenFinger, milliseconds: 1_200, s_viewport, sink: _recorder);
        _pen.SqueezeEnd(milliseconds: 1_300, s_viewport, sink: _recorder);

        Assert.Equal("up Left -1,-1|move 90,50|down Right 90,50|up Right 90,50", _recorder.Take());
    }

    // Issue 824. The image turned below the finger, and what the finger held is at another place. The host reports the
    // new size after the change, so the viewport of the call is the new one. A tap that is complete clicks where it was.
    [Theory]
    [InlineData("undecided", "move 40,50", "move -1,-1")]
    [InlineData("drag", "move 40,50|down Left 40,50|move 90,50", "up Left -1,-1|move -1,-1")]
    [InlineData("hold", "move 40,50|down Right 40,50", "up Right -1,-1|move -1,-1")]
    [InlineData("scroll", "move 40,50|move -1,-1|pan 50,0", "")]
    [InlineData("swipe", "move 40,50|move -1,-1", "")]
    [InlineData("turned page", "move 40,50|move -1,-1|page back 40,50", "")]
    [InlineData("tap", "move 40,50|down Left 40,50", "up Left 40,50|move -1,-1")]
    public void AnotherSizeEndsTheContactOfAFinger(string phase, string before, string after)
    {
        _recorder.Drag = phase switch
        {
            "scroll" => new FingerDrag(FingerDragTarget.Map),
            "swipe" or "turned page" => new FingerDrag(FingerDragTarget.Mouse, TurnsPages: true),
            _ => default,
        };
        int way = phase switch
        {
            "drag" or "scroll" => 50,
            "swipe" => 9,
            "turned page" => PageScroll.PageDistance,
            _ => 0,
        };
        _touch.Down(RealFinger, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);
        _touch.Move(RealFinger, x: 40 + way, y: 50, s_viewport, sink: _recorder);
        if (phase == "hold")
        {
            _touch.SettleHold(milliseconds: 1_500, s_viewport, sink: _recorder);
        }
        else if (phase == "tap")
        {
            _touch.Up(RealFinger, milliseconds: 1_100, s_viewport, sink: _recorder);
        }

        Assert.Equal(before, _recorder.Take());
        Assert.True(_touch.ContactActive);

        _touch.DisplayChanged(milliseconds: 1_500, viewport: s_largerScale, sink: _recorder);
        Assert.Equal(after, _recorder.Take());
        Assert.Equal(0u, _input.ButtonState);
        _touch.ReleasePendingTap(milliseconds: 1_990, sink: _recorder);
        _touch.SettleHold(milliseconds: 2_000, viewport: s_largerScale, sink: _recorder);
        _touch.Move(RealFinger, x: 10, y: 15, viewport: s_largerScale, sink: _recorder);
        _touch.Up(RealFinger, milliseconds: 2_100, viewport: s_largerScale, sink: _recorder);

        Assert.False(_touch.ContactActive);
        Assert.Null(_touch.Pointer);
        Assert.Equal("", _recorder.Take());
    }

    // The window can have its new size before the event of that size comes. The click stays on the image point of its press.
    [Fact]
    public void ATapIsReleasedWhereItWasPressedWhenTheNextPumpSeesAnotherSize()
    {
        _touch.Down(RealFinger, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);
        _touch.Up(RealFinger, milliseconds: 1_050, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _touch.Down(RealFinger, milliseconds: 1_100, x: 80, y: 60, viewport: s_largerScale, sink: _recorder);

        Assert.Equal("up Left 40,50|move 40,30", _recorder.Take());
    }

    // The tip lifted and its tap waits for the next pump. The pen button and a pen that leaves give the release first.
    [Theory]
    [InlineData(true, "up Left 40,50|move 20,25|down Right 20,25")]
    [InlineData(false, "up Left 40,50")]
    public void APenThatTakesOverReleasesTheTapWhereItWasPressed(bool squeeze, string expected)
    {
        PenContactDown(milliseconds: 1_000);
        _touch.Up(PenFinger, milliseconds: 1_050, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        if (squeeze)
        {
            _pen.SqueezeBegin(enabled: true, milliseconds: 1_060, viewport: s_largerScale, sink: _recorder);
        }
        else
        {
            _pen.Away(milliseconds: 1_060, viewport: s_largerScale, sink: _recorder);
        }

        _touch.ReleasePendingTap(milliseconds: 1_090, sink: _recorder);
        Assert.Equal(expected, _recorder.Take());
    }

    // The place of the last tap can be at the edge of the turned image, and a pointer there scrolls the map.
    [Fact]
    public void AnotherSizeForgetsThePlaceOfTheLastTap()
    {
        _touch.Down(RealFinger, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);
        _touch.Up(RealFinger, milliseconds: 1_050, s_viewport, sink: _recorder);
        _touch.ReleasePendingTap(milliseconds: 1_060, sink: _recorder);
        _ = Assert.NotNull(_touch.Pointer);

        _touch.DisplayChanged(milliseconds: 1_100, s_viewport, sink: _recorder);

        Assert.Null(_touch.Pointer);
    }

    [Fact]
    public void AFingerEndsHoverAndBlocksAnotherHoverDuringContact()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.FingerDown(RealFinger, isPen: false, sink: _recorder);
        _touch.Down(RealFinger, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);
        _pen.Hover(80, 90, s_viewport, sink: _recorder);

        Assert.False(_pen.IsHovering);
        Assert.Null(_pen.Pointer);
        Assert.True(_pen.EdgeScrollAllowed);
        Assert.Equal("move 20,30|move -1,-1|move 40,50", _recorder.Take());
    }

    [Fact]
    public void EndingHoverRestoresTheLastTipAsTheActionPlace()
    {
        _pen.Tip(down: true, 10, 15, s_viewport, sink: _recorder);
        _pen.Tip(down: false, 10, 15, s_viewport, sink: _recorder);
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.HoverEnd(sink: _recorder);
        _ = _recorder.Take();

        _pen.DoubleTap(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);

        Assert.Equal("move 10,15|down Right 10,15|up Right 10,15", _recorder.Take());
        Assert.True(_pen.EdgeScrollAllowed);
    }

    [Fact]
    public void HoverEndDoesNotReleaseSqueeze()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.HoverEnd(sink: _recorder);

        Assert.Equal("move -1,-1", _recorder.Take());
        _pen.SqueezeEnd(milliseconds: 1_100, s_viewport, sink: _recorder);
        Assert.Equal("up Right 20,30", _recorder.Take());
    }

    [Fact]
    public void SqueezeReleaseUsesTheDownPlaceAfterHoverEnds()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _pen.FingerDown(RealFinger, isPen: false, sink: _recorder);
        _ = _recorder.Take();

        _pen.SqueezeEnd(milliseconds: 1_100, s_viewport, sink: _recorder);

        Assert.Equal("up Right 20,30", _recorder.Take());
    }

    [Fact]
    public void DisplayChangeReleasesAtTheDownPlaceAndClearsBothPoints()
    {
        _pen.Tip(down: true, 10, 15, s_viewport, sink: _recorder);
        _pen.Tip(down: false, 10, 15, s_viewport, sink: _recorder);
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.DisplayChanged(milliseconds: 1_100, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_200, s_viewport, sink: _recorder);
        _pen.DoubleTap(enabled: true, milliseconds: 1_300, s_viewport, sink: _recorder);

        Assert.Equal("up Right 20,30|move -1,-1", _recorder.Take());
        Assert.False(_pen.IsHovering);
        Assert.Null(_pen.Pointer);
    }

    [Fact]
    public void PencilAwayEndsHoverAndReleasesTheButton()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.Away(milliseconds: 1_100, s_viewport, sink: _recorder);
        _pen.Away(milliseconds: 1_200, s_viewport, sink: _recorder);

        Assert.Equal("up Right 20,30|move -1,-1", _recorder.Take());
        Assert.False(_pen.IsHovering);
        Assert.True(_pen.EdgeScrollAllowed);
    }

    [Fact]
    public void PencilAwayDuringATipHoldReleasesTheContact()
    {
        PenContactDown(milliseconds: 1_000);
        _touch.SettleHold(milliseconds: 1_450, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.Away(milliseconds: 1_500, s_viewport, sink: _recorder);
        _touch.Up(PenFinger, milliseconds: 1_600, s_viewport, sink: _recorder);

        Assert.Equal("up Right -1,-1", _recorder.Take());
    }

    [Fact]
    public void FocusCancellationReleasesSqueezeAndEndsHoverOnce()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.Cancel(milliseconds: 1_100, s_viewport, sink: _recorder);
        _pen.Cancel(milliseconds: 1_200, s_viewport, sink: _recorder);

        Assert.Equal("up Right 20,30|move -1,-1", _recorder.Take());
        Assert.False(_pen.IsHovering);
    }

    [Fact]
    public void AnotherRightButtonBlocksPenActions()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _input.Button(RightButton, down: true, milliseconds: 900, 20, 30, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.DoubleTap(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_100, s_viewport, sink: _recorder);

        Assert.Equal("", _recorder.Take());
        _input.Button(RightButton, down: false, milliseconds: 1_200, 20, 30, s_viewport, sink: _recorder);
        _pen.SqueezeEnd(milliseconds: 1_300, s_viewport, sink: _recorder);
        Assert.Equal("up Right 20,30", _recorder.Take());
    }

    [Fact]
    public void SqueezeKeepsRightAcrossMouseMotionAndPressUntilItEndsOnce()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _input.Motion(20, 30, state: 0, s_viewport, sink: _recorder);
        _input.Button(RightButton, down: true, milliseconds: 1_100, 20, 30, s_viewport, sink: _recorder);
        Assert.True(_input.PenRightHeld);
        _pen.SqueezeEnd(milliseconds: 1_200, s_viewport, sink: _recorder);
        _input.Button(RightButton, down: false, milliseconds: 1_300, 20, 30, s_viewport, sink: _recorder);

        Assert.Equal("move 20,30|up Right 20,30", _recorder.Take());
        Assert.Equal(ShiftStates.Right, Assert.Single(_recorder.DownStates));
        Assert.Equal(ShiftStates.None, Assert.Single(_recorder.UpStates));
        Assert.Equal(ShiftStates.Right, _recorder.MoveStates[^1]);
    }

    [Fact]
    public void SqueezeMotionKeepsRightThenReleaseButtonsReleasesOutside()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _input.Motion(20, 30, state: 0, s_viewport, sink: _recorder);
        Assert.Equal(ShiftStates.Right, _recorder.MoveStates[^1]);
        Assert.True(_input.RightButtonHeld);

        _input.ReleaseButtons(_recorder);

        Assert.Equal("move 20,30|up Right -1,-1", _recorder.Take());
        Assert.False(_input.RightButtonHeld);
    }

    [Fact]
    public void FingerRightSurvivesMouseMotionAndBlocksSecondPenDown()
    {
        _touch.Down(RealFinger, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);
        _touch.SettleHold(milliseconds: 1_450, s_viewport, sink: _recorder);
        _input.Motion(20, 30, state: 0, s_viewport, sink: _recorder);
        Assert.Equal(ShiftStates.Right, _recorder.MoveStates[^1]);
        Assert.True(_input.RightButtonHeld);

        _pen.SqueezeBegin(enabled: true, milliseconds: 1_100, s_viewport, sink: _recorder);

        _ = Assert.Single(_recorder.DownStates);
        Assert.Equal(ShiftStates.Right, _recorder.MoveStates[^1]);
    }

    [Fact]
    public void ThrowingPressStillReleasesAtTheStoredPlace()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _recorder.ThrowOnRightDown = true;
        _ = Assert.Throws<InvalidOperationException>(() => _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder));
        _recorder.ThrowOnRightDown = false;

        _pen.SqueezeEnd(milliseconds: 1_100, s_viewport, sink: _recorder);

        Assert.Equal("move 20,30|move 20,30|down Right 20,30|up Right 20,30", _recorder.Take());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EverySourceReleasesOnlyWhenTheLastHolderLifts(bool mouseFirst)
    {
        InputMapper input = new();
        TouchGestures touch = new(input);
        PenInput pen = new(input, touch);
        Recorder recorder = new();
        pen.Hover(20, 30, s_viewport, sink: recorder);
        pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: recorder);
        if (mouseFirst)
        {
            input.Button(RightButton, down: true, milliseconds: 1_100, 20, 30, s_viewport, sink: recorder);
        }
        else
        {
            touch.Down(RealFinger, milliseconds: 1_100, x: 40, y: 50, s_viewport, sink: recorder);
            touch.SettleHold(milliseconds: 1_550, s_viewport, sink: recorder);
        }

        pen.SqueezeEnd(milliseconds: 1_200, s_viewport, sink: recorder);
        if (mouseFirst)
        {
            touch.Down(RealFinger, milliseconds: 1_300, x: 40, y: 50, s_viewport, sink: recorder);
            touch.SettleHold(milliseconds: 1_750, s_viewport, sink: recorder);
            input.Button(RightButton, down: false, milliseconds: 1_400, 20, 30, s_viewport, sink: recorder);
            touch.Up(RealFinger, milliseconds: 1_800, s_viewport, sink: recorder);
        }
        else
        {
            input.Button(RightButton, down: true, milliseconds: 1_300, 20, 30, s_viewport, sink: recorder);
            touch.Up(RealFinger, milliseconds: 1_400, s_viewport, sink: recorder);
            input.Button(RightButton, down: false, milliseconds: 1_500, 20, 30, s_viewport, sink: recorder);
        }

        _ = Assert.Single(recorder.DownStates);
        _ = Assert.Single(recorder.UpStates);
        Assert.False(input.MouseRightHeld);
        Assert.False(input.FingerRightHeld);
        Assert.False(input.PenRightHeld);
    }

    [Fact]
    public void PenMotionDoesNotWriteMouseMemory()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);

        _pen.Hover(40, 50, s_viewport, sink: _recorder);

        Assert.False(_input.MouseRightHeld);
        Assert.False(_input.FingerRightHeld);
    }

    [Fact]
    public void StateZeroMotionBeforeSecondMousePressDoesNotSwallowIt()
    {
        _input.Button(RightButton, down: true, milliseconds: 1_000, 20, 30, s_viewport, sink: _recorder);
        _input.Motion(20, 30, state: 0, s_viewport, sink: _recorder);
        Assert.False(_input.PenRightHeld || _input.MouseRightHeld || _input.FingerRightHeld);
        Assert.Equal(0u, _input.ButtonState);
        _input.Button(RightButton, down: true, milliseconds: 1_100, 20, 30, s_viewport, sink: _recorder);
        _input.Button(RightButton, down: false, milliseconds: 1_200, 20, 30, s_viewport, sink: _recorder);

        Assert.Equal(2, _recorder.DownStates.Count);
        _ = Assert.Single(_recorder.UpStates);
        Assert.Equal(ShiftStates.None, _recorder.MoveStates[^1]);
    }

    [Fact]
    public void FingerAsSecondHolderReleasesOnlyAfterTheMouseLifts()
    {
        _input.Button(RightButton, down: true, milliseconds: 1_000, 20, 30, s_viewport, sink: _recorder);
        _touch.Down(RealFinger, milliseconds: 1_100, x: 40, y: 50, s_viewport, sink: _recorder);
        _touch.SettleHold(milliseconds: 1_550, s_viewport, sink: _recorder);
        _input.Motion(20, 30, state: 0, s_viewport, sink: _recorder);
        _touch.Up(RealFinger, milliseconds: 1_200, s_viewport, sink: _recorder);

        _ = Assert.Single(_recorder.DownStates);
        _ = Assert.Single(_recorder.UpStates);
    }

    [Fact]
    public void MotionWithTheRightBitBeforePressDoesNotSwallowThePress()
    {
        _input.Motion(20, 30, state: 0b100, s_viewport, sink: _recorder);

        _input.Button(RightButton, down: true, milliseconds: 1_000, 20, 30, s_viewport, sink: _recorder);

        _ = Assert.Single(_recorder.DownStates);
    }

    [Fact]
    public void MouseRemovalDoesNotSynthesizeLeftRelease()
    {
        _input.Button(button: 1, down: true, milliseconds: 1_000, 20, 30, s_viewport, sink: _recorder);

        _input.MouseRemoved();

        Assert.Empty(_recorder.UpStates);
        Assert.False(_input.MouseRightHeld);
        _input.Button(button: 1, down: true, milliseconds: 1_100, 20, 30, s_viewport, sink: _recorder);
        Assert.Equal(2, _recorder.DownStates.Count);
    }

    [Fact]
    public void PenActionsDoNotEraseMouseDoubleClickHistory()
    {
        _input.Button(RightButton, down: true, milliseconds: 1_000, 20, 30, s_viewport, sink: _recorder);
        _input.Button(RightButton, down: false, milliseconds: 1_010, 20, 30, s_viewport, sink: _recorder);
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.DoubleTap(enabled: true, milliseconds: 1_020, s_viewport, sink: _recorder);
        _input.Button(RightButton, down: true, milliseconds: 1_030, 20, 30, s_viewport, sink: _recorder);
        _pen.DoubleTap(enabled: true, milliseconds: 1_035, s_viewport, sink: _recorder);
        _input.Button(RightButton, down: false, milliseconds: 1_040, 20, 30, s_viewport, sink: _recorder);

        Assert.Equal("down Right 20,30|up Right 20,30|move 20,30|move 20,30|down Right 20,30|up Right 20,30|double|down Right 20,30|up Right 20,30", _recorder.Take());
        Assert.True(_recorder.DownStates[^1].Contains(ShiftStates.Double));
        Assert.True(_recorder.UpStates[^1].Contains(ShiftStates.Double));
    }

    private void PenContactDown(ulong milliseconds, float x = 40, float y = 50)
    {
        _pen.Tip(down: true, x, y, s_viewport, sink: _recorder);
        _pen.FingerDown(PenFinger, isPen: true, sink: _recorder);
        _touch.Down(PenFinger, milliseconds, x, y, s_viewport, sink: _recorder);
    }

    private sealed class Recorder : IDisplayEvents
    {
        private readonly List<string> _calls = [];

        public List<ShiftStates> DownStates { get; } = [];
        public List<ShiftStates> UpStates { get; } = [];
        public List<ShiftStates> MoveStates { get; } = [];
        public bool ThrowOnRightDown { get; set; }

        public void MouseDown(MouseButton button, ShiftStates shift, int x, int y)
        {
            DownStates.Add(shift);
            _calls.Add($"down {button} {x},{y}");
            if (button == MouseButton.Right && ThrowOnRightDown)
            {
                throw new InvalidOperationException("pen press");
            }
        }

        public void MouseUp(MouseButton button, ShiftStates shift, int x, int y)
        {
            UpStates.Add(shift);
            _calls.Add($"up {button} {x},{y}");
        }

        public void MouseMove(ShiftStates shift, int x, int y)
        {
            MoveStates.Add(shift);
            _calls.Add($"move {x},{y}");
        }

        public void DoubleClick() => _calls.Add("double");

        public FingerDrag Drag { get; set; }

        public FingerDrag DragAt(int x, int y) => Drag;

        public void Pan(int x, int y) => _calls.Add($"pan {x},{y}");

        public void TurnPage(bool isForward, int x, int y) => _calls.Add($"page {(isForward ? "forward" : "back")} {x},{y}");

        public string Take()
        {
            string calls = string.Join('|', values: _calls);
            _calls.Clear();
            return calls;
        }
    }
}
