using Aow.Game.Host;

namespace Aow.Platform;

/// <summary>
/// One wheel event of SDL: both axes, positive to the right and away from the user, and the pointer in
/// output pixels. The numbers already have the direction that the player set in the system. SDL_MOUSEWHEEL_FLIPPED
/// says only that this setting is natural scrolling, so nothing reads it.
/// </summary>
public readonly record struct WheelTurn(float X, float Y, float PointerX, float PointerY, ulong Milliseconds);

/// <summary>
/// The wheel of a mouse and two fingers on a trackpad. Over the map they move the map in both
/// directions, as two fingers on the glass do. Everywhere else they roll the wheel of
/// <see cref="InputMapper.Wheel"/>, and sideways they turn the page of a book. The place where the
/// gesture starts decides, until it ends.
/// </summary>
public sealed class WheelScroll(InputMapper input, WheelUnit unit, ScreenView view)
{
    /// <summary>
    /// A longer pause ends the gesture. SDL reports no start and no end. The last events of a gesture come
    /// up to 100 milliseconds apart, and a hand that takes the pointer to another window and turns the
    /// wheel there needs longer than this.
    /// </summary>
    public const int GestureMilliseconds = 300;

    /// <summary>The longest time that the events do nothing after the window of the gesture went. They are mostly those after the fingers left.</summary>
    public const int WindowGoneMilliseconds = 1_000;

    // Farther than any map goes, and far from the end of an int. A driver can report a jump of its counter.
    private const float LongestDistance = 100_000;

    private readonly PageScroll _pages = new();
    private Gesture? _gesture;
    // The last gesture was of a wheel with notches.
    private bool _wasWheel;
    // The part of the way that made no whole pixel yet.
    private float _restX, _restY;

    /// <summary>A gesture under way.</summary>
    /// <param name="Drag">What the place at the start moves.</param>
    /// <param name="Watch">Tells what became of that place.</param>
    /// <param name="StartX">The pointer at the start.</param>
    /// <param name="StartY">The row of the pointer at the start.</param>
    /// <param name="FollowsWheel">The gesture before it was of a wheel.</param>
    private sealed record Gesture(FingerDrag Drag, Func<GesturePlace> Watch, float StartX, float StartY, bool FollowsWheel)
    {
        public ulong LastTime { get; init; }

        /// <summary>An event had a fraction that no wheel gives, so this is a trackpad, also when a later event has a whole number.</summary>
        public bool IsFine { get; init; }

        /// <summary>The events that look like a wheel, as long as none was of fingers.</summary>
        public int NotchCount { get; init; }

        /// <summary>When the first event found the window of the gesture gone.</summary>
        public ulong? GoneTime { get; init; }

        // One number of a trackpad can look like a notch, and the map jumps for it. Two in a row are a wheel.
        public bool IsWheel => NotchCount > (FollowsWheel ? 0 : 1);

        // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
        public override int GetHashCode()
            => throw new NotSupportedException("Gesture does not support identity hashing on the game thread (issue 417).");
    }

    /// <summary>Forgets the gesture.</summary>
    public void Reset() => _gesture = null;

