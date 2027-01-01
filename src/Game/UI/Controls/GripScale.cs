namespace Aow.Game.UI.Controls;

/// <summary>
/// The place of the grip on its track for a position, and the position for a place (deviations.md section 362). The
/// first position is at the start of the track and the last one at its end. The room is the part of the track that
/// the grip leaves free.
/// </summary>
internal static class GripScale
{
    public static int PlaceOf(int position, int first, int last, int room)
        => last <= first || room <= 0 ? 0 : Scale(Math.Clamp(position, min: first, max: last) - first, from: last - first, to: room);

    public static int PositionOf(int place, int first, int last, int room)
        => last <= first || room <= 0 ? first : first + Scale(Math.Clamp(place, min: 0, max: room), from: room, to: last - first);

    /// <summary>
    /// The place in the original. It leaves the lowest position out, and it divides by all positions, also by those
    /// that only the end of the track shows.
    /// </summary>
    public static int OriginalPlaceOf(int position, int positionCount, int trackLength, int gripLength)
    {
        int place = trackLength * position / positionCount;
        return place + gripLength > trackLength ? trackLength - gripLength : place;
    }

    /// <summary>The position in the original, before the bar limits it.</summary>
    public static int OriginalPositionOf(int place, int first, int positionCount, int trackLength)
        => (place * positionCount / trackLength) + first;

    // To the nearest whole number, for values that are not negative.
    private static int Scale(int value, int from, int to) => (int)(((2L * value * to) + from) / (2L * from));
}
