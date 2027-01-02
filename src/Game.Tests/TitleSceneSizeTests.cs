using Aow.Game.Draw.Images;
using Aow.Game.Host;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Platform;
using Aow.Rtl.Localize;
using Microsoft.Extensions.Logging;

namespace Aow.Game.Tests;

/// <summary>The title keeps its wide full-screen rule. Other scenes use the shared scale model.</summary>
public sealed class TitleSceneSizeTests
{
    [InstalledFact]
    public void FullScreenTitleFollowsTheLegacySwitchWhenTheNewKeyIsAbsent()
    {
        foreach (bool allowSwitches in new[] { true, false })
        {
            Boot(fullscreen: true, 1_920, 1_080, allowSwitches: allowSwitches, body: (form, host) =>
            {
                AssertSurface(form, allowSwitches ? 960 : 1_920, allowSwitches ? 480 : 1_080);
                Step(form);
                AssertTitleHit(form);
                Assert.Equal(1_920, host.Presented[^1].OutputWidth);
                Assert.Equal(1_080, host.Presented[^1].OutputHeight);
            });
        }
    }

    [InstalledFact]
    public void FullScreenTitleUses853On1440()
        => Boot(fullscreen: true, 2_560, 1_440, body: (form, _) => AssertSurface(form, 853, 480));

    [InstalledFact]
    public void TinyDesktopKeepsTheTitleRuleAndCropsOnlyRows()
        => Boot(fullscreen: true, 600, 400, body: (form, host) =>
        {
            AssertSurface(form, 600, 480);
            PresentedView view = host.Presented[^1];
            Assert.Equal((1, 0, -40), (view.Scale, view.Left, view.Top));
        });

    [InstalledFact]
    public void DialogOpenResetsSelectionAndUntouchedApplyDoesNothing()
        => Boot(fullscreen: false, 3_840, 2_160, windowWidth: 640, windowHeight: 480, storedScale: 2, body: (form, host) =>
        {
            VideoDialog video = form.UI.VideoDialog;
            video.ShowModes();
            Assert.Equal((2, 1, 4), (host.Scale, video.CurrentMode(), video.DisplayModesList.Items.Count));
            Assert.Equal(1, video.DisplayModesList.Selected);
            video.DisplayModesList.Selected = 3;
            video.CloseButClick();
            video.ShowModes();
            Assert.Equal(1, video.DisplayModesList.Selected);
            int resets = form.UI.General.LayoutResetCount;
            video.ApplyBtnClick();
            Assert.Equal(2, host.RequestedScale);
            Assert.Equal(2, host.Scale);
            Assert.Equal(resets, form.UI.General.LayoutResetCount);

            video.DisplayModesList.Selected = 3;
            host.OutputSize = (2_560, 1_920);
            form.DesktopChanged();
            Assert.Equal(3, video.DisplayModesList.Selected);
            video.CloseButClick();
            video.ShowModes();
            Assert.Equal(1, video.DisplayModesList.Selected);
            Assert.Equal(1, video.CurrentMode());
        });

    [InstalledFact]
    public void UntouchedApplyKeepsRequestedScaleWhenOutputFitsLess()
        => Boot(fullscreen: false, 3_840, 2_160, outputSize: (2_560, 1_440), storedScale: 4, body: (form, host) =>
        {
            VideoDialog video = form.UI.VideoDialog;
            Assert.Equal(3, host.Scale);
            video.ShowModes();
            video.ApplyBtnClick();
            Assert.Equal(4, host.RequestedScale);
            Assert.Equal(3, host.Scale);
        });

