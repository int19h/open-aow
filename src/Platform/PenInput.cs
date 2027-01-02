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
    private uint? _penId;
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
        input.Motion(x, y, state: input.ButtonState, viewport, sink, source: PointerSource.Pen);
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
        if (!enabled || Point() is not { } point)
        {
            return;
        }

        CancelPenContact(milliseconds, viewport, sink);
        if (!input.RightButtonHeld)
        {
            MoveTo(point, viewport, sink);
        }

        (int x, int y, _) = viewport.Map(point.X, point.Y);
        _ = input.PenButton(down: true, x, y, sink);
    }

    public void SqueezeEnd(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
        => _ = input.PenButton(down: false, x: -1, y: -1, sink);

    public void DoubleTap(bool enabled, ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (input.PenRightHeld)
        {
            SqueezeEnd(milliseconds, viewport, sink);
            return;
        }

        if (!enabled || Point() is not { } point)
        {
            return;
        }

        if (!input.RightButtonHeld)
        {
            MoveTo(point, viewport, sink);
        }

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

    public bool AdmitPen(uint pen, ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink, bool tipContact = false)
    {
        if (_penId is { } active && active != pen)
        {
            if (!tipContact)
            {
                return false;
            }

            Cancel(milliseconds, viewport, sink);
        }

        _penId = pen;
        return true;
    }

    public void Away(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink) => Cancel(milliseconds, viewport, sink);

    public void Cancel(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        CancelPenContact(milliseconds, viewport, sink);
        SqueezeEnd(milliseconds, viewport, sink);
        _tipDown = false;
        _penFinger = null;
        _penId = null;
        HoverEnd(sink);
    }

    private (float X, float Y)? Point() => IsHovering ? _hoverPoint : _lastTipPoint;

    private void MoveTo((float X, float Y) point, DisplayViewport viewport, IDisplayEvents sink)
        => input.Motion(point.X, point.Y, state: input.ButtonState, viewport, sink, source: PointerSource.Pen);

    private void CancelPenContact(ulong milliseconds, DisplayViewport viewport, IDisplayEvents sink)
    {
        if (_tipDown && _penFinger is { } finger && touch.ActiveFinger == finger)
        {
            touch.CancelActive(finger, milliseconds, viewport, sink);
        }
    }
}
