namespace Aow.Platform;

/// <summary>
/// The pinch events of SDL at ea7a2da, for two fingers on a trackpad. SDL documents the scale of an event as
/// the change since the event before. On macOS and Android it is. On X11 and Wayland the source passes
/// the number of the system on, which counts from the start of the pinch.
/// </summary>
public sealed class TrackpadPinch(string? videoDriver)
{
    private readonly bool _countsFromStart = videoDriver is "x11" or "wayland";
    // The last scale since the start, or null while no pinch is under way.
    private float? _scale;

    /// <summary>A pinch starts. A second start without an end goes on with the pinch under way.</summary>
    /// <param name="hasFingers">Fingers are on the glass. Android reports their pinch too, and their touches zoom already.</param>
    public void Begin(bool hasFingers) => _scale = hasFingers ? null : _scale ?? 1;

    /// <summary>The change of the size since the event before, or null for none.</summary>
    public float? Update(float scale)
    {
        if (_scale is not { } lastScale || !(scale > 0) || !float.IsFinite(scale))
        {
            return null;
        }

        if (!_countsFromStart)
        {
            return scale;
        }

        _scale = scale;
        return scale / lastScale;
    }

    /// <summary>True when a pinch was under way.</summary>
    public bool End()
    {
        bool wasUnderWay = _scale is not null;
        _scale = null;
        return wasUnderWay;
    }
}