    [InstalledFact]
    public void CappedScaleStaysListedAndCurrentFollowsTheFittedScale()
        => Boot(fullscreen: false, 2_402, 1_280, outputSize: (1_201, 640), storedScale: 1,
            minimumImage: (VideoScale.MobileMinimumWidth, VideoScale.MobileMinimumHeight), capability: FullscreenCapability.ReadOnly,
            body: (form, host) =>
            {
                VideoSettingsTests.SystemWindowDouble systemWindow = new() { ScreenPixels = (2_402, 1_280) };
                host.SystemWindow = systemWindow;
                VideoDialog video = form.UI.VideoDialog;
                video.ShowModes();
                Assert.Equal(1, host.Scale);
                Assert.Equal(0, video.CurrentMode());
                Assert.Equal(0, video.DisplayModesList.Selected);

                systemWindow.Resize = size => host.OutputSize = size;
                host.Scale = 4;
                form.DesktopChanged();
                Assert.Equal(3, host.Scale);
                Assert.Equal(4, host.RequestedScale);
                Assert.Equal(2, video.CurrentMode());
                Assert.Equal(2, video.DisplayModesList.Selected);
                Assert.EndsWith("(current)", Entry(video, index: 2), comparisonType: StringComparison.Ordinal);
            });

    [InstalledFact]
    public void LargeTitleOffUsesTheChosenScaleOnBothDesktops()
    {
        AssertOff(1_920, 1_080, scale: 1, expectedWidth: 1_920, expectedHeight: 1_080);
        AssertOff(3_840, 2_160, scale: 2, expectedWidth: 1_920, expectedHeight: 1_080);

        static void AssertOff(int desktopWidth, int desktopHeight, int scale, int expectedWidth, int expectedHeight)
            => Boot(fullscreen: true, desktopWidth, desktopHeight, storedScale: scale, fitOutput: true,
                prepare: (_, settings) => settings.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Large Title Screen", value: false),
                body: (form, _) => AssertSurface(form, expectedWidth, expectedHeight));
    }

    [InstalledFact]
    public void LargeTitleOffFollowsDesktopChange()
        => Boot(fullscreen: true, 1_920, 1_080, fitOutput: true,
            prepare: (_, settings) => settings.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Large Title Screen", value: false),
            body: (form, host) =>
            {
                AssertSurface(form, 1_920, 1_080);
                host.DesktopSize = (3_840, 2_160);
                host.OutputSize = (3_840, 2_160);
                form.DesktopChanged();
                Step(form);
                Step(form);
                AssertSurface(form, 3_840, 2_160);
            });

    [InstalledFact]
    public void LargeTitleOffSurvivesAltEnterInBothDirections()
        => Boot(fullscreen: false, 1_920, 1_080, windowWidth: 800, windowHeight: 600,
            prepare: (_, settings) => settings.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Large Title Screen", value: false),
            body: (form, host) =>
            {
                form.KeyDown(VirtualKey.Enter, shift: ShiftStates.Alt);
                Step(form);
                Assert.True(host.Fullscreen);
                AssertSurface(form, 1_920, 1_080);
                form.KeyDown(VirtualKey.Enter, shift: ShiftStates.Alt);
                form.Display.ResizeBackSurfaces(800, 600);
                Step(form);
                Assert.False(host.Fullscreen);
                AssertSurface(form, 800, 600);
            });

    [InstalledFact]
    public void LargeTitleOffOnTinyDesktopUsesTheGameScale()
        => Boot(fullscreen: true, 600, 400,
            prepare: (_, settings) => settings.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Large Title Screen", value: false),
            body: (form, _) => AssertSurface(form, 600, 400));

    [InstalledFact]
    public void LargeTitleWaitsForApplyAndCloseForgetsThePick()
    {
        MemorySettingsStore settings = new();
        Boot(fullscreen: true, 1_920, 1_080, settings: settings, body: (form, _) =>
        {
            VideoDialog video = form.UI.VideoDialog;
            video.ShowModes();
            video.LargeTitleCheckBox.Checked = false;
            video.LargeTitleCBChange(video.LargeTitleCheckBox);
            Assert.True(video.LargeTitleScreen);
            Step(form);
            AssertSurface(form, 960, 480);
            video.CloseButClick();
            video.ShowModes();
            Assert.True(video.LargeTitleCheckBox.Checked);
            video.LargeTitleCheckBox.Checked = false;
            video.LargeTitleCBChange(video.LargeTitleCheckBox);
            video.ApplyBtnClick();
            Step(form);
            Assert.False(video.LargeTitleScreen);
            AssertSurface(form, 1_920, 1_080);
        });
        Assert.Equal(false, settings.Read(@"\Software\Triumph Studios\Age of Wonders\Video\Large Title Screen"));
    }

