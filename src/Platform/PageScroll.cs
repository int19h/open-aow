namespace Aow.Platform;

/// <summary>
/// A scroll over the pages of a book. It turns one page, whatever follows. A trackpad goes on with
/// events after the fingers left it, and they get weaker. A new swipe in the middle of them is strong
/// again, and that is how it shows.
/// </summary>
internal sealed class PageScroll
{
    /// <summary>The way to the side that turns a page, in pixels of the image. It is more than a finger slips and less than a swipe.</summary>
    public const int PageDistance = 40;

    // The strength is the way in this time. It holds a few events of every trackpad.
    private const int SampleMilliseconds = 50;

    // No event for this long is a rest. The last weak events come up to 100 milliseconds apart.
    private const int RestMilliseconds = 150;

    private bool _hasTurned;
    // The way of the gesture, positive to the right and down.
    private float _right, _down;
    private ulong _sampleStart, _lastTime;
    private float _sample, _highest, _lowest;

    /// <summary>True while the gesture goes up and down and turned no page.</summary>
    public bool IsVertical => !_hasTurned && MathF.Abs(_down) >= MathF.Abs(_right);

    public void Start(ulong milliseconds)
    {
        _hasTurned = false;
        (_right, _down) = (0, 0);
        (_sampleStart, _lastTime) = (milliseconds, milliseconds);
        (_sample, _highest, _lowest) = (0, 0, 0);
    }

    /// <summary>Adds the way of an event.</summary>
    /// <param name="right">The way to the right, in pixels of the image.</param>
    /// <param name="down">The way down.</param>
    /// <param name="milliseconds">The time of the event.</param>
    /// <param name="isFine">The event is from a trackpad. The notches of a wheel have no end that shows, so they wait for the end of the gesture.</param>
    /// <param name="takesVertical">A way up or down turns a page too. Otherwise something else takes it.</param>
    /// <returns>True for the next page, false for the page before, or null for no turn.</returns>
    public bool? Add(float right, float down, ulong milliseconds, bool isFine, bool takesVertical)
    {
        float way = MathF.Abs(right) > MathF.Abs(down) ? right : down;
        if (IsNewSwipe(way, milliseconds) && _hasTurned && isFine)
        {
            _hasTurned = false;
            (_right, _down) = (0, 0);
            (_highest, _lowest) = (0, 0);
        }

        _right += right;
        _down += down;
        float distance = IsVertical ? _down : _right;
        if (_hasTurned || (IsVertical && !takesVertical) || MathF.Abs(distance) < PageDistance)
        {
            return null;
        }

        _hasTurned = true;
        // The page goes with the fingers, so a way to the left or up shows the next one.
        return distance < 0;
    }

    private bool IsNewSwipe(float way, ulong milliseconds)
    {
        if (milliseconds > _lastTime + RestMilliseconds)
        {
            _highest = Math.Max(_highest, MathF.Abs(_sample));
            (_sampleStart, _sample, _lowest) = (milliseconds, 0, 0);
        }
        else if (milliseconds >= _sampleStart + SampleMilliseconds)
        {
            float strength = MathF.Abs(_sample);
            _lowest = strength > _highest ? strength : Math.Min(_lowest, strength);
            _highest = Math.Max(_highest, strength);
            (_sampleStart, _sample) = (milliseconds, 0);
        }

        _lastTime = milliseconds;
        _sample += way;
        // Nothing is lower than a highest of 0, and then no sample of this swipe is complete.
        return _highest > 0 && _lowest <= _highest / 3 && MathF.Abs(_sample) >= Math.Max(PageDistance / 2, 3 * _lowest);
    }
}
