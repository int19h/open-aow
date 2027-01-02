using Aow.Game.Draw;
using Aow.Game.Host;
using Aow.Platform;

namespace Aow.Game.Tests;

public sealed class VideoSettingsTests
{
    [Theory]
    [InlineData(3_840, 2_160, new[] { 1, 2, 3, 4 })]
    [InlineData(2_560, 1_440, new[] { 1, 2, 3 })]
    [InlineData(1_366, 768, new[] { 1 })]
    [InlineData(2_752, 2_064, new[] { 1, 2, 3, 4 })]
    [InlineData(2_266, 1_488, new[] { 1, 2, 3 })]
    public void FullScreenChoicesFitTheDesktop(int width, int height, int[] scales)
    {
        IReadOnlyList<VideoScaleChoice> choices = VideoScale.Choices(width, height, width, height, 640, 480, fullscreen: true);

        Assert.Equal(scales, choices.Select(choice => choice.Scale));
        Assert.All(choices, choice =>
        {
            Assert.Equal(width / choice.Scale, choice.Width);
            Assert.Equal(height / choice.Scale, choice.Height);
        });
    }

    [Theory]
    [InlineData(2_556, 1_179, 852, 393)]
    [InlineData(2_160, 1_080, 720, 360)]
    public void PhoneChoicesUseTheSharedMobileMinimum(int width, int height, int expectedWidth, int expectedHeight)
    {
        IReadOnlyList<VideoScaleChoice> choices = VideoScale.Choices(width, height, width, height, VideoScale.MobileMinimumWidth, VideoScale.MobileMinimumHeight, fullscreen: true);

        Assert.Equal([1, 2, 3], choices.Select(choice => choice.Scale));
        Assert.Equal((expectedWidth, expectedHeight), (choices[^1].Width, choices[^1].Height));
    }

    [Theory]
    [InlineData(3_840, 2_160, 640, 480, new[] { 1, 2, 3, 4 })]
    [InlineData(2_560, 1_440, 640, 480, new[] { 1, 2, 3 })]
    [InlineData(1_366, 768, 640, 480, new[] { 1 })]
    [InlineData(2_752, 2_064, 640, 320, new[] { 1, 2, 3, 4 })]
    [InlineData(2_266, 1_488, 640, 320, new[] { 1, 2, 3 })]
    [InlineData(2_556, 1_179, 640, 320, new[] { 1, 2, 3 })]
    [InlineData(2_160, 1_080, 640, 320, new[] { 1, 2, 3 })]
    public void WindowAndFullScreenHaveTheSameScaleRange(int width, int height, int minimumWidth, int minimumHeight, int[] scales)
    {
        IReadOnlyList<VideoScaleChoice> window = VideoScale.Choices(width, height, width, height, minimumWidth, minimumHeight, fullscreen: false);
        IReadOnlyList<VideoScaleChoice> fullScreen = VideoScale.Choices(width, height, width, height, minimumWidth, minimumHeight, fullscreen: true);

        Assert.Equal(scales, window.Select(choice => choice.Scale));
        Assert.Equal(scales, fullScreen.Select(choice => choice.Scale));
        Assert.All(window, choice =>
        {
            Assert.Equal(Math.Max(width, minimumWidth * choice.Scale) / choice.Scale, choice.Width);
            Assert.Equal(Math.Max(height, minimumHeight * choice.Scale) / choice.Scale, choice.Height);
        });
    }

    [Fact]
    public void WindowChoicesShowTheSizeAfterTheWindowGrows()
    {
        IReadOnlyList<VideoScaleChoice> choices = VideoScale.Choices(800, 700, 3_840, 2_160, 640, 480, fullscreen: false);

        VideoScaleChoice grown = Assert.Single(choices, choice => choice.Scale == 2);
        Assert.Equal((1_280, 960), (grown.WindowWidth, grown.WindowHeight));
        Assert.Equal((640, 480), (grown.Width, grown.Height));
        VideoScaleChoice partial = Assert.Single(choices, choice => choice.Scale == 1);
        Assert.Equal((800, 700), (partial.Width, partial.Height));
    }

    [Fact]
    public void WindowChoicesOmitOnlyScalesWhoseMinimumMissesTheDesktop()
    {
        IReadOnlyList<VideoScaleChoice> choices = VideoScale.Choices(640, 480, 1_366, 768, 640, 480, fullscreen: false);

        Assert.Equal([1], choices.Select(choice => choice.Scale));
    }

    [Fact]
    public void Legacy1920By1080On3840By2160BecomesScaleTwoFullScreen()
    {
        VideoSettings settings = VideoScale.FromLegacySize(1_920, 1_080, 3_840, 2_160, 640, 480, fullscreen: true);

        Assert.Equal(new VideoSettings(2, Fullscreen: true), settings);
    }

    [Theory]
    [InlineData(1_900, 1_060, 2)]
    [InlineData(640, 480, 4)]
    [InlineData(3_840, 2_160, 1)]
    public void LegacySizeTakesTheNearestPossibleScale(int width, int height, int expected)
        => Assert.Equal(expected, VideoScale.FromLegacySize(width, height, 3_840, 2_160, 640, 480, fullscreen: true).Scale);

    [Fact]
    public void NonPositiveLegacySizeUsesTheOriginalDefaultBeforeMigration()
        => Assert.Equal(4, VideoScale.FromLegacySize(0, -1, 3_840, 2_160, 640, 480, fullscreen: true).Scale);

    [Fact]
    public void PhonesAndTabletsShareOneMinimumImage()
    {
        Assert.Equal(640, VideoScale.MobileMinimumWidth);
        Assert.Equal(320, VideoScale.MobileMinimumHeight);
    }

