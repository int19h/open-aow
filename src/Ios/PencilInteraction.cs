using Aow.Platform;
using ObjCRuntime;

namespace Aow.Ios;

/// <summary>Apple Pencil gestures that SDL does not report.</summary>
internal sealed class PencilInteraction : IDisposable
{
    private readonly SdlDisplayHost _display;
    private readonly UIView _view;
    private readonly UIPencilInteraction _interaction;
    private readonly PencilDelegate _delegate;
    private readonly UIHoverGestureRecognizer _hoverRecognizer;
    private readonly UIGestureRecognizer.Token _hoverTarget;

    private PencilInteraction(SdlDisplayHost display, UIView view)
    {
        _display = display;
        _view = view;
        _delegate = new PencilDelegate(display);
        // The constructor with the delegate needs iOS 17.5. The application also starts on 17.0.
        _interaction = new UIPencilInteraction { Delegate = _delegate };
        _view.AddInteraction(_interaction);
        _hoverRecognizer = _view.GestureRecognizers?.OfType<UIHoverGestureRecognizer>().FirstOrDefault(
            recognizer => recognizer.AllowedTouchTypes.Any(touchType => touchType.Int32Value == (int)UITouchType.Stylus))
            ?? throw new InvalidOperationException("SDL's Pencil hover recognizer is missing.");
        _hoverTarget = _hoverRecognizer.AddTarget(HoverChanged);
    }

    public static PencilInteraction? Attach(SdlDisplayHost display)
    {
        nint handle = display.UIKitWindowHandle;
        return handle != 0 && Runtime.GetNSObject<UIWindow>(handle) is { RootViewController.View: { } view }
            ? new PencilInteraction(display, view)
            : null;
    }

    public void Dispose()
    {
        _display.PencilSqueeze(down: false, enabled: true);
        _view.RemoveInteraction(_interaction);
        _hoverRecognizer.RemoveTarget(_hoverTarget);
        _interaction.Dispose();
        _delegate.Dispose();
        _hoverTarget.Dispose();
    }

    private void HoverChanged(NSObject recognizer)
    {
        if (recognizer is UIHoverGestureRecognizer { State: UIGestureRecognizerState.Ended or UIGestureRecognizerState.Cancelled })
        {
            _display.PencilHoverEnd();
        }
    }

    private sealed class PencilDelegate(SdlDisplayHost display) : UIPencilInteractionDelegate
    {
        public override void DidReceiveSqueeze(UIPencilInteraction interaction, UIPencilInteractionSqueeze squeeze)
        {
            if (!OperatingSystem.IsIOSVersionAtLeast(17, minor: 5))
            {
                return;
            }

            bool down = squeeze.Phase is UIPencilInteractionPhase.Began or UIPencilInteractionPhase.Changed;
            bool enabled = UIPencilInteraction.PreferredSqueezeAction != UIPencilPreferredAction.Ignore;
            display.PencilSqueeze(down, enabled);
        }

        public override void DidReceiveTap(UIPencilInteraction interaction, UIPencilInteractionTap tap)
        {
            if (OperatingSystem.IsIOSVersionAtLeast(17, minor: 5))
            {
                DoubleTap();
            }
        }

        public override void DidTap(UIPencilInteraction interaction)
        {
            if (!OperatingSystem.IsIOSVersionAtLeast(17, minor: 5))
            {
                DoubleTap();
            }
        }

        private void DoubleTap()
        {
            bool enabled = UIPencilInteraction.PreferredTapAction != UIPencilPreferredAction.Ignore;
            display.PencilDoubleTap(enabled);
        }
    }
}
