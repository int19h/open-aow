using System.Diagnostics;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

public sealed class VideoResizeTests(ITestOutputHelper output) : SidePanelTestBase
{
    [InstalledFact]
    public void ThirtyResizesLayOutOncePerEventAndRestorePanelPlaces()
    {
        BootWorld(640, 480, body: (form, displayHost) =>
        {
            _ = MoveEventsAndMinimizeWorldMap(form);
            string[] originalPlaces = Places(form);
            int expectedResets = form.UI.General.LayoutResetCount;
            long elapsed = 0;
            for (int i = 0; i < 30; i++)
            {
                (int width, int height) = i % 2 == 0 ? (734, 372) : (640, 480);
                long started = Stopwatch.GetTimestamp();
                ResizeWindow(form, displayHost, width, height);
                elapsed += Stopwatch.GetElapsedTime(started).Ticks;
                expectedResets++;
                Assert.Equal(expectedResets, form.UI.General.LayoutResetCount);
            }

            output.WriteLine($"30 resizes with open panels: {TimeSpan.FromTicks(elapsed).TotalMilliseconds:F2} ms total");
            Assert.Equal(originalPlaces, Places(form));
        });
    }
}