    /// <param name="turn">The event.</param>
    /// <param name="pixelsPerPoint">The output pixels of one point of the display.</param>
    /// <param name="viewport">The place of the image on the output.</param>
    /// <param name="sink">The game.</param>
    public void Turn(WheelTurn turn, float pixelsPerPoint, DisplayViewport viewport, IDisplayEvents sink)
    {
        (int x, int y, bool inside) = viewport.Map(turn.PointerX, turn.PointerY);
        if (!inside)
        {
            return;
        }

        if (input.ButtonState != 0)
        {
            // A drag with a button goes on. The map under a box or a unit in the hand stays.
            _gesture = null;
            input.Wheel(turn.Y, x: turn.PointerX, yPosition: turn.PointerY, viewport, sink);
            return;
        }

        if (_gesture is not { } gesture || HasEnded(gesture, turn.Milliseconds))
        {
            gesture = new(sink.DragAt(x, y), Watch: sink.WatchPlace(x, y), turn.PointerX, turn.PointerY, FollowsWheel: _wasWheel);
            (_restX, _restY) = (0, 0);
            _pages.Start(turn.Milliseconds);
        }

        if (gesture.GoneTime is not null || gesture.Watch() == GesturePlace.WindowGone)
        {
            _gesture = gesture with { LastTime = turn.Milliseconds, GoneTime = gesture.GoneTime ?? turn.Milliseconds };
            return;
        }

        gesture = Judge(gesture, turn);
        _gesture = gesture;
        if (gesture.Drag is { Target: not FingerDragTarget.Map, TurnsPages: false })
        {
            RollWheel(turn, gesture, viewport, sink);
            return;
        }

        // A positive x shows what is to the right, so the map goes to the left. The system has already
        // turned both axes for natural scrolling, and the map goes where the system says.
        (float right, float down) = (-turn.X, turn.Y);
        if (input.ShiftHeld)
        {
            // macOS turns the axis for Shift itself and leaves y at 0.
            (right, down) = (MathF.Abs(turn.X) > MathF.Abs(turn.Y) ? right : down, 0);
        }

        float fingersDistance = unit.Points * pixelsPerPoint / viewport.Scale;
        if (gesture.Drag.TurnsPages)
        {
            // A page turns once for one notch or for fifty, so a notch counts at once.
            TurnPage(turn, gesture, right, down, distance: gesture.NotchCount > 0 ? WheelUnit.NotchDistance : fingersDistance, viewport, sink);
            return;
        }

        float distance = gesture.IsWheel ? WheelUnit.NotchDistance : gesture.IsFine ? fingersDistance : Math.Min(fingersDistance, WheelUnit.NotchDistance);
        // A magnified picture moves first, so two fingers reach each part of it. The map takes the rest.
        (float mapRight, float mapDown) = view.Scroll(x: right * distance, y: down * distance, viewport);
        int wholeX = TakeWhole(ref _restX, distance: mapRight), wholeY = TakeWhole(ref _restY, distance: mapDown);
        if (wholeX != 0 || wholeY != 0)
        {
            sink.Pan(wholeX, wholeY);
        }
    }

    private static bool HasEnded(Gesture gesture, ulong milliseconds)
        => milliseconds > gesture.LastTime + GestureMilliseconds
            // The counter of the X server started again.
            || milliseconds + GestureMilliseconds < gesture.LastTime
            || milliseconds > gesture.GoneTime + WindowGoneMilliseconds
            || gesture.Watch() == GesturePlace.SceneChanged;

    // Adds what the numbers of the event say about the device.
    private Gesture Judge(Gesture gesture, WheelTurn turn)
    {
        WheelStep stepX = unit.StepOf(turn.X), stepY = unit.StepOf(turn.Y);
        WheelStep step = stepX < stepY ? stepX : stepY;
        bool isFine = gesture.IsFine || step == WheelStep.Fingers;
        int notchCount = isFine ? 0 : gesture.NotchCount + (step == WheelStep.Notch ? 1 : 0);
        if (isFine || notchCount > 0)
        {
            _wasWheel = !isFine;
        }

        return gesture with { LastTime = turn.Milliseconds, IsFine = isFine, NotchCount = notchCount };
    }

    private void TurnPage(WheelTurn turn, Gesture gesture, float right, float down, float distance, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (_pages.Add(right: right * distance, down: down * distance, turn.Milliseconds) is { } isForward)
        {
            (int x, int y, _) = viewport.Map(gesture.StartX, gesture.StartY);
            sink.TurnPage(isForward: isForward, x, y);
        }
        else if (down != 0 && _pages.IsVertical)
        {
            RollWheel(turn, gesture, viewport, sink);
        }
    }

    // The steps for a list, a text or a page, at the place where the gesture started.
    private void RollWheel(WheelTurn turn, Gesture gesture, DisplayViewport viewport, IDisplayEvents sink)
        => input.Wheel(turn.Y, x: gesture.StartX, yPosition: gesture.StartY, viewport, sink);

    private static int TakeWhole(ref float rest, float distance)
    {
        float way = Math.Clamp(rest + distance, min: -LongestDistance, max: LongestDistance);
        int whole = (int)way;
        rest = way - whole;
        return whole;
    }
}
