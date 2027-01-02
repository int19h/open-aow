namespace Aow.Platform;

/// <summary>
/// A scroll to the side over the pages of a book. It turns one page, whatever follows. A trackpad goes on
/// with events after the fingers left it, and they get weaker. A new swipe in the middle of them has no
/// mark. It counts after the strength was low for a while and when it is close to that of the swipe
/// before. So one swipe never turns two pages, and a gentle second swipe in the middle can be lost.
/// </summary>
internal sealed class PageScroll
{
    /// <summary>The way to the side that turns a page, in pixels of the image. It is more than a finger slips and less than a swipe.</summary>
    public const int PageDistance = 40;

    // The strength is the way in this time. It holds a few events of every trackpad.
    private const int SampleMilliseconds = 50;

    // A hand that slows down and goes on in the same swipe is faster than this.
    private const int LowMilliseconds = 200;

    private bool _hasTurned, _wasLow;
    // The way of the gesture, positive to the right and down.
    private float _right, _down;
    private ulong _sampleStart, _lastStrongTime, _lastTime;
    private float _sample, _highest;

    /// <summary>True while the gesture goes up and down and turned no page.</summary>
    public bool IsVertical => !_hasTurned && MathF.Abs(_down) >= MathF.Abs(_right);

    public void Start(ulong milliseconds)
    {
        (_hasTurned, _wasLow) = (false, false);
        (_right, _down) = (0, 0);
        (_sampleStart, _lastStrongTime, _lastTime) = (milliseconds, milliseconds, milliseconds);
        (_sample, _highest) = (0, 0);
    }

    /// <summary>Adds the way of an event.</summary>
    /// <param name="right">The way to the right, in pixels of the image.</param>
    /// <param name="down">The way down. It only tells whether the gesture goes to the side.</param>
    /// <param name="milliseconds">The time of the event.</param>
    /// <returns>True for the next page, false for the page before, or null for no turn.</returns>
    public bool? Add(float right, float down, ulong milliseconds)
    {
        Measure(right, milliseconds);
        if (_hasTurned && IsNewSwipe)
        {
            Start(milliseconds);
        }

        _right += right;
        _down += down;
        if (_hasTurned || IsVertical || MathF.Abs(_right) < PageDistance)
        {
            return null;
        }

        // A hand that was slow before the page turned says nothing about the events after it.
        (_hasTurned, _wasLow, _lastStrongTime) = (true, false, milliseconds);
        // The page goes with the fingers, so a way to the left shows the next one.
        return _right < 0;
    }

    private bool IsNewSwipe => _wasLow && MathF.Abs(_sample) >= _highest * 3 / 4;

    private void Measure(float right, ulong milliseconds)
    {
        if (milliseconds >= _sampleStart + SampleMilliseconds)
        {
            float strength = MathF.Abs(_sample);
            if (strength > _highest / 3)
            {
                _lastStrongTime = _lastTime;
            }

            _highest = Math.Max(_highest, strength);
            (_sampleStart, _sample) = (milliseconds, 0);
            // It stays, because a new swipe needs a few samples to get strong.
            _wasLow |= milliseconds >= _lastStrongTime + LowMilliseconds;
        }

        _sample += right;
        _lastTime = milliseconds;
    }
}
