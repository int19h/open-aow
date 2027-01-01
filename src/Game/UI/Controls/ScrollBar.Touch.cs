using Aow.Rtl;

namespace Aow.Game.UI.Controls;

public partial class ScrollBar
{
    /// <summary>
    /// True for the press of a finger that starts to drag. It takes the grip from anywhere on the track
    /// (deviations.md section 362). A tap, a mouse and a trackpad keep the step toward the place of the press.
    /// </summary>
    protected bool IsFingerDrag(ShiftStates shift) => !shift.AllowsCommand && ScrollType != Style.IncrementDecrement && TrackLength > 0;

    /// <summary>
    /// Takes the grip for a drag from <paramref name="point"/>. A press on the grip moves nothing. A press beside
    /// it brings the middle of the grip there. Both count in pixels of the screen along the bar.
    /// </summary>
    /// <returns>True when the position changed. The caller raises the change.</returns>
    protected bool TakeGrip(int point, int trackStart)
    {
        HeldPart = 5;
        int room = Math.Max(TrackLength - ThumbLength, val2: 0);
        int grip = Math.Min(TrackLength * Position / PositionCount, val2: room);
        int place = point - trackStart;
        int oldPosition = Position;
        if (place < grip || place >= grip + ThumbLength)
        {
            grip = Math.Clamp(place - (ThumbLength / 2), min: 0, max: room);
            SetPositionUnclamped(Math.Max(Math.Min((grip * PositionCount / TrackLength) + Min, val2: Max + 1 - NumberVisible), val2: Min));
        }

        TrackClickTarget = point - grip;
        return Position != oldPosition;
    }
}