    [Fact]
    public void AFittedScaleReturnsWhenTheOutputGrows()
    {
        Assert.Equal(2, VideoScale.Fit(3, 1_380, 1_016, 640, 480));
        Assert.Equal(3, VideoScale.Fit(3, 2_752, 2_064, 640, 480));
    }

    [Fact]
    public void HeadlessHostFollowsOutputResizeAndRestoresThePreferredScale()
    {
        HeadlessDisplayHost host = new("unused", width: 1_376, height: 1_032)
        {
            OutputSize = (2_752, 2_064),
            MinimumImage = (VideoScale.MobileMinimumWidth, VideoScale.MobileMinimumHeight),
            Scale = 2,
        };

        Assert.Equal((1_376, 1_032), host.ClientSize);
        host.OutputSize = (1_380, 1_016);
        Assert.Equal((690, 508), host.ClientSize);
        Assert.Equal(2, host.Scale);
        host.OutputSize = (640, 320);
        Assert.Equal(1, host.Scale);
        Assert.Equal((640, 320), host.ClientSize);
        host.OutputSize = (2_752, 2_064);
        Assert.Equal(2, host.Scale);
        Assert.Equal((1_376, 1_032), host.ClientSize);
    }

    [Fact]
    public void TestDoubleExposesReadOnlyTabletAndHiddenPhoneModes()
    {
        HeadlessDisplayHost tablet = new("unused") { FullscreenCapability = FullscreenCapability.ReadOnly, Fullscreen = true };
        Assert.True(tablet.Fullscreen);
        Assert.Equal(FullscreenCapability.ReadOnly, tablet.FullscreenCapability);
        HeadlessDisplayHost phone = new("unused") { FullscreenCapability = FullscreenCapability.Hidden };
        Assert.Equal(FullscreenCapability.Hidden, phone.FullscreenCapability);
    }

    [Fact]
    public void SystemWindowGetsTheDesiredMinimumBeforeTheOutputIsFitted()
    {
        SystemWindowDouble systemWindow = new() { ScreenPixels = (2_752, 2_064) };
        HeadlessDisplayHost host = new("unused", width: 640, height: 320)
        {
            OutputSize = (640, 320),
            MinimumImage = (VideoScale.MobileMinimumWidth, VideoScale.MobileMinimumHeight),
            SystemWindow = systemWindow,
        };
        Assert.Equal((640, 320), Assert.Single(systemWindow.Smallest));

        systemWindow.Resize = size => host.OutputSize = size;
        host.Scale = 3;
        Assert.Equal((1_920, 960), systemWindow.Smallest[^1]);
        Assert.Equal(3, host.Scale);

        systemWindow.Resize = null;
        host.OutputSize = (640, 320);
        Assert.Equal(1, host.Scale);
        Assert.Equal(2, systemWindow.Smallest.Count);
    }

    internal sealed class SystemWindowDouble : ISystemWindow
    {
        public bool FillsScreen { get; set; }
        public (int Width, int Height) ScreenPixels { get; set; }
        public List<(int Width, int Height)> Smallest { get; } = [];
        public Action<(int Width, int Height)>? Resize { get; set; }

        public void SetSmallest(int width, int height)
        {
            Smallest.Add((width, height));
            Resize?.Invoke((width, height));
        }
    }

    [Fact]
    public void EqualPictureRowsKeepEveryScaleBecauseTheWindowGrows()
    {
        IReadOnlyList<VideoScaleChoice> choices = VideoScale.Choices(640, 320, 1_920, 960, 640, 320, fullscreen: false);
        Assert.Equal([1, 2, 3], choices.Select(choice => choice.Scale));
        Assert.All(choices, choice => Assert.Equal((640, 320), (choice.Width, choice.Height)));
        Assert.Equal((1_920, 960), (choices[^1].WindowWidth, choices[^1].WindowHeight));
    }

    [Fact]
    public void FullScreenOutputComesFromTheHostRatherThanThePanel()
    {
        OutputTestHost implementation = new();
        IDisplayHost host = implementation;
        Assert.Equal(implementation.RealOutput, host.OutputSize);
    }

    private sealed class OutputTestHost : IDisplayHost
    {
        public (int Width, int Height) RealOutput => (3_420, 2_140);
        public (int Width, int Height) OutputSize => RealOutput;

        public (int Width, int Height) ClientSize => (640, 480);
        public (int Width, int Height) DesktopSize => (3_420, 2_214);
        public bool Fullscreen { get; set; } = true;
        public bool HasFocus => false;

        public void Present(in LockedSurface backSurface) { }

        public (int X, int Y, bool Inside) PointerPosition() => (-1, -1, false);

        public void PumpEvents(IDisplayEvents sink) { }

        public void ShowSystemCursor(bool show) { }
    }

    [Fact]
    public void StoredScaleIsOptionalAndTheOldResolutionSwitchStillReads()
    {
        MemorySettingsStore store = new();
        ISettingsStore? previous = RtlHost.Settings;
        try
        {
            RtlHost.Settings = store;
            store.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Allow Resolution Switches", value: false);
            GameSettings settings = new();
            Assert.Null(settings.ReadDisplayScale());
            Assert.False(settings.ReadAllowResolutionSwitches());
            Assert.False(settings.ReadLargeTitleScreen());
            settings.WriteLargeTitleScreen(true);
            Assert.True(settings.ReadLargeTitleScreen());
            Assert.False(settings.ReadAllowResolutionSwitches());
            settings.WriteDisplayScale(3);
            Assert.Equal(3, settings.ReadDisplayScale());
        }
        finally
        {
            RtlHost.Settings = previous;
        }
    }
}
