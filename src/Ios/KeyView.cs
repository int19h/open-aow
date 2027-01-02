using System.Runtime.Versioning;
using CoreFoundation;

namespace Aow.Ios;

/// <summary>
/// Takes the keys of a hardware keyboard while no text field has them, so that the keys of the menu work. UIKit looks for a
/// key of the menu only from a first responder on, and the picture of SDL never is one (docs/specs/platform.md section 3.1).
/// The view is empty, shows no keyboard and takes no touch.
/// </summary>
[SupportedOSPlatform("ios26.0")]
internal sealed class KeyView : UIView
{
    private static readonly TimeSpan s_dialogDelay = TimeSpan.FromMilliseconds(500);

    private readonly UIViewController _controller;

    // The keys that went on to UIKit. Their ends go there too, also when Command is up by then.
    private readonly HashSet<nint> _passed = [];

    private bool _isWaiting;

    public KeyView(UIViewController controller)
    {
        _controller = controller;
        // A text field that closes leaves the window without a first responder, and so does a window that comes back.
        _ = UITextField.Notifications.ObserveTextDidEndEditing((_, _) => TakeKeysLater(TimeSpan.Zero));
        _ = UIWindow.Notifications.ObserveDidBecomeKey((_, _) => TakeKeysLater(TimeSpan.Zero));
    }

    public override bool CanBecomeFirstResponder => true;

    public override UIResponder NextResponder => _controller;

    public override bool PointInside(CGPoint point, UIEvent? uievent) => false;

    /// <summary>Takes the keys when nobody has them. A text field takes them from here when it opens.</summary>
    public void TakeKeys()
    {
        if (_controller.View is not { Window: { } window } picture)
        {
            return;
        }

        if (_controller.PresentedViewController is not null)
        {
            // The dialog of the system has the keys until it is gone.
            TakeKeysLater(s_dialogDelay);
            return;
        }

        if (Superview != picture)
        {
            // SDL can give its controller another view.
            picture.AddSubview(this);
        }

        if (!HasFirstResponder(window))
        {
            _ = BecomeFirstResponder();
        }
    }

    // SDL gets each press, as without this view. It reads a hardware keyboard another way and uses a press only when it
    // knows no keyboard, so no key comes twice.
    public override void PressesBegan(NSSet<UIPress> presses, UIPressesEvent evt)
    {
        _controller.View?.PressesBegan(presses, evt);
        UIPress[] begun = [.. presses];
        if (begun.Any(static press => press.Key is { } key && key.ModifierFlags.HasFlag(UIKeyModifierFlags.Command)))
        {
            _passed.UnionWith(begun.Select(static press => (nint)press.Handle));
            base.PressesBegan(presses, evt);
        }
    }

    public override void PressesEnded(NSSet<UIPress> presses, UIPressesEvent evt)
    {
        _controller.View?.PressesEnded(presses, evt);
        if (TakePassed(presses))
        {
            base.PressesEnded(presses, evt);
        }
    }

    public override void PressesCancelled(NSSet<UIPress> presses, UIPressesEvent evt)
    {
        _controller.View?.PressesCancelled(presses, evt);
        if (TakePassed(presses))
        {
            base.PressesCancelled(presses, evt);
        }
    }

    private bool TakePassed(NSSet<UIPress> presses)
    {
        int count = _passed.Count;
        UIPress[] ended = [.. presses];
        _passed.ExceptWith(ended.Select(static press => (nint)press.Handle));
        return _passed.Count != count;
    }

    private void TakeKeysLater(TimeSpan delay)
    {
        if (_isWaiting)
        {
            return;
        }

        _isWaiting = true;
        DispatchQueue.MainQueue.DispatchAfter(new DispatchTime(DispatchTime.Now, delta: delay), action: () =>
        {
            _isWaiting = false;
            TakeKeys();
        });
    }

    private static bool HasFirstResponder(UIView view) => view.IsFirstResponder || view.Subviews.Any(HasFirstResponder);
}
