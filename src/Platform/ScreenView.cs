using Aow.Game.Host;

namespace Aow.Platform;

/// <summary>
/// The magnifier between the image and the glass. Two fingers zoom about their midpoint and pan, and
/// a pinch on a trackpad zooms about the pointer.
/// The game knows nothing of it: the image is drawn through it, and every point goes back through it.
/// Glass points are output pixels. Image points are output pixels of the unmagnified view.
/// </summary>
public sealed class ScreenView
{
    public const float MaximumZoom = 4;
    // A view this close to the whole image shows the whole image.
    private const float SnapZoom = 1.08f;

    private readonly List<(ulong Finger, float X, float Y)> _fingers = [];
    private float _offsetX, _offsetY, _lift;
    private float _panX, _panY;
    private (float X, float Y, float Span) _applied;
    private bool _pinching;
    // The viewport that the offsets belong to.
    private DisplayViewport? _placed;

    public float Zoom { get; private set; } = 1;

    /// <summary>True while a finger is on the glass.</summary>
    public bool HasFingers => _fingers.Count > 0;

    /// <summary>Takes a finger. True when it belongs to the pinch, and nothing else uses it then.</summary>
    public bool Down(ulong finger, float x, float y, bool mayPinch)
    {
        if (_pinching)
        {
            return true;
        }

        _fingers.Add((finger, x, y));
        if (_fingers.Count != 2 || !mayPinch)
        {
            return _fingers.Count > 1;
        }

        _pinching = true;
        _applied = Pair();
        return true;
    }

    /// <summary>True when the move belongs to a pinch. <see cref="Apply"/> gives it effect.</summary>
    public bool Move(ulong finger, float x, float y)
    {
        int index = _fingers.FindIndex(entry => entry.Finger == finger);
        if (index >= 0)
        {
            _fingers[index] = (finger, x, y);
        }

        return _pinching;
    }

    /// <summary>Moves the view by what both fingers did since the last call. The two report one after
    /// the other, and the midpoint drifts when each makes a step.</summary>
    public void Apply(DisplayViewport viewport)
    {
        if (!_pinching || _fingers.Count < 2)
        {
            return;
        }

        (float oldX, float oldY, float oldSpan) = _applied;
        _applied = Pair();
        (float newX, float newY, float newSpan) = _applied;

        Magnify(newSpan / Math.Max(oldSpan, 1), oldX, oldY, viewport);
        float pixel = Zoom * viewport.Scale;
        (float restX, float restY) = Scroll((newX - oldX) / pixel, (newY - oldY) / pixel, viewport);
        _panX += restX;
        _panY += restY;
    }

    /// <summary>Makes the image larger by a factor, or smaller. The image point at the place on the glass stays there.</summary>
    public void Magnify(float factor, float x, float y, DisplayViewport viewport)
    {
        float zoom = Math.Clamp(Zoom * factor, 1, MaximumZoom);
        _offsetX = x - ((x - _offsetX) * (zoom / Zoom));
        _offsetY = y + _lift - ((y + _lift - _offsetY) * (zoom / Zoom));
        Zoom = zoom;
        Clamp(viewport);
    }

    /// <summary>
    /// A gesture that magnified has ended. A view close to the whole image shows the whole image. While a
    /// finger is on the glass the view waits for its lift.
    /// </summary>
    public void EndMagnify()
    {
        if (!HasFingers)
        {
            Snap();
        }
    }

    private void Snap()
    {
        if (Zoom < SnapZoom)
        {
            (Zoom, _offsetX, _offsetY) = (1, 0, 0);
        }
    }

    /// <summary>Moves the view over the image, as far as the image goes. The way is in image pixels.</summary>
    /// <returns>The way that is left at the end of the image.</returns>
    public (float X, float Y) Scroll(float x, float y, DisplayViewport viewport)
    {
        if (Zoom == 1)
        {
            return (x, y);
        }

        float pixel = Zoom * viewport.Scale;
        float wantedX = _offsetX + (x * pixel), wantedY = _offsetY + (y * pixel);
        (_offsetX, _offsetY) = (wantedX, wantedY);
        Clamp(viewport);
        return ((wantedX - _offsetX) / pixel, (wantedY - _offsetY) / pixel);
    }

    /// <summary>True when the finger belonged to a pinch. The pinch lasts until both fingers lift.</summary>
    public bool Up(ulong finger)
    {
        bool pinched = _pinching;
        _ = _fingers.RemoveAll(entry => entry.Finger == finger);
        if (_fingers.Count == 0)
        {
            _pinching = false;
        }

        // The first finger of a pinch that lifts ends it. The last finger of all ends what a trackpad left.
        if (_fingers.Count < (pinched ? 2 : 1))
        {
            Snap();
        }

        return pinched;
    }