    [InstalledFact]
    public void LargeTitleChoiceAppliesToTheCurrentTitleAndKeepsStateWhenDisabled()
        => Boot(fullscreen: true, 1_920, 1_080,
            prepare: (_, settings) => settings.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Large Title Screen", value: false),
            body: (form, _) =>
            {
                VideoDialog video = form.UI.VideoDialog;
                AssertSurface(form, 1_920, 1_080);
                video.ShowModes();
                video.LargeTitleCheckBox.Checked = true;
                video.LargeTitleCBChange(video.LargeTitleCheckBox);
                video.ApplyBtnClick();
                Step(form);
                AssertSurface(form, 960, 480);
                video.FullscreenCheckBox.Checked = false;
                video.FullscreenCBChange(video.FullscreenCheckBox);
                Assert.False(video.LargeTitleCheckBox.Valid);
                Assert.True(video.LargeTitleCheckBox.Checked);
                video.LargeTitleCheckBox.Checked = false;
                video.LargeTitleCBChange(video.LargeTitleCheckBox);
                video.FullscreenCheckBox.Checked = true;
                video.FullscreenCBChange(video.FullscreenCheckBox);
                video.ApplyBtnClick();
                Step(form);
                AssertSurface(form, 1_920, 1_080);
            });

    [InstalledFact]
    public void WindowedTitleFollowsTheWindow()
        => Boot(fullscreen: false, 1_920, 1_080, windowWidth: 800, windowHeight: 600, body: (form, _) =>
        {
            AssertSurface(form, 800, 600);
            Step(form);
            AssertTitleHit(form);
        });

    [InstalledFact]
    public void FullScreenPlayUsesTheScaleMigratedFromTheLegacySize()
        => Boot(fullscreen: true, 3_840, 2_160, displayWidth: 1_920, displayHeight: 1_080, body: (form, host) =>
        {
            Assert.Equal(2, host.Scale);
            Assert.Equal(2, host.RequestedScale);
            form.UI.VideoDialog.SetPlayScene();
            VideoDialog.SetVideoMode(form.UI.VideoDialog, fullScreen: VideoDialog.ScreenMode.Game);
            Step(form);
            AssertSurface(form, 1_920, 1_080);
        });

    [InstalledFact]
    public void StoredScaleIsFittedForTheRunAndRestoredWhenTheDesktopGrows()
        => Boot(fullscreen: true, 1_280, 720, storedScale: 3, fitOutput: true, body: (form, host) =>
        {
            VideoDialog video = form.UI.VideoDialog;
            video.SetPlayScene();
            VideoDialog.SetVideoMode(video, fullScreen: VideoDialog.ScreenMode.Game);
            Step(form);
            Assert.Equal(1, host.Scale);
            Assert.Equal(3, host.RequestedScale);
            Assert.Equal(3, host.RequestedScale);
            AssertSurface(form, 1_280, 720);

            host.DesktopSize = (3_840, 2_160);
            host.OutputSize = (3_840, 2_160);
            form.DesktopChanged();
            Step(form);
            Step(form);
            Assert.Equal(3, host.Scale);
            Assert.Equal(3, host.RequestedScale);
            AssertSurface(form, 1_280, 720);
        });

    [InstalledFact]
    public void VideoListUsesTheWindowAndThenTheDesktopBeforeApply()
        => Boot(fullscreen: false, 1_920, 1_080, windowWidth: 800, windowHeight: 600, body: (form, _) =>
        {
            VideoDialog video = form.UI.VideoDialog;
            video.ShowModes();
            Assert.Equal(2, video.DisplayModesList.Items.Count);
            Assert.StartsWith("1x (800x600)", Entry(video, index: 0), comparisonType: StringComparison.Ordinal);
            Assert.StartsWith("2x (640x480)", Entry(video, index: 1), comparisonType: StringComparison.Ordinal);
            Assert.EndsWith("(current)", Entry(video, index: 0), comparisonType: StringComparison.Ordinal);

            video.FullscreenCheckBox.Checked = true;
            video.FullscreenCBChange(video.FullscreenCheckBox);
            Assert.Equal(2, video.DisplayModesList.Items.Count);
            Assert.StartsWith("1x (1920x1080)", Entry(video, index: 0), comparisonType: StringComparison.Ordinal);
            Assert.StartsWith("2x (960x540)", Entry(video, index: 1), comparisonType: StringComparison.Ordinal);
            Assert.False(form.Display.Host.Fullscreen);
        });

