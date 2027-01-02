using Aow.Game.Host;
using Aow.Platform;
using ObjCRuntime;

namespace Aow.Ios;

/// <summary>The window that iPadOS gives the game. The player moves it, resizes it and fills the screen with
/// it, and the game can only read the state and name its smallest size.</summary>
internal sealed class SystemWindow : ISystemWindow
{
    private readonly UIWindow _window;

    private SystemWindow(UIWindow window) => _window = window;

    public static SystemWindow? Of(SdlDisplayHost display)
        => display.UIKitWindowHandle is var handle and not 0 && Runtime.GetNSObject<UIWindow>(handle) is { } window ? new SystemWindow(window) : null;

    public bool FillsScreen => _window.Bounds.Size == _window.Screen.Bounds.Size;

    public (int Width, int Height) ScreenPixels
    {
        get
        {
            CGSize points = _window.Screen.Bounds.Size;
            nfloat density = _window.Screen.NativeScale;
            return ((int)Math.Round(points.Width * density), (int)Math.Round(points.Height * density));
        }
    }

    // iPadOS forgets the size when the application ends, so each start sets it. A window below the new size
    // grows at once, but iPadOS tells the application only at the next change or touch, and the new part of the
    // window stays black until then. So the size changes twice for such a window.
    public void SetSmallest(int width, int height)
    {
        if (_window.WindowScene?.SizeRestrictions is not { } restrictions)
        {
            return;
        }

        nfloat density = _window.Screen.NativeScale;
        CGSize smallest = new(Math.Ceiling(width / density), Math.Ceiling(height / density));
        if (restrictions.MinimumSize == smallest)
        {
            return;
        }

        if (_window.Bounds.Width < smallest.Width || _window.Bounds.Height < smallest.Height)
        {
            restrictions.MinimumSize = new CGSize(smallest.Width, smallest.Height - 1);
        }

        restrictions.MinimumSize = smallest;
    }
}
