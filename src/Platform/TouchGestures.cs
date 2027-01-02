using Aow.Game.Host;
using Aow.Rtl;

namespace Aow.Platform;

/// <summary>
/// One finger as a two-button mouse. A tap is a left click, a finger that stays down is the right
/// button until it lifts. A finger that moves first scrolls the map or the list under it, turns the
/// page of a book when it goes to the side, and drags with the left button elsewhere. The press waits until the gesture is known, so a hold never clicks
/// left. Coordinates are output pixels. On a phone the finger is the pointer from the start, until a
/// mouse moves.
/// </summary>
public sealed class TouchGestures(InputMapper input, bool isPhone = false)
{
    public const int HoldMilliseconds = 450;
    public const int DoubleTapMilliseconds = 500;
    private const byte LeftButton = 1, RightButton = 3;
    // A swipe over a book that goes this many times farther up or down than to the side is none.
    private const int SwipeEndRatio = 2;

    private readonly bool _isPhone = isPhone;
    private Phase _phase;
    private ulong _finger;
    private ulong _start;
    private float _startX, _startY, _x, _y;
    private (ulong Time, float X, float Y)? _lastTap;
    // The viewport of a tap's press. The release is a click on the same image point, also when the image got another size since.
    private DisplayViewport _tapViewport;
    private FingerDrag _drag;
    // Where the finger started, in image pixels, and the part of its way that made no whole step yet.
    private int _dragX, _dragY;
    private float _restX, _restY;

    private enum Phase
    {
        Idle,
        Undecided,
        Dragging,
        Scrolling,
        // The finger swipes over the pages of a book. One finger turns one page.
        Paging,
        PageTurned,
        Holding,
        // The left button is down since the last pump. The next one releases it, so the game draws the press.
        Tapped,
    }

    /// <summary>How much larger than the image the glass shows it. The finger's tolerance shrinks with it.</summary>
    public float Magnification { get; set; } = 1;

    /// <summary>True while no button is down, so a second finger can start a pinch.</summary>
    public bool CanYield => _phase is Phase.Idle or Phase.Undecided or Phase.Scrolling or Phase.Paging or Phase.PageTurned;

    /// <summary>True after a finger was the last pointer. A mouse event ends it. No cursor shows meanwhile.</summary>
    public bool IsActive { get; private set; } = isPhone;

    /// <summary>True until a contact lifts and its tap release reaches the next pump.</summary>
    public bool ContactActive => _phase != Phase.Idle;

    internal ulong? ActiveFinger => _phase == Phase.Idle ? null : _finger;

    /// <summary>The finger's place, or null when it left the image's edge, where the map scrolls.</summary>
    public (float X, float Y)? Pointer { get; private set; }

    /// <summary>Forgets the finger. The owner releases a held button first, with <see cref="InputMapper.ReleaseButtons"/>.</summary>
    public void Reset()
    {
        _phase = Phase.Idle;
        _lastTap = null;
        IsActive = _isPhone;
        Pointer = null;
    }

    public void MouseUsed()
    {
        if (_phase == Phase.Idle)
        {
            IsActive = false;
            _lastTap = null;
        }
    }

    /// <summary>The last mouse is gone, so a phone's pointer is the finger again. Until one touches, nothing shows.</summary>
    public void MouseRemoved()
    {
        if (!IsActive && _isPhone)
        {
            IsActive = true;
            Pointer = null;
        }
    }

    public void Down(ulong finger, ulong milliseconds, float x, float y, DisplayViewport viewport, IDisplayEvents sink)
    {
        FinishTap(milliseconds, sink);
        if (_phase != Phase.Idle)
        {
            // A second finger does nothing.
            return;
        }

        _phase = Phase.Undecided;
        _finger = finger;
        _start = milliseconds;
        (_startX, _startY, _x, _y) = (x, y, x, y);
        IsActive = true;
        Pointer = (x, y);
        input.Motion(x, y, state: 0, viewport, sink, source: PointerSource.Finger);
    }