    [InstalledFact]
    public void ApplyingScaleInFullScreenChangesTheRunningLayout()
        => Boot(fullscreen: true, 1_920, 1_080, fitOutput: true, body: (form, host) =>
        {
            VideoDialog video = form.UI.VideoDialog;
            video.SetPlayScene();
            VideoDialog.SetVideoMode(video, fullScreen: VideoDialog.ScreenMode.Game);
            Step(form);
            AssertSurface(form, 1_920, 1_080);

            video.ShowModes();
            video.DisplayModesList.Selected = 1;
            video.ApplyBtnClick();
            Step(form);
            Assert.Equal(2, host.Scale);
            AssertSurface(form, 960, 540);
            Assert.Equal((960, 540), (form.UI.General.Manager.WinWidth, form.UI.General.Manager.WinHeight));
        });

    [InstalledFact]
    public void FullScreenUsesRealOutputAtEveryScale()
        => Boot(fullscreen: true, 3_420, 2_214, outputSize: (3_420, 2_140), body: (form, host) =>
        {
            VideoDialog video = form.UI.VideoDialog;
            video.SetPlayScene();
            VideoDialog.SetVideoMode(video, fullScreen: VideoDialog.ScreenMode.Game);
            Step(form);
            for (int scale = 1; scale <= 4; scale++)
            {
                video.ShowModes();
                Assert.Equal(4, video.DisplayModesList.Items.Count);
                Assert.StartsWith($"{scale}x ({3_420 / scale}x{2_140 / scale})", Entry(video, index: scale - 1), comparisonType: StringComparison.Ordinal);
                video.DisplayModesList.Selected = scale - 1;
                video.ApplyBtnClick();
                Step(form);
                Assert.Equal(scale, host.Scale);
                AssertSurface(form, 3_420 / scale, 2_140 / scale);
                PresentedView view = host.Presented[^1];
                Assert.Equal(scale, view.Scale);
                Assert.Equal((3_420, 2_140), (view.OutputWidth, view.OutputHeight));
                Assert.InRange(view.Left, 0, scale - 1);
                Assert.InRange(view.Top, 0, scale - 1);
            }
        });

    [InstalledFact]
    public void FullScreenOutputChangeResizesTheGameAndTheTitle()
        => Boot(fullscreen: true, 3_420, 2_214, outputSize: (3_420, 2_140), storedScale: 2, body: (form, host) =>
        {
            VideoDialog video = form.UI.VideoDialog;
            video.SetPlayScene();
            VideoDialog.SetVideoMode(video, fullScreen: VideoDialog.ScreenMode.Game);
            Step(form);
            AssertSurface(form, 1_710, 1_070);

            host.OutputSize = (2_560, 1_440);
            form.DesktopChanged();
            Step(form);
            Step(form);
            AssertSurface(form, 1_280, 720);

            host.OutputSize = (3_420, 1_800);
            video.SetTitleScene();
            VideoDialog.SetVideoMode(video, fullScreen: VideoDialog.ScreenMode.Title);
            form.DesktopChanged();
            Step(form);
            Step(form);
            AssertSurface(form, 1_140, 480);
        });