    /// <summary>Forgets the fingers. Every gesture that magnified ends.</summary>
    public void ReleaseFingers()
    {
        _fingers.Clear();
        _pinching = false;
        (_panX, _panY) = (0, 0);
        Snap();
    }

    /// <summary>The whole image pixels that the fingers moved past the end of the view since the last call.</summary>
    public (int X, int Y) TakePan()
    {
        int x = (int)_panX, y = (int)_panY;
        _panX -= x;
        _panY -= y;
        return (x, y);
    }

    /// <summary>Raises the view so that the keyboard does not cover the image rows from top to bottom.</summary>
    public void LiftAbove(int top, int bottom, DisplayViewport viewport)
    {
        float glassTop = GlassRow(top, viewport);
        float glassBottom = GlassRow(bottom, viewport);
        // A keyboard in landscape covers a little more than the lower half.
        _lift = glassBottom > viewport.OutputHeight * 0.35f ? Math.Max(0, glassTop - (viewport.OutputHeight * 0.1f)) : 0;
    }

    public void Lower() => _lift = 0;

    public (float X, float Y) ToImage(float x, float y) => ((x - _offsetX) / Zoom, (y + _lift - _offsetY) / Zoom);

    /// <summary>The glass row of an image row.</summary>
    public float GlassRow(int row, DisplayViewport viewport) => ((viewport.Top + (row * viewport.Scale)) * Zoom) + _offsetY;

    /// <summary>
    /// Moves the view to glass or an image of another size. The image point in the middle of the glass stays there. It
    /// counts from the middle of the image, because the map keeps its middle too.
    /// </summary>
    public void Follow(DisplayViewport viewport)
    {
        (_offsetX, _offsetY) = OffsetsOn(viewport);
        _placed = viewport;
    }

    /// <summary>The image's place on the glass. On another viewport it is the place after <see cref="Follow"/>, and the view stays.</summary>
    public (float X, float Y, float Width, float Height) Place(DisplayViewport viewport)
    {
        (float offsetX, float offsetY) = OffsetsOn(viewport);
        return ((viewport.Left * Zoom) + offsetX, (viewport.Top * Zoom) + offsetY - _lift,
            viewport.Width * viewport.Scale * Zoom, viewport.Height * viewport.Scale * Zoom);
    }

    private (float X, float Y) OffsetsOn(DisplayViewport viewport)
    {
        (float x, float y) = (_offsetX, _offsetY);
        if (_placed is { } placed && placed != viewport && Zoom > 1)
        {
            (float oldX, float oldY) = MiddleOffset(placed);
            (float newX, float newY) = MiddleOffset(viewport);
            float scale = (float)viewport.Scale / placed.Scale;
            (x, y) = (newX + ((x - oldX) * scale), newY + ((y - oldY) * scale));
        }

        return Clamped(x, y, viewport);
    }

    // The offsets that show the middle of the image in the middle of the glass.
    private (float X, float Y) MiddleOffset(DisplayViewport viewport)
        => ((viewport.OutputWidth / 2f) - ((viewport.Left + (viewport.Width * viewport.Scale / 2f)) * Zoom),
            (viewport.OutputHeight / 2f) - ((viewport.Top + (viewport.Height * viewport.Scale / 2f)) * Zoom));

    private (float X, float Y, float Span) Pair()
    {
        (_, float firstX, float firstY) = _fingers[0];
        (_, float secondX, float secondY) = _fingers[1];
        return ((firstX + secondX) / 2, (firstY + secondY) / 2, MathF.Sqrt(((firstX - secondX) * (firstX - secondX)) + ((firstY - secondY) * (firstY - secondY))));
    }

    // The image covers the glass where it is large enough, and is centered where it is not.
    private void Clamp(DisplayViewport viewport) => (_offsetX, _offsetY) = Clamped(_offsetX, _offsetY, viewport);

    private (float X, float Y) Clamped(float x, float y, DisplayViewport viewport)
        => (ClampAxis(x, start: viewport.Left, length: viewport.Width * viewport.Scale, glass: viewport.OutputWidth),
            ClampAxis(y, start: viewport.Top, length: viewport.Height * viewport.Scale, glass: viewport.OutputHeight));

    private float ClampAxis(float offset, int start, int length, int glass)
    {
        // At the whole image the view is the viewport itself, to the pixel.
        if (Zoom == 1)
        {
            return 0;
        }

        float first = start * Zoom, size = length * Zoom;
        return size >= glass ? Math.Clamp(offset, glass - size - first, -first) : ((glass - size) / 2) - first;
    }
}
