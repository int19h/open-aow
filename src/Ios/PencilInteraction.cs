using Aow.Platform;
using Aow.Rtl;
using Aow.Rtl.Host;
using ObjCRuntime;

namespace Aow.Ios;

/// <summary>Apple Pencil gestures that SDL does not report.</summary>
internal sealed class PencilInteraction : IDisposable
{
    private readonly SdlDisplayHost _display;
    private readonly UIView _view;
    private readonly UIPencilInteraction _interaction;
    private readonly PencilDelegate _delegate;
    private readonly UIHoverGestureRecognizer? _hoverRecognizer;
    private UIGestureRecognizer.Token? _hoverTarget;

    private PencilInteraction(SdlDisplayHost display, UIView view)
    {
        _display = display;
        _view = view;
        _delegate = new PencilDelegate(display);
        _interaction = new UIPencilInteraction { Delegate = _delegate };
        _hoverRecognizer = _view.GestureRecognizers?.OfType<UIHoverGestureRecognizer>().FirstOrDefault(
            recognizer => recognizer.AllowedTouchTypes.Any(touchType => touchType.Int32Value == (int)UITouchType.Stylus));
    }

    private void Activate()
    {
        _view.AddInteraction(_interaction);
        if (_hoverRecognizer is not null)
        {
            _hoverTarget = _hoverRecognizer.AddTarget(HoverChanged);
        }
    }

    public static PencilInteraction? Attach(SdlDisplayHost display)
    {
        PencilInteraction? pencil = null;
        try
        {
            nint handle = display.UIKitWindowHandle;
            if (!OperatingSystem.IsIOSVersionAtLeast(13, 0)
                || handle == 0
                || Runtime.GetNSObject<UIWindow>(handle) is not { RootViewController.View: { } view })
            {
                return Unavailable("SDL's view is unavailable.");
            }

            pencil = new PencilInteraction(display, view);
            pencil.Activate();
            return pencil;
        }
        catch (Exception error)
        {
            if (pencil is not null)
            {
                try
                {
                    pencil.Dispose();
                }
                catch (Exception cleanupError)
                {
                    _ = Unavailable(cleanupError.Message);
                }
            }

            return Unavailable(error.Message);
        }
    }

    private static PencilInteraction? Unavailable(string detail)
    {
        HostLog.Warning(RtlHost.Logger, text: $"Apple Pencil support unavailable: {detail.ReplaceLineEndings(" ")}");
        return null;
    }

    public void Dispose()
    {
        _display.PencilReleaseNow();
        _view.RemoveInteraction(_interaction);
        if (_hoverRecognizer is not null && _hoverTarget is not null)
        {
            _hoverRecognizer.RemoveTarget(_hoverTarget);
        }

        _interaction.Dispose();
        _delegate.Dispose();
        _hoverTarget?.Dispose();
    }

    private void HoverChanged(NSObject recognizer)
    {
        if (recognizer is UIHoverGestureRecognizer { State: UIGestureRecognizerState.Ended or UIGestureRecognizerState.Cancelled or UIGestureRecognizerState.Failed })
        {
            _display.PencilHoverEnd();
        }
    }

    private sealed class PencilDelegate(SdlDisplayHost display) : UIPencilInteractionDelegate
    {
        public override void DidReceiveSqueeze(UIPencilInteraction interaction, UIPencilInteractionSqueeze squeeze)
        {
            if (!OperatingSystem.IsIOSVersionAtLeast(17, 5))
            {
                return;
            }

            PencilSqueezeAction action = squeeze.Phase switch
            {
                UIPencilInteractionPhase.Began => PencilSqueezeAction.Begin,
                UIPencilInteractionPhase.Ended or UIPencilInteractionPhase.Cancelled => PencilSqueezeAction.End,
                _ => PencilSqueezeAction.Continue,
            };
            bool enabled = UIPencilInteraction.PreferredSqueezeAction != UIPencilPreferredAction.Ignore;
            display.PencilSqueeze(action, enabled);
        }

        public override void DidReceiveTap(UIPencilInteraction interaction, UIPencilInteractionTap tap)
        {
            if (OperatingSystem.IsIOSVersionAtLeast(17, 5))
            {
                DoubleTap();
            }
        }

        public override void DidTap(UIPencilInteraction interaction)
        {
            if (!OperatingSystem.IsIOSVersionAtLeast(17, 5))
            {
                DoubleTap();
            }
        }

        private void DoubleTap()
        {
            if (OperatingSystem.IsIOSVersionAtLeast(12, 1))
            {
                bool enabled = UIPencilInteraction.PreferredTapAction != UIPencilPreferredAction.Ignore;
                display.PencilDoubleTap(enabled);
            }
        }
    }
}