    [InstalledFact]
    public void PhoneHidesTheModeControlAndCollapsesItsSpace()
        => Boot(fullscreen: false, 2_556, 1_179, outputSize: (2_556, 1_179), storedScale: 3,
            minimumImage: (VideoScale.MobileMinimumWidth, VideoScale.MobileMinimumHeight), capability: FullscreenCapability.Hidden,
            body: (form, _) =>
            {
                AssertSurface(form, 852, 393);
                VideoDialog video = form.UI.VideoDialog;
                video.ShowModes();
                Assert.False(video.FullscreenCheckBox.Visible);
                Assert.False(video.FullscreenLabel.Visible);
                Assert.False(video.LargeTitleCheckBox.Visible);
                Assert.False(video.LargeTitleLabel.Visible);
                Assert.Equal(248, video.Window.WinHeight);
                Assert.Equal(50, video.ScalesPanel.Alignment.BottomOffset);
                Assert.Equal(3, video.DisplayModesList.Items.Count);
                Assert.StartsWith("3x (852x393)", Entry(video, index: 2), comparisonType: StringComparison.Ordinal);
            });

    [InstalledFact]
    public void TabletShowsFullScreenReadOnly()
        => Boot(fullscreen: true, 2_752, 2_064, outputSize: (2_752, 2_064), storedScale: 2,
            minimumImage: (VideoScale.MobileMinimumWidth, VideoScale.MobileMinimumHeight), capability: FullscreenCapability.ReadOnly,
            body: (form, _) =>
            {
                VideoDialog video = form.UI.VideoDialog;
                video.ShowModes();
                Assert.True(video.FullscreenCheckBox.Visible);
                Assert.True(video.FullscreenCheckBox.Checked);
                Assert.False(video.FullscreenCheckBox.Valid);
                Assert.True(video.FullscreenLabel.Visible);
                Assert.False(video.LargeTitleCheckBox.Visible);
                Assert.False(video.LargeTitleLabel.Visible);
                Assert.Equal(280, video.Window.WinHeight);
                Assert.Equal(4, video.DisplayModesList.Items.Count);
                Assert.StartsWith("4x (688x516)", Entry(video, index: 3), comparisonType: StringComparison.Ordinal);
            });

    [InstalledFact]
    public void SystemWindowStateAndOrientationRefreshAnOpenDialog()
        => Boot(fullscreen: false, 2_752, 2_064, outputSize: (2_752, 2_064), storedScale: 2,
            minimumImage: (VideoScale.MobileMinimumWidth, VideoScale.MobileMinimumHeight), capability: FullscreenCapability.ReadOnly,
            body: (form, host) =>
            {
                VideoSettingsTests.SystemWindowDouble systemWindow = new() { ScreenPixels = (2_752, 2_064) };
                host.SystemWindow = systemWindow;
                VideoDialog video = form.UI.VideoDialog;
                video.ShowModes();
                Assert.False(video.FullscreenCheckBox.Checked);
                Assert.Equal(4, video.DisplayModesList.Items.Count);

                systemWindow.FillsScreen = true;
                form.DesktopChanged();
                Assert.True(video.FullscreenCheckBox.Checked);
                systemWindow.ScreenPixels = (2_064, 2_752);
                form.DesktopChanged();
                Assert.Equal(3, video.DisplayModesList.Items.Count);
                Assert.StartsWith("3x (688x917)", Entry(video, index: 2), comparisonType: StringComparison.Ordinal);
            });

    [InstalledFact]
    public void OrientationWithoutATouchRestoresTheCurrentSelection()
        => BootMiniTablet((form, host, systemWindow) =>
        {
            VideoDialog video = form.UI.VideoDialog;
            video.ShowModes();
            Assert.Equal(2, video.DisplayModesList.Selected);
            TurnUpright(form, host, systemWindow);
            Assert.Equal(1, video.DisplayModesList.Selected);
            TurnLandscape(form, host, systemWindow);
            Assert.Equal(2, video.DisplayModesList.Selected);
            int resets = form.UI.General.LayoutResetCount;
            video.ApplyBtnClick();
            Assert.Equal(3, host.RequestedScale);
            Assert.Equal(resets, form.UI.General.LayoutResetCount);
        });

    [InstalledFact]
    public void OrientationKeepsAValidPlayerPick()
        => BootMiniTablet((form, host, systemWindow) =>
        {
            VideoDialog video = form.UI.VideoDialog;
            video.ShowModes();
            video.DisplayModesList.Selected = 0;
            TurnUpright(form, host, systemWindow);
            Assert.Equal(0, video.DisplayModesList.Selected);
            TurnLandscape(form, host, systemWindow);
            Assert.Equal(0, video.DisplayModesList.Selected);
            video.ApplyBtnClick();
            Assert.Equal(1, host.RequestedScale);
        });

