using CoreAnimation;

namespace Aow.Ios;

/// <summary>
/// Keeps the cursor of SDL's hidden text field at the end. The field holds 64 spaces, so a delete always has
/// something to delete. SDL compares the field with its last content and sends everything after the first
/// difference. With the cursor in front of the spaces, each key of a hardware keyboard sends its character and
/// the spaces. The game has a cursor of its own, so the one of the field has no other use.
/// </summary>
internal sealed class TextFieldCursor : IDisposable
{
    private readonly NSObject _begins;
    private readonly NSObject _ends;
    private CADisplayLink? _frames;

    public TextFieldCursor()
    {
        _begins = UITextField.Notifications.ObserveTextDidBeginEditing((_, change) => Watch(change.Notification.Object as UITextField));
        _ends = UITextField.Notifications.ObserveTextDidEndEditing((_, _) => Stop());
    }

    public void Dispose()
    {
        Stop();
        _begins.Dispose();
        _ends.Dispose();
    }

    // The system sets its own place after the field begins, and the arrow keys move it, so each frame looks again.
    private void Watch(UITextField? field)
    {
        Stop();
        if (field is null)
        {
            return;
        }

        _frames = CADisplayLink.Create(() => MoveToEnd(field));
        _frames.AddToRunLoop(NSRunLoop.Main, mode: NSRunLoopMode.Common);
    }

    private void Stop()
    {
        _frames?.Invalidate();
        _frames = null;
    }

    private static void MoveToEnd(UITextField field)
    {
        // A text that an input method composes has its own cursor until it is complete.
        if (field.MarkedTextRange is not null || field.SelectedTextRange is not { } selected)
        {
            return;
        }

        UITextPosition end = field.EndOfDocument;
        if (field.ComparePosition(selected.Start, second: end) != NSComparisonResult.Same)
        {
            field.SelectedTextRange = field.GetTextRange(end, toPosition: end);
        }
    }
}
