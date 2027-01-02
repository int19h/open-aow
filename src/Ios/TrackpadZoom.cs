using Aow.Platform;
using ObjCRuntime;

namespace Aow.Ios;

/// <summary>
/// The pinch on a trackpad. UIKit gives it as a change of size at the place of the pointer, without a touch, and
/// SDL has no event for that (<see cref="SdlPinch"/>). Two fingers on the screen zoom through their touches.
/// </summary>
internal sealed class TrackpadZoom : IDisposable
{
    private readonly SdlDisplayHost _display;
    private readonly UIView _view;
    private readonly UIPinchGestureRecognizer _recognizer;
    private readonly TrackpadOnly _delegate = new();

    private TrackpadZoom(SdlDisplayHost display, UIView view)
    {
        _display = display;
        _view = view;
        _recognizer = new UIPinchGestureRecognizer(Pinched) { Delegate = _delegate, CancelsTouchesInView = false };
        _view.AddGestureRecognizer(_recognizer);
    }

    public static TrackpadZoom? Attach(SdlDisplayHost display)
        => display.UIKitWindowHandle is var handle and not 0 && Runtime.GetNSObject<UIWindow>(handle) is { RootViewController.View: { } view }
            ? new TrackpadZoom(display, view)
            : null;

    private void Pinched(UIPinchGestureRecognizer recognizer)
    {
        if (recognizer.State is UIGestureRecognizerState.Began or UIGestureRecognizerState.Changed)
        {
            CGPoint place = recognizer.LocationInView(_view);
            // The pixels of SDL's picture for one point.
            nfloat density = _view.Window?.Screen.NativeScale ?? 1;
            _display.Magnify((float)recognizer.Scale, x: (float)(place.X * density), y: (float)(place.Y * density));
            // The next step counts from here.
            recognizer.Scale = 1;
        }
        else if (recognizer.State is UIGestureRecognizerState.Ended or UIGestureRecognizerState.Cancelled)
        {
            _display.EndMagnify();
        }
    }

    public void Dispose()
    {
        _view.RemoveGestureRecognizer(_recognizer);
        _recognizer.Dispose();
        _delegate.Dispose();
    }

    private sealed class TrackpadOnly : UIGestureRecognizerDelegate
    {
        // Touches of fingers stay with SDL. Only a pinch on a trackpad is an event of this kind.
        public override bool ShouldReceiveEvent(UIGestureRecognizer gestureRecognizer, UIEvent @event) => @event.Type == UIEventType.Transform;

        public override bool ShouldRecognizeSimultaneously(UIGestureRecognizer gestureRecognizer, UIGestureRecognizer otherGestureRecognizer) => true;
    }
}