    public void Move(ulong finger, float x, float y, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (finger != _finger || _phase is Phase.Idle or Phase.Tapped)
        {
            return;
        }

        if (_phase == Phase.Undecided)
        {
            if (Distance(x - _startX, y - _startY) <= Slop(viewport))
            {
                return;
            }

            _lastTap = null;
            (_dragX, _dragY, bool inside) = viewport.Map(_startX, _startY);
            _drag = inside ? sink.DragAt(_dragX, _dragY) : default;
            bool isSwipe = _drag.TurnsPages && Math.Abs(x - _startX) > Math.Abs(y - _startY);
            if (isSwipe || _drag.Target != FingerDragTarget.Mouse)
            {
                _phase = isSwipe ? Phase.Paging : Phase.Scrolling;
                (_restX, _restY) = (0, 0);
                // The finger points at nothing while it scrolls, and does not scroll the map at the edge too.
                Pointer = null;
                input.Leave(sink);
            }
            else
            {
                StartDrag(viewport, sink);
            }
        }

        if (_phase == Phase.Paging && Math.Abs(y - _startY) > SwipeEndRatio * Math.Abs(x - _startX))
        {
            // The first step was to the side and the way is not. The scroll or the drag starts at the press.
            if (_drag.Target == FingerDragTarget.Mouse)
            {
                StartDrag(viewport, sink);
            }
            else
            {
                _phase = Phase.Scrolling;
            }
        }

        if (_phase is Phase.Paging or Phase.PageTurned)
        {
            float way = (x - _startX) / viewport.Scale;
            if (_phase == Phase.Paging && Math.Abs(way) >= PageScroll.PageDistance)
            {
                _phase = Phase.PageTurned;
                // The page goes with the finger.
                sink.TurnPage(isForward: way < 0, _dragX, _dragY);
            }

            return;
        }

        if (_phase == Phase.Scrolling)
        {
            Scroll(x, y, viewport, sink);
            return;
        }

        (_x, _y) = (x, y);
        Pointer = (x, y);
        input.Motion(x, y, state: _phase == Phase.Dragging ? 1u : 4u, viewport, sink, source: PointerSource.Finger);
    }

    private void StartDrag(DisplayViewport viewport, IDisplayEvents sink)
    {
        _phase = Phase.Dragging;
        input.FingerPress(LeftButton, _startX, _startY, viewport: viewport, sink: sink);
    }

    public void Up(ulong finger, ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (finger != _finger)
        {
            return;
        }

        switch (_phase)
        {
            case Phase.Undecided when milliseconds >= _start + HoldMilliseconds && AtEdge(viewport):
                // The finger scrolled the map, so its lift clicks nothing.
                _phase = Phase.Idle;
                _lastTap = null;
                LeaveEdge(viewport, sink);
                break;
            case Phase.Undecided:
                // A second tap clicks where the first tap was. The move was measured from this finger's own down.
                // The double click reads the last motion, so the lift moves the pointer there before the press.
                bool twice = false;
                if (_lastTap is { } tap && _start - tap.Time <= DoubleTapMilliseconds && Distance(_startX - tap.X, _startY - tap.Y) <= 3 * Slop(viewport))
                {
                    twice = true;
                    _lastTap = null;
                    (_x, _y) = (tap.X, tap.Y);
                    Pointer = (tap.X, tap.Y);
                    input.Motion(_x, _y, state: 0, viewport, sink, source: PointerSource.Finger);
                }
                else
                {
                    _lastTap = (_start, _x, _y);
                }

                _phase = Phase.Tapped;
                _tapViewport = viewport;
                input.FingerPress(LeftButton, _x, _y, viewport: viewport, sink: sink, tap: true, twice: twice);
                break;
            case Phase.Dragging:
                Release(LeftButton, milliseconds, viewport, sink);
                break;
            case Phase.Scrolling:
            case Phase.Paging:
            case Phase.PageTurned:
                _phase = Phase.Idle;
                break;
            case Phase.Holding:
                Release(RightButton, milliseconds, viewport, sink);
                break;
            case Phase.Idle:
            case Phase.Tapped:
            default:
                break;
        }
    }

    /// <summary>
    /// The system took the finger. A press that began ends, and one that did not never comes. A tap whose finger lifted
    /// before is complete, so its release comes now, at the place of the press.
    /// </summary>
    public void Cancel(ulong finger, ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (finger == _finger && _phase is Phase.Undecided or Phase.Dragging or Phase.Holding)
        {
            if (_phase is Phase.Dragging or Phase.Holding)
            {
                input.ReleaseButtons(sink);
            }

            _phase = Phase.Idle;
            _lastTap = null;
            LeaveEdge(viewport, sink);
            return;
        }

        if (finger == _finger)
        {
            FinishTap(milliseconds, sink);
        }

        Up(finger, milliseconds, viewport, sink);
    }

