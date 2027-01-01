using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.UI.Controls;

public partial class ScrollBar
{
    private int LastPosition => Math.Max(_max + 1 - _numberVisible, val2: _min);

    private int GripRoom => Math.Max(TrackLength - ThumbLength, val2: 0);

    /// <summary>
    /// True for the press of a finger that starts to drag. It takes the grip from anywhere on the track
    /// (deviations.md section 362). A tap, a mouse and a trackpad keep the step toward the place of the press.
    /// </summary>
    protected bool IsFingerDrag(ShiftStates shift) => !shift.AllowsCommand && ScrollType != Style.IncrementDecrement && TrackLength > 0;

    /// <summary>The distance of the grip from the start of the track.</summary>
    protected int GripPlace()
        => GateSwitches.EmulateOriginalBugs
            ? GripScale.OriginalPlaceOf(_position, positionCount: PositionCount, trackLength: TrackLength, gripLength: ThumbLength)
            : GripScale.PlaceOf(_position, first: _min, last: LastPosition, room: GripRoom);

    /// <summary>
    /// Takes the grip for a drag from <paramref name="point"/>. A press on the grip moves nothing. A press beside
    /// it brings the middle of the grip there. Both count in pixels of the screen along the bar.
    /// </summary>
    /// <returns>True when the position changed. The caller raises the change.</returns>
    protected bool TakeGrip(int point, int trackStart)
    {
        HeldPart = ScrollPart.Tab;
        int grip = GripPlace();
        int place = point - trackStart;
        if (place >= grip && place < grip + ThumbLength)
        {
            TrackClickTarget = point - grip;
            return false;
        }

        grip = Math.Clamp(place - (ThumbLength / 2), min: 0, max: GripRoom);
        TrackClickTarget = point - grip;
        return MoveGrip(grip);
    }

    /// <summary>Moves the held grip to <paramref name="point"/>, and tells a change when the position is another one.</summary>
    protected void DragGrip(int point)
    {
        if (MoveGrip(point - TrackClickTarget))
        {
            IsDrawn = false;
            RaiseChange();
        }
    }

    // The place keeps its position while the grip does not move, because several positions can share one place.
    private bool MoveGrip(int place)
    {
        int oldPosition = _position;
        if (TrackLength <= 0)
        {
            return false;
        }

        if (GateSwitches.EmulateOriginalBugs)
        {
            int position = GripScale.OriginalPositionOf(place, first: _min, positionCount: PositionCount, trackLength: TrackLength);
            _position = Math.Min(Math.Max(position, val2: _min), val2: _max + 1 - _numberVisible);
        }
        else if (Math.Clamp(place, min: 0, max: GripRoom) != GripPlace())
        {
            _position = GripScale.PositionOf(place, first: _min, last: LastPosition, room: GripRoom);
        }

        return _position != oldPosition;
    }

    protected override void ReleaseOwnPress()
    {
        base.ReleaseOwnPress();
        HeldUpdateCount = 0;
        HeldPart = ScrollPart.None;
    }
}