    [InstalledFact]
    public void OrientationForgetsAPlayerPickThatLeavesTheList()
        => BootMiniTablet((form, host, systemWindow) =>
        {
            VideoDialog video = form.UI.VideoDialog;
            video.ShowModes();
            video.DisplayModesList.Selected = 2;
            TurnUpright(form, host, systemWindow);
            Assert.Equal(1, video.DisplayModesList.Selected);
            TurnLandscape(form, host, systemWindow);
            Assert.Equal(2, video.DisplayModesList.Selected);
            video.ApplyBtnClick();
            Assert.Equal(3, host.RequestedScale);
        });

    [InstalledFact]
    public void AltEnterKeepsCheckboxPicksUntilApply()
        => Boot(fullscreen: false, 1_920, 1_080, windowWidth: 800, windowHeight: 600, body: (form, host) =>
        {
            VideoDialog video = form.UI.VideoDialog;
            video.ShowModes();
            video.FullscreenCBChange(video.FullscreenCheckBox);
            video.LargeTitleCheckBox.Checked = false;
            video.LargeTitleCBChange(video.LargeTitleCheckBox);
            form.KeyDown(VirtualKey.Enter, shift: ShiftStates.Alt);
            Step(form);
            Assert.True(host.Fullscreen);
            Assert.False(video.FullscreenCheckBox.Checked);
            Assert.False(video.LargeTitleCheckBox.Checked);
            video.ApplyBtnClick();
            Step(form);
            Assert.False(host.Fullscreen);
            form.KeyDown(VirtualKey.Enter, shift: ShiftStates.Alt);
            Step(form);
            Assert.True(video.FullscreenCheckBox.Checked);
        });

    private static void BootMiniTablet(Action<MainForm, HeadlessDisplayHost, VideoSettingsTests.SystemWindowDouble> body)
        => Boot(fullscreen: true, 2_266, 1_488, outputSize: (2_266, 1_488), storedScale: 3,
            minimumImage: (VideoScale.MobileMinimumWidth, VideoScale.MobileMinimumHeight), capability: FullscreenCapability.ReadOnly,
            body: (form, host) =>
            {
                VideoSettingsTests.SystemWindowDouble systemWindow = new() { FillsScreen = true, ScreenPixels = (2_266, 1_488) };
                host.SystemWindow = systemWindow;
                form.UI.VideoDialog.SetPlayScene();
                VideoDialog.SetVideoMode(form.UI.VideoDialog, fullScreen: VideoDialog.ScreenMode.Game);
                Step(form);
                body(form, host, systemWindow);
            });

    private static void TurnUpright(MainForm form, HeadlessDisplayHost host, VideoSettingsTests.SystemWindowDouble systemWindow)
    {
        systemWindow.ScreenPixels = (1_488, 2_266);
        host.OutputSize = systemWindow.ScreenPixels;
        form.DesktopChanged();
        Assert.Equal(2, host.Scale);
    }

    private static void TurnLandscape(MainForm form, HeadlessDisplayHost host, VideoSettingsTests.SystemWindowDouble systemWindow)
    {
        systemWindow.ScreenPixels = (2_266, 1_488);
        host.OutputSize = systemWindow.ScreenPixels;
        form.DesktopChanged();
        Assert.Equal(3, host.Scale);
    }

    [InstalledFact]
    public void LayoutNeverGoesBelowTheWindowMinimum()
    {
        AssertLayout(null, 500, 400, 640, 480);
        AssertLayout(null, 800, 600, 800, 600);
        AssertLayout(734, 734, 372, 734, 372);

        static void AssertLayout(int? minimumWidth, int windowWidth, int windowHeight, int expectedWidth, int expectedHeight)
            => Boot(fullscreen: false, 1_920, 1_080, windowWidth, windowHeight,
                minimumImage: minimumWidth is int width ? (width, 372) : null,
                body: (form, _) =>
                {
                    form.DisplayResizeBackSurface(windowWidth, windowHeight);
                    Assert.Equal((expectedWidth, expectedHeight), (form.UI.General.Manager.WinWidth, form.UI.General.Manager.WinHeight));
                });
    }