    /// <summary>A pen action takes over its own contact. The rest of that contact clicks nothing.</summary>
    public void CancelActive(ulong finger, ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (_phase != Phase.Idle && finger == _finger)
        {
            Cancel(finger, milliseconds, viewport, sink);
        }
    }

    /// <summary>
    /// The image got another size below the finger. What it held is at another place now, so the rest of this contact does
    /// nothing. The press gets its release, and the way of the finger does not jump from the old image to the new one. A tap
    /// that is complete clicks where it was pressed. The caller has the new viewport already.
    /// The place of a finger that lifted before is forgotten too. It can be at the edge now, where a pointer scrolls the map.
    /// </summary>
    public void DisplayChanged(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (ActiveFinger is { } finger)
        {
            CancelActive(finger, milliseconds, viewport, sink);
        }

        _lastTap = null;
        if (Pointer is not null)
        {
            Pointer = null;
            input.Leave(sink);
        }
    }

    /// <summary>The finger became part of a pinch, so it clicks nothing.</summary>
    public void Yield(DisplayViewport viewport, IDisplayEvents sink)
    {
        if (_phase == Phase.Undecided)
        {
            _phase = Phase.Idle;
            _lastTap = null;
            LeaveEdge(viewport, sink);
        }
        else if (_phase is Phase.Scrolling or Phase.Paging or Phase.PageTurned)
        {
            _phase = Phase.Idle;
        }
    }

    /// <summary>Releases a tap the previous pump left down, so the game drew the press.</summary>
    public void ReleasePendingTap(ulong milliseconds, IDisplayEvents sink) => FinishTap(milliseconds, sink);

    /// <summary>A finger that is still down past the hold limit becomes the right button. At the edge it keeps scrolling the map.</summary>
    public void SettleHold(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        // At the edge a finger that stays down scrolls the map.
        if (_phase == Phase.Undecided && milliseconds >= _start + HoldMilliseconds && !AtEdge(viewport))
        {
            _phase = Phase.Holding;
            _lastTap = null;
            input.FingerPress(RightButton, _x, _y, viewport: viewport, sink: sink);
        }
    }

    private void Scroll(float x, float y, DisplayViewport viewport, IDisplayEvents sink)
    {
        _restX += (x - _x) / viewport.Scale;
        _restY += (y - _y) / viewport.Scale;
        (_x, _y) = (x, y);
        if (_drag.Target == FingerDragTarget.Map)
        {
            int wholeX = (int)_restX, wholeY = (int)_restY;
            _restX -= wholeX;
            _restY -= wholeY;
            if (wholeX != 0 || wholeY != 0)
            {
                sink.Pan(wholeX, wholeY);
            }

            return;
        }

        // A finger that moves down brings back what is above, as a wheel that rolls away from the user.
        int steps = (int)(_restY / _drag.StepHeight);
        if (steps != 0)
        {
            _restY -= steps * _drag.StepHeight;
            sink.MouseWheel(steps, shift: ShiftStates.None, _dragX, _dragY);
        }
    }

    private void FinishTap(ulong milliseconds, IDisplayEvents sink)
    {
        if (_phase == Phase.Tapped)
        {
            Release(LeftButton, milliseconds, viewport: _tapViewport, sink);
        }
    }

    private void Release(byte button, ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        _phase = Phase.Idle;
        input.Button(button, down: false, milliseconds: milliseconds, _x, _y, viewport, sink, finger: true);
        LeaveEdge(viewport, sink);
    }

    // A mouse pointer can rest at the edge and scroll. A lifted finger is nowhere, so the scroll stops.
    private void LeaveEdge(DisplayViewport viewport, IDisplayEvents sink)
    {
        if (AtEdge(viewport))
        {
            Pointer = null;
            input.Leave(sink);
        }
    }

    private bool AtEdge(DisplayViewport viewport)
    {
        (int x, int y, bool inside) = viewport.Map(_x, _y);
        return !inside || x <= 1 || y <= 1 || x >= viewport.Width - 2 || y >= viewport.Height - 2;
    }

    private float Slop(DisplayViewport viewport) => Math.Max(8, viewport.OutputWidth / 100f) / Magnification;

    private static float Distance(float x, float y) => MathF.Sqrt((x * x) + (y * y));
}
