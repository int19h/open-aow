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
    private readonly UIHoverGestureRecognizer _hoverRecognizer;
    private readonly SimultaneousHoverDelegate _hoverDelegate;

    private PencilInteraction(SdlDisplayHost display, UIView view)
    {
        _display = display;
        _view = view;
        _delegate = new PencilDelegate(display);
        // The constructor with the delegate needs iOS 17.5. The application also starts on 17.0.
        _interaction = new UIPencilInteraction { Delegate = _delegate };
        _hoverDelegate = new SimultaneousHoverDelegate();
        _hoverRecognizer = new UIHoverGestureRecognizer(HoverChanged)
        {
            AllowedTouchTypes = [new NSNumber((int)UITouchType.Stylus)],
            Delegate = _hoverDelegate,
            CancelsTouchesInView = false,
        };
    }

    private void Activate()
    {
        _view.AddInteraction(_interaction);
        _view.AddGestureRecognizer(_hoverRecognizer);
    }

    public static PencilInteraction? Attach(SdlDisplayHost display)
    {
        PencilInteraction? pencil = null;
        try
        {
            nint handle = display.UIKitWindowHandle;
            if (handle == 0 || Runtime.GetNSObject<UIWindow>(handle) is not { RootViewController.View: { } view })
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
        _view.RemoveGestureRecognizer(_hoverRecognizer);
        _interaction.Dispose();
        _delegate.Dispose();
        _hoverRecognizer.Dispose();
        _hoverDelegate.Dispose();
    }

    private void HoverChanged(NSObject recognizer)
    {
        if (recognizer is UIHoverGestureRecognizer { State: UIGestureRecognizerState.Ended or UIGestureRecognizerState.Cancelled or UIGestureRecognizerState.Failed })
        {
            _display.PencilHoverEnd();
        }
    }

    private sealed class SimultaneousHoverDelegate : UIGestureRecognizerDelegate
    {
        public override bool ShouldRecognizeSimultaneously(UIGestureRecognizer gestureRecognizer, UIGestureRecognizer otherGestureRecognizer) => true;
    }

    private sealed class PencilDelegate(SdlDisplayHost display) : UIPencilInteractionDelegate
    {
        public override void DidReceiveSqueeze(UIPencilInteraction interaction, UIPencilInteractionSqueeze squeeze)
        {
            if (!OperatingSystem.IsIOSVersionAtLeast(17, minor: 5))
            {
                return;
            }

            PencilSqueezeAction action = squeeze.Phase switch
            {
                UIPencilInteractionPhase.Began => PencilSqueezeAction.Begin,
                UIPencilInteractionPhase.Ended or UIPencilInteractionPhase.Cancelled => PencilSqueezeAction.End,
                UIPencilInteractionPhase.Changed or _ => PencilSqueezeAction.Continue,
            };
            bool enabled = UIPencilInteraction.PreferredSqueezeAction != UIPencilPreferredAction.Ignore;
            display.PencilSqueeze(action, enabled);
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
