namespace Aow.Ios;

/// <summary>The turn of the screen at the start. An application that starts on an iPad held upright gets
/// an upright screen first, and the system turns it to landscape once a window is open and the run loop
/// runs. Loading keeps the run loop waiting, so without this the turn comes while the first message
/// opens. The system then sometimes gives the message a height of zero at the top edge, where its button
/// does not react, and the player has to end the game.</summary>
internal static class ScreenTurn
{
    private const double LongestWaitSeconds = 2;

    /// <summary>Runs the run loop until the screen is in landscape, and returns at once when it is
    /// already. A screen that stays upright for <see cref="LongestWaitSeconds"/> ends the wait, and the
    /// message opens upright. The same runs here as while a message is open: SDL queues the touches and
    /// keys for the next frame, and the settings are saved when the player leaves the application. No
    /// other code of the game runs, so no second message opens.</summary>
    public static void Finish()
    {
        NSDate end = NSDate.FromTimeIntervalSinceNow(LongestWaitSeconds);
        UIWindowScene? scene;
        while ((scene = UIApplication.SharedApplication.ConnectedScenes.OfType<UIWindowScene>().FirstOrDefault()) is null)
        {
            if (!RunLoopUntil(end))
            {
                return;
            }
        }

        if (IsLandscape(scene))
        {
            return;
        }

        // Before the game window is open nothing asks for the turn, so an empty window does.
        using UIViewController? empty = scene.Windows.Any(window => !window.Hidden && window.RootViewController is not null) ? null : new UIViewController();
        using UIWindow? placeholder = empty is null ? null : new UIWindow(scene) { RootViewController = empty, BackgroundColor = UIColor.Black };
        placeholder?.MakeKeyAndVisible();
        while (!IsLandscape(scene) && RunLoopUntil(end))
        {
        }

        if (placeholder is not null)
        {
            placeholder.Hidden = true;
            placeholder.RootViewController = null;
        }
    }

    private static bool IsLandscape(UIWindowScene scene)
        => scene.EffectiveGeometry.InterfaceOrientation is UIInterfaceOrientation.LandscapeLeft or UIInterfaceOrientation.LandscapeRight;

    // One short turn of the run loop. False when the time is over.
    private static bool RunLoopUntil(NSDate end)
    {
        _ = NSRunLoop.Current.RunUntil(NSRunLoopMode.Default, limitDate: NSDate.FromTimeIntervalSinceNow(0.02));
        return end.SecondsSinceReferenceDate > NSDate.Now.SecondsSinceReferenceDate;
    }
}