    private static string Entry(VideoDialog video, int index) => DrawnTexts.Unmarked(video.DisplayModesList.Items[index]);

    internal static void Step(MainForm form) => form.Run((int)form.Display.PresentedFrames + 1);

    private static void AssertSurface(MainForm form, int width, int height)
    {
        Assert.Equal((width, height), (form.Display.BackSurfaceWidth, form.Display.BackSurfaceHeight));
        Assert.Equal((Math.Max(form.Display.Host.Fullscreen ? 640 : form.Display.Host.MinimumImage.Width, width), Math.Max(form.Display.Host.Fullscreen ? 480 : form.Display.Host.MinimumImage.Height, height)),
            (form.UI.General.Manager.WinWidth, form.UI.General.Manager.WinHeight));
    }

    private static void AssertTitleHit(MainForm form)
    {
        LibraryImage buttonImage = form.UI.TitleScene.TitleSceneImages[10] ?? throw new InvalidOperationException("The title button image is missing.");
        int sceneWidth = form.Display.BackSurfaceWidth;
        int sceneTop = (form.Display.BackSurfaceHeight / 2) - 240;
        int origin = ((buttonImage.Width + sceneWidth) / 2) - 320;
        int x = origin + (120 * 2) + (buttonImage.Width / 2);
        int y = sceneTop + 400;
        form.UI.TitleScene.WindowMouseMove(shift: default, x, y);
        Assert.Equal(TitleScene.TitleButton.Tutorial, form.UI.TitleScene.HitTest());
    }

    internal static void Boot(
        bool fullscreen,
        int desktopWidth,
        int desktopHeight,
        int windowWidth = 640,
        int windowHeight = 480,
        Action<MainForm, HeadlessDisplayHost>? body = null,
        bool loadSave = false,
        (int Width, int Height)? minimumImage = null,
        GameSettings.Language language = GameSettings.Language.English,
        MemorySettingsStore? settings = null,
        Action<string, ISettingsStore>? prepare = null,
        bool allowSwitches = true,
        int? displayWidth = null,
        int? displayHeight = null,
        int? storedScale = null,
        (int Width, int Height)? outputSize = null,
        bool fitOutput = false,
        FullscreenCapability capability = FullscreenCapability.Changeable,
        string? argument = null,
        bool playIntro = false)
    {
        DirectoryInfo userDirectory = Directory.CreateTempSubdirectory("openaow-k815-");
        InstalledGameGuard guard = new(InstalledSave.Root);
        IFileSystem previousFiles = RtlHost.Files;
        IClock previousClock = RtlHost.Clock;
        ISettingsStore? previousSettings = RtlHost.Settings;
        IDialogService? previousDialogs = RtlHost.Dialogs;
        bool previousExtensions = RtlHost.WritesOwnExtensions;
        IShellService? previousShell = RtlHost.Shell;
        ILoggerFactory previousLoggerFactory = RtlHost.GlobalLoggerFactory;
        string previousExecutable = LegacyApplication.Application.ExeName;
        Action<string> previousMessage = LegacyApplication.MessageHandler;
        try
        {
            LayeredFileSystem files = new(InstalledSave.Root, userDirectory: userDirectory.FullName);
            settings ??= new();
            settings.Write(@"\Software\Triumph Studios\Age of Wonders\General\Skip Intro", value: !playIntro);
            settings.Write(LocalizationRuntime.LanguageKey, value: (int)language);
            settings.Write(@"\Software\Triumph Studios\Age of Wonders\Sound\Music Enabled", value: false);
            settings.Write(@"\Software\Triumph Studios\Age of Wonders\Sound\Sound Effects Enabled", value: false);
            settings.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Display Mode", value: fullscreen ? 1 : 0);
            settings.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Allow Resolution Switches", value: allowSwitches);
            if (displayWidth is int legacyWidth && displayHeight is int legacyHeight)
            {
                settings.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Display Width", value: legacyWidth);
                settings.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Display Height", value: legacyHeight);
            }

            if (storedScale is int scale)
            {
                settings.Write(@"\Software\Triumph Studios\Age of Wonders\Video\Scale", value: scale);
            }

            prepare?.Invoke(userDirectory.FullName, settings);
            QuietHost host = new(InstalledSave.Root, files, settings);
            RtlHost.InstallHost(host);
            HeadlessDisplayHost displayHost = new(userDirectory.FullName, width: windowWidth, height: windowHeight)
            {
                CaptureWhen = static () => false,
                Fullscreen = fullscreen,
                DesktopSize = (desktopWidth, desktopHeight),
                MinimumImage = minimumImage ?? (640, 480),
                FullscreenCapability = capability,
            };
            if (outputSize is { } output)
            {
                displayHost.OutputSize = output;
            }
            else if (fitOutput)
            {
                displayHost.OutputSize = (desktopWidth, desktopHeight);
            }

            displayHost.Scale = storedScale ?? (displayWidth is int width && displayHeight is int height
                ? VideoScale.FromLegacySize(width, height, desktopWidth, desktopHeight, displayHost.MinimumImage.Width, displayHost.MinimumImage.Height, fullscreen: true).Scale
                : 1);
            using MainForm form = MainForm.Create(displayHost, argument: argument ?? (loadSave ? InstalledSave.Stage(userDirectory.FullName) : ""), mute: true, audioOutput: false, playIntro: playIntro);
            body?.Invoke(form, displayHost);
            guard.Verify();
        }
        finally
        {
            RtlHost.Files = previousFiles;
            RtlHost.Clock = previousClock;
            RtlHost.Settings = previousSettings;
            RtlHost.Dialogs = previousDialogs;
            RtlHost.WritesOwnExtensions = previousExtensions;
            RtlHost.Shell = previousShell;
            RtlHost.GlobalLoggerFactory = previousLoggerFactory;
            LegacyApplication.Application.ExeName = previousExecutable;
            LegacyApplication.MessageHandler = previousMessage;
            userDirectory.Delete(recursive: true);
        }
    }

