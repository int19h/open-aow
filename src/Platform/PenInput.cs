using Aow.Game.Host;

namespace Aow.Platform;

/// <summary>Pen hover, tip history and Apple Pencil actions as mouse input.</summary>
public sealed class PenInput(InputMapper input, TouchGestures touch)
{
    private const byte RightButton = 3;

    private (float X, float Y)? _hoverPoint;
    private (float X, float Y)? _lastTipPoint;
    private bool _tipDown;
    private bool _squeezing;

    public bool IsHovering { get; private set; }

    public (float X, float Y)? Pointer => IsHovering ? _hoverPoint : null;

    public bool EdgeScrollAllowed => !IsHovering;

    public void Hover(float x, float y, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (_tipDown || touch.ContactActive)
        {
            return;
        }

        _hoverPoint = (x, y);
        IsHovering = true;
        touch.MouseUsed();
        input.Motion(x, y, state: input.ButtonState, viewport, sink);
    }

    public void Motion(bool tipDown, float x, float y, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (tipDown)
        {
            Tip(down: true, x, y, viewport, sink);
            return;
        }

        Hover(x, y, viewport, sink);
    }

    public void Tip(bool down, float x, float y, DisplayViewport viewport, IDisplayEvents sink)
    {
        _lastTipPoint = (x, y);
        _tipDown = down;
        if (down)
        {
            HoverEnd(sink);
        }
    }

    public void FingerDown(IDisplayEvents sink) => HoverEnd(sink);

    public void HoverEnd(IDisplayEvents sink)
    {
        if (!IsHovering)
        {
            return;
        }

        IsHovering = false;
        _hoverPoint = null;
        input.Leave(sink);
    }

    public void SqueezeBegin(bool enabled, ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (!enabled)
        {
            SqueezeEnd(milliseconds, viewport, sink);
            return;
        }

        if (_squeezing || Point() is not { } point)
        {
            return;
        }

        if (_tipDown)
        {
            touch.CancelActive(milliseconds, viewport, sink);
        }

        _squeezing = true;
        MoveTo(point, viewport, sink);
        input.Button(RightButton, down: true, milliseconds, point.X, point.Y, viewport, sink, detectDouble: false);
    }

    public void SqueezeEnd(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (!_squeezing)
        {
            return;
        }

        _squeezing = false;
        (float x, float y) = Point() ?? _lastTipPoint ?? (0, 0);
        input.Button(RightButton, down: false, milliseconds, x, y, viewport, sink, detectDouble: false);
    }

    public void DoubleTap(bool enabled, ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (!enabled || _squeezing || Point() is not { } point)
        {
            return;
        }

        MoveTo(point, viewport, sink);
        input.Button(RightButton, down: true, milliseconds, point.X, point.Y, viewport, sink, detectDouble: false);
        input.Button(RightButton, down: false, milliseconds, point.X, point.Y, viewport, sink, detectDouble: false);
    }

    public void Away(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink) => Cancel(milliseconds, viewport, sink);

    public void Cancel(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (_tipDown)
        {
            touch.CancelActive(milliseconds, viewport, sink);
        }

        SqueezeEnd(milliseconds, viewport, sink);
        _tipDown = false;
        HoverEnd(sink);
        touch.MouseRemoved();
    }

    private (float X, float Y)? Point() => IsHovering ? _hoverPoint : _lastTipPoint;

    private void MoveTo((float X, float Y) point, DisplayViewport viewport, IDisplayEvents sink)
        => input.Motion(point.X, point.Y, state: input.ButtonState, viewport, sink);
}
