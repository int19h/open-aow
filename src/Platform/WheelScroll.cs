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
    /// A longer pause ends the gesture. SDL reports no start, and an end only on Linux. The last events
    /// of a gesture come up to 100 milliseconds apart, and a hand that takes the pointer to another
    /// window and turns the wheel there needs longer than this.
    /// </summary>
    public const int GestureMilliseconds = 300;

    // Farther than any map goes, and far from the end of an int. A driver can report a jump of its counter.
    private const float LongestDistance = 100_000;

    private Gesture? _gesture;
    // The part of the way that made no whole pixel yet.
    private float _restX, _restY;

    /// <summary>A gesture under way.</summary>
    /// <param name="IsFine">An event had a fraction that no wheel gives, so this is a trackpad, also when a later event has a whole number.</param>
    private readonly record struct Gesture(FingerDrag Drag, bool IsFine, float StartX, float StartY, ulong LastTime);

    private readonly PageScroll _pages = new();

    /// <summary>Forgets the gesture.</summary>
    public void Reset() => _gesture = null;

    /// <param name="turn">The event.</param>
    /// <param name="pixelsPerPoint">The output pixels of one point of the display.</param>
    /// <param name="viewport">The place of the image on the output.</param>
    /// <param name="sink">The game.</param>
    public void Turn(WheelTurn turn, float pixelsPerPoint, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (turn is { X: 0, Y: 0 })
        {
            // The fingers left the trackpad (SDL_SendMouseWheelStop).
            _gesture = null;
            return;
        }

        (int x, int y, bool inside) = viewport.Map(turn.PointerX, turn.PointerY);
        if (!inside)
        {
            return;
        }

        if (input.ButtonState != 0)
        {
            // A drag with a button goes on. The map under a box or a unit in the hand stays.
            _gesture = null;
            input.Wheel(turn.Y, turn.PointerX, turn.PointerY, viewport, sink);
            return;
        }

        if (_gesture is not { } gesture || turn.Milliseconds > gesture.LastTime + GestureMilliseconds)
        {
            gesture = new(sink.DragAt(x, y), IsFine: false, turn.PointerX, turn.PointerY, LastTime: turn.Milliseconds);
            (_restX, _restY) = (0, 0);
            _pages.Start(turn.Milliseconds);
        }

        bool isFine = gesture.IsFine || !unit.IsOfNotches(turn.X) || !unit.IsOfNotches(turn.Y);
        _gesture = gesture with { IsFine = isFine, LastTime = turn.Milliseconds };
        if (gesture.Drag is { Target: not FingerDragTarget.Map, TurnsPages: false })
        {
            input.Wheel(turn.Y, gesture.StartX, gesture.StartY, viewport, sink);
            return;
        }

        float distance = isFine ? unit.Points * pixelsPerPoint / viewport.Scale : WheelUnit.NotchDistance;
        // A positive x shows what is to the right, so the map goes to the left. The system has already
        // turned both axes for natural scrolling, and the map goes where the system says.
        (float right, float down) = (-turn.X, turn.Y);
        if (input.ShiftHeld)
        {
            // macOS turns the axis for Shift itself and leaves y at 0.
            (right, down) = (MathF.Abs(turn.X) > MathF.Abs(turn.Y) ? right : down, 0);
        }

        if (gesture.Drag.TurnsPages)
        {
            // A trackpad turns one page with a way up or down too, where no text takes it. Each notch of a
            // wheel turns one, and the animation of the page holds the next ones back.
            bool isForPages = isFine && gesture.Drag.Target != FingerDragTarget.List;
            TurnPage(turn, gesture, right: right * distance, down: down * distance, isFine: isFine, isForPages: isForPages, viewport, sink);
            return;
        }

        // A magnified picture moves first, so two fingers reach each part of it. The map takes the rest.
        (float mapRight, float mapDown) = view.Scroll(right * distance, down * distance, viewport);
        int wholeX = TakeWhole(ref _restX, distance: mapRight), wholeY = TakeWhole(ref _restY, distance: mapDown);
        if (wholeX != 0 || wholeY != 0)
        {
            sink.Pan(wholeX, wholeY);
        }
    }

    private void TurnPage(WheelTurn turn, Gesture gesture, float right, float down, bool isFine, bool isForPages, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (_pages.Add(right, down, turn.Milliseconds, isFine: isFine, takesVertical: isForPages) is { } isForward)
        {
            (int x, int y, _) = viewport.Map(gesture.StartX, gesture.StartY);
            sink.TurnPage(isForward: isForward, x, y);
        }
        else if (!isForPages && down != 0 && _pages.IsVertical)
        {
            input.Wheel(turn.Y, gesture.StartX, gesture.StartY, viewport, sink);
        }
    }

    private static int TakeWhole(ref float rest, float distance)
    {
        float way = Math.Clamp(rest + distance, min: -LongestDistance, max: LongestDistance);
        int whole = (int)way;
        rest = way - whole;
        return whole;
    }
}
