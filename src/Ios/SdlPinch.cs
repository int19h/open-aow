using Aow.Platform;
using ObjCRuntime;

namespace Aow.Ios;

/// <summary>
/// Takes SDL's pinch recognizer off the game's view. Its handler asks for the places of the touches. A pinch on a
/// trackpad has no touch, and UIKit then stops the application with an exception. The game reads
/// no pinch of SDL: two fingers on the screen zoom through their touches.
/// </summary>
internal static class SdlPinch
{
    public static void Remove(SdlDisplayHost display)
    {
        nint handle = display.UIKitWindowHandle;
        if (handle == 0 || Runtime.GetNSObject<UIWindow>(handle) is not { RootViewController.View: { GestureRecognizers: { } recognizers } view })
        {
            return;
        }

        foreach (UIPinchGestureRecognizer pinch in recognizers.OfType<UIPinchGestureRecognizer>())
        {
            view.RemoveGestureRecognizer(pinch);
        }
    }
}