    internal static void Boot(bool fullscreen, bool allowSwitches, int displayWidth, int displayHeight, int desktopWidth, int desktopHeight, int windowWidth, int windowHeight, Action<MainForm, HeadlessDisplayHost> body, bool loadSave = false, (int Width, int Height)? minimumImage = null, GameSettings.Language language = GameSettings.Language.English, MemorySettingsStore? settings = null, Action<string, ISettingsStore>? prepare = null)
        => Boot(fullscreen: fullscreen, desktopWidth: desktopWidth, desktopHeight: desktopHeight, windowWidth: windowWidth, windowHeight: windowHeight, body: body, loadSave: loadSave, minimumImage: minimumImage, language: language, settings: settings, prepare: prepare, allowSwitches: allowSwitches,
            displayWidth: displayWidth > 0 && displayHeight > 0 ? displayWidth : null, displayHeight: displayWidth > 0 && displayHeight > 0 ? displayHeight : null, storedScale: 1);

    private sealed class QuietHost(string gameRoot, LayeredFileSystem files, MemorySettingsStore settings) : IRtlHost, IDialogService, IClock
    {
        public IFileSystem Files => files;
        public IDialogService Dialogs => this;
        public IClock Clock => this;
        public ISettingsStore Settings { get; } = settings;
        public string ExecutableName { get; } = files.ExpandPath(Path.Combine(gameRoot, "AoW.exe"));
        public string GameRoot { get; } = gameRoot;
        public DateTime Now => new(year: 2020, month: 1, day: 2, hour: 3, minute: 4, second: 5, kind: DateTimeKind.Utc);
        public uint TickCount => 0;
        public double ElapsedMilliseconds => 0;

        public void WaitMilliseconds(int milliseconds) => ArgumentOutOfRangeException.ThrowIfNegative(milliseconds);
        public int Show(DialogRequest request) => request.DefaultResult;
    }
}
