using Aow.Game.Host;

namespace Aow.Platform;

public enum PencilSqueezeAction
{
    Begin,
    Continue,
    End,
}

/// <summary>Pen hover, tip history and Apple Pencil actions as mouse input.</summary>
public sealed class PenInput(InputMapper input, TouchGestures touch)
{
    private (float X, float Y)? _hoverPoint;
    private (float X, float Y)? _lastTipPoint;
    private (int X, int Y)? _squeezePoint;
    private bool _tipDown;
    private ulong? _penFinger;
    private bool _restoreTouchAfterHover;

    public bool IsHovering { get; private set; }

    public (float X, float Y)? Pointer => IsHovering ? _hoverPoint : null;

    public bool EdgeScrollAllowed => !IsHovering;

    public void Hover(float x, float y, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (_tipDown || touch.ContactActive)
        {
            return;
        }

        if (!IsHovering)
        {
            _restoreTouchAfterHover = touch.IsActive;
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

    public void FingerDown(ulong finger, bool isPen, IDisplayEvents sink)
    {
        if (isPen)
        {
            _penFinger = finger;
        }

        HoverEnd(sink);
    }

    public void FingerUp(ulong finger, bool isPen)
    {
        if (isPen && _penFinger == finger)
        {
            _penFinger = null;
        }
    }

    public void HoverEnd(IDisplayEvents sink)
    {
        if (!IsHovering)
        {
            return;
        }

        IsHovering = false;
        _hoverPoint = null;
        if (_restoreTouchAfterHover)
        {
            touch.MouseRemoved();
        }

        _restoreTouchAfterHover = false;
        input.Leave(sink);
    }

    public void Squeeze(PencilSqueezeAction action, bool enabled, ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        switch (action)
        {
            case PencilSqueezeAction.Begin:
                SqueezeBegin(enabled, milliseconds, viewport, sink);
                break;
            case PencilSqueezeAction.End:
                SqueezeEnd(milliseconds, viewport, sink);
                break;
            case PencilSqueezeAction.Continue:
            default:
                break;
        }
    }

    public void SqueezeBegin(bool enabled, ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        SqueezeEnd(milliseconds, viewport, sink);
        if (!enabled || input.RightButtonHeld || Point() is not { } point)
        {
            return;
        }

        CancelPenContact(milliseconds, viewport, sink);
        MoveTo(point, viewport, sink);
        (int x, int y, _) = viewport.Map(point.X, point.Y);
        if (input.PenButton(down: true, x, y, sink))
        {
            _squeezePoint = (x, y);
        }
    }

    public void SqueezeEnd(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (_squeezePoint is not { } point)
        {
            return;
        }

        _squeezePoint = null;
        _ = input.PenButton(down: false, point.X, point.Y, sink);
    }

    public void DoubleTap(bool enabled, ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (_squeezePoint.HasValue)
        {
            SqueezeEnd(milliseconds, viewport, sink);
            return;
        }

        if (!enabled || input.RightButtonHeld || Point() is not { } point)
        {
            return;
        }

        MoveTo(point, viewport, sink);
        (int x, int y, _) = viewport.Map(point.X, point.Y);
        if (input.PenButton(down: true, x, y, sink))
        {
            _ = input.PenButton(down: false, x, y, sink);
        }
    }

    public void DisplayChanged(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        SqueezeEnd(milliseconds, viewport, sink);
        _lastTipPoint = null;
        HoverEnd(sink);
    }

    public void Away(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink) => Cancel(milliseconds, viewport, sink);

    public void Cancel(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        CancelPenContact(milliseconds, viewport, sink);
        SqueezeEnd(milliseconds, viewport, sink);
        _tipDown = false;
        _penFinger = null;
        HoverEnd(sink);
    }

    private (float X, float Y)? Point() => IsHovering ? _hoverPoint : _lastTipPoint;

    private void MoveTo((float X, float Y) point, DisplayViewport viewport, IDisplayEvents sink)
        => input.Motion(point.X, point.Y, state: input.ButtonState, viewport, sink);

    private void CancelPenContact(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (_tipDown && _penFinger is { } finger && touch.ActiveFinger == finger)
        {
            touch.CancelActive(finger, milliseconds, viewport, sink);
        }
    }
}
