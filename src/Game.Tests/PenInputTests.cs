using Aow.Game.Host;
using Aow.Platform;

namespace Aow.Game.Tests;

public sealed class PenInputTests
{
    private static readonly DisplayViewport s_viewport = new(100, 100, Scale: 1, Left: 0, Top: 0, OutputWidth: 100, OutputHeight: 100);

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
    public void SqueezeHoldsRightAtTheHoverPlaceUntilItEnds()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _ = _recorder.Take();
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_001, s_viewport, sink: _recorder);

        Assert.Equal("move 20,30|down Right 20,30", _recorder.Take());
        _pen.SqueezeEnd(milliseconds: 1_100, s_viewport, sink: _recorder);
        _pen.SqueezeEnd(milliseconds: 1_101, s_viewport, sink: _recorder);
        Assert.Equal("up Right 20,30", _recorder.Take());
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
    public void DoubleTapDuringSqueezeAddsNoSecondClickOrRelease()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.SqueezeBegin(enabled: true, milliseconds: 1_000, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.DoubleTap(enabled: true, milliseconds: 1_100, s_viewport, sink: _recorder);
        Assert.Equal("", _recorder.Take());
        _pen.SqueezeEnd(milliseconds: 1_200, s_viewport, sink: _recorder);
        Assert.Equal("up Right 20,30", _recorder.Take());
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
        _touch.Down(finger: 7, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);
        _pen.Tip(down: true, 40, 50, s_viewport, sink: _recorder);

        _pen.SqueezeBegin(enabled: true, milliseconds: 1_100, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 90, y: 50, s_viewport, sink: _recorder);
        _touch.SettleHold(milliseconds: 2_000, s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 2_100, s_viewport, sink: _recorder);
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
        _touch.Down(finger: 7, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);

        _pen.SqueezeBegin(enabled: true, milliseconds: 1_100, s_viewport, sink: _recorder);

        Assert.True(_touch.ContactActive);
        Assert.Equal("move 40,50|move 10,15|down Right 10,15", _recorder.Take());
        _touch.Up(finger: 7, milliseconds: 1_200, s_viewport, sink: _recorder);
        _pen.SqueezeEnd(milliseconds: 1_300, s_viewport, sink: _recorder);
        Assert.Equal("down Left 40,50|up Right 10,15", _recorder.Take());
    }

    [Fact]
    public void SqueezeReplacesAHoldAndAwayReleasesItExactlyOnce()
    {
        _touch.Down(finger: 7, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);
        _touch.SettleHold(milliseconds: 1_450, s_viewport, sink: _recorder);
        _pen.Tip(down: true, 40, 50, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.SqueezeBegin(enabled: true, milliseconds: 1_500, s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 1_600, s_viewport, sink: _recorder);
        _pen.Away(milliseconds: 1_700, s_viewport, sink: _recorder);
        _pen.Away(milliseconds: 1_800, s_viewport, sink: _recorder);

        Assert.Equal("up Right -1,-1|move 40,50|down Right 40,50|up Right 40,50", _recorder.Take());
    }

    [Fact]
    public void SqueezeCancelsADragAndTheRestOfTheContactDoesNothing()
    {
        _touch.Down(finger: 7, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 90, y: 50, s_viewport, sink: _recorder);
        _pen.Tip(down: true, 90, 50, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.SqueezeBegin(enabled: true, milliseconds: 1_100, s_viewport, sink: _recorder);
        _touch.Move(finger: 7, x: 95, y: 50, s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 1_200, s_viewport, sink: _recorder);
        _pen.SqueezeEnd(milliseconds: 1_300, s_viewport, sink: _recorder);

        Assert.Equal("up Left -1,-1|move 90,50|down Right 90,50|up Right 90,50", _recorder.Take());
    }

    [Fact]
    public void AFingerEndsHoverAndBlocksAnotherHoverDuringContact()
    {
        _pen.Hover(20, 30, s_viewport, sink: _recorder);
        _pen.FingerDown(sink: _recorder);
        _touch.Down(finger: 7, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);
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
        _touch.Down(finger: 7, milliseconds: 1_000, x: 40, y: 50, s_viewport, sink: _recorder);
        _touch.SettleHold(milliseconds: 1_450, s_viewport, sink: _recorder);
        _pen.Tip(down: true, 40, 50, s_viewport, sink: _recorder);
        _ = _recorder.Take();

        _pen.Away(milliseconds: 1_500, s_viewport, sink: _recorder);
        _touch.Up(finger: 7, milliseconds: 1_600, s_viewport, sink: _recorder);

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

    private sealed class Recorder : IDisplayEvents
    {
        private readonly List<string> _calls = [];

        public void MouseDown(MouseButton button, ShiftStates shift, int x, int y) => _calls.Add($"down {button} {x},{y}");

        public void MouseUp(MouseButton button, ShiftStates shift, int x, int y) => _calls.Add($"up {button} {x},{y}");

        public void MouseMove(ShiftStates shift, int x, int y) => _calls.Add($"move {x},{y}");

        public void DoubleClick() => _calls.Add("double");

        public string Take()
        {
            string calls = string.Join('|', values: _calls);
            _calls.Clear();
            return calls;
        }
    }
}
