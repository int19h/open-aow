// Translated from AOWPyreScrn.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Audio;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiPaths;
namespace Aow.Game.UI.Dialogs;

// game-over event, animation frame
public sealed partial class PyreScreen(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Panel DeadPanel { get; private set; } = null!;
    public Image LeaderFaceFrame { get; private set; } = null!;
    public UserDrawBox PyreAnimationView { get; private set; } = null!;

    private object? _animation;

    public SongStatus? SavedSongStatus { get; set; }

    private ExecuteDoneEvent? _done;

    // The results window ends the pyre screen: it takes the done handler, the slot is empty
    // before the handler runs, and the handler runs once.
    internal ExecuteDoneEvent? TakeDoneHandler()
    {
        ExecuteDoneEvent? done = _done;
        _done = null;
        return done;
    }

    public GameOverEventLog? GameOverEvent { get; set; }

    private int _animationFrame;

    /// <summary>The screen closes on its own after this many updates.</summary>
    private const int ShownFrames = 450;

    /// <summary>The nine cells of the fire loop. Each one shows for three updates.</summary>
    private const int FireFrameCount = 9;
    private const int UpdatesPerFireFrame = 3;

    // AOWPyreScrn.pas:114
    public void ClearFire()
    {
        if (_animation is not null)
        {
            (_animation as IDisposable)?.Dispose();
            _animation = null;
        }
    }

    // The map of a screen that failed. The end of the chain is still to run for it.
    private StrategicMap? _failedMap;

    // AOWPyreScrn.pas:119
    // A results screen that fails ends as the continue button ends it (docs/specs/deviations.md section 240).
    public void FinishScreen()
    {
        if (GateSwitches.EmulateOriginalBugs)
        {
            OpenResults();
            return;
        }

        try
        {
            OpenResults();
        }
        catch
        {
            TeardownSequence.RunRelease(name: "results panel", release: () => UI.ResultsWindow.ResultsPanel.Visible = false);
            _failedMap = UI.Engine.StrategicMapOrNull;
            throw;
        }
    }

    // AOWPyreScrn.pas:127
    // A picture or a mode that fails puts the screen back, and the end of the chain runs as after the
    // continue button. The original leaves the overlay (docs/specs/deviations.md section 240).
    public void ShowGameOver(GameOverEventLog eventLog, ExecuteDoneEvent? done)
    {
        if (GateSwitches.EmulateOriginalBugs)
        {
            OpenGameOver(eventLog, done: done);
            return;
        }

        WindowManager manager = UI.General.Manager;
        int applied = manager.OverlayPriority;
        int pending = manager.PendingOverlayPriority;
        bool isTitlePanelVisible = UI.TitleWindow.TitlePanel.Visible;
        bool isDeadPanelVisible = DeadPanel.Visible;
        bool isMainWindowVisible = UI.TitleWindow.MainWindow.Visible;
        SongStatus? previousSong = SavedSongStatus;
        VideoDialog.SceneState scene = UI.VideoDialog.CaptureScene();
        string directory = RtlHost.Files.CurrentDirectory;
        try
        {
            OpenGameOver(eventLog, done: done);
        }
        catch
        {
            TeardownSequence.RunRelease(name: "pyre fire", release: ClearFire);

            // The volume comes first, because the song fades in to it.
            TeardownSequence.RunRelease(name: "pyre volume", release: () => AudioPlayback.FadeMusicVolume(UI.SoundDialog.MusicVolumeSlider.Position, speed: 1));
            TeardownSequence.RunRelease(name: "pyre song", release: () =>
            {
                if (!ReferenceEquals(SavedSongStatus, previousSong) && SavedSongStatus is not null)
                {
                    _ = SongStatus.RestoreSongStatus(SavedSongStatus);
                }

                SavedSongStatus = previousSong;
            });
            TeardownSequence.RunRelease(name: "pyre panels", release: () =>
            {
                UI.TitleWindow.TitlePanel.Visible = isTitlePanelVisible;
                DeadPanel.Visible = isDeadPanelVisible;
                UI.TitleWindow.MainWindow.Visible = isMainWindowVisible;
            });
            TeardownSequence.RunRelease(name: "pyre video", release: () => UI.VideoDialog.RestoreScene(scene));
            TeardownSequence.RunRelease(name: "pyre overlay", release: () => manager.RestoreOverlay(applied, pending: pending));
            TeardownSequence.RunRelease(name: "pyre directory", release: () => _ = RtlHost.Files.SetCurrentDirectory(directory));
            _failedMap = UI.Engine.StrategicMapOrNull;
            throw;
        }
    }

    // Runs the end of the chain after a screen that failed. The frame calls it when the map and the windows
    // are done, because the end can close the map, and the screen can fail inside a move of that map.
    // The player has read the first failure, so a failure of the end goes to the log file.
    internal void EndFailedScreen()
    {
        if (_failedMap is not { } map)
        {
            return;
        }

        _failedMap = null;
        try
        {
            if (ReferenceEquals(map, UI.Engine.StrategicMapOrNull))
            {
                UI.ResultsWindow.EndGameOver(isClick: false);
            }
            else
            {
                // Another way out closed the game first. The log belongs to that game.
                GameOverEvent = null;
                _done = null;
            }
        }
        catch (Exception error)
        {
            HostLog.Fallback(RtlHost.Logger, error: error, location: "PyreScreen.EndFailedScreen");
        }
    }

    private void OpenResults()
    {
        ClearFire();
        UI.Graphics.PyreFrames.ReleaseDiscardableImageData();
        UI.PyreScreen.DeadPanel.Visible = false;
        ShowResults(UI.ResultsWindow);
    }

    private void OpenGameOver(GameOverEventLog eventLog, ExecuteDoneEvent? done)
    {
        _animationFrame = 0;
        GameOverEvent = eventLog;
        _done = done;
        SavedSongStatus = AudioPlayback.BackupSongStatus();
        _ = (AudioHost.SoundSystem?.FadeMusicVolume(0, speed: 1));
        UI.General.Manager.OverlayPriority = WindowManager.FullScreenOverlayPriority;
        switch (UI.Engine.StrategicMap.Players[eventLog.Player].GameOverStatus)
        {
            case GameOverStatus.Lost:
                _animation = AudioPlayback.PlaySample("Sfx\\Attack\\Fireloop.wav", volume: 64, looped: true, delay: 0, panning: SamplePanning.Center, callback: null);
                UI.Engine.StrategicMap.TutorialControl.ShowMessage(68, isImmediate: true, isShownOnce: true);
                break;
            case GameOverStatus.Won:
                UI.Engine.StrategicMap.TutorialControl.ShowMessage(67, isImmediate: true, isShownOnce: true);
                break;
            case GameOverStatus.None:
            default:
                break;
        }

        UI.Graphics.PyreFrames.LoadDiscardableImageData();
        UI.TitleWindow.TitlePanel.Visible = false;
        PlacePicture();
        UI.PyreScreen.DeadPanel.Visible = true;
        UI.VideoDialog.SetSceneSize(WindowManager.FullImageWidth, height: WindowManager.FullImageHeight);
        VideoDialog.SetVideoMode(UI.VideoDialog, fullScreen: VideoDialog.ScreenMode.Title);
        UI.VideoDialog.ApplyMode();
        UI.TitleWindow.MainWindow.Visible = true;
        _ = RtlHost.Files.SetCurrentDirectory(ExtractFileDir(LegacyApplication.Application.ExeName));
    }

    // AOWPyreScrn.pas:48
    public void DeadPnlUpdate()
    {
    }

    // AOWPyreScrn.pas:51
    public void DeadPnlMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (shift.AllowsCommand)
        {
            FinishScreen();
        }
    }

    // AOWPyreScrn.pas:54
    public void LeaderFaceFrPreDraw(LockedSurface lockedSurface)
    {
        Rect faceRectangle = default;
        StrategicMap? strategicMap = UI.Engine.StrategicMapOrNull;
        if (strategicMap is not null)
        {
            faceRectangle.Left = DeadPanel.AbsoluteLeft + LeaderFaceFrame.WinLeft + 45;
            faceRectangle.Right = faceRectangle.Left + UIGraphics.FaceWidth;
            faceRectangle.Top = DeadPanel.AbsoluteTop + LeaderFaceFrame.WinTop + 35;
            faceRectangle.Bottom = faceRectangle.Top + UIGraphics.FaceHeight;
            // A player without a leader has no face, and the frame stays empty.
            strategicMap.Players[strategicMap.SeatedPlayer].Leader?.ShowFace(faceRectangle, lockedSurface);
        }
    }

    // AOWPyreScrn.pas:69
    public void PyreAnimationUpdate()
    {
        PyreAnimationView.IsDrawn = false;
        DeadPanel.IsDrawn = false;
        _animationFrame += 1;
        if (_animationFrame > ShownFrames)
        {
            FinishScreen();
        }

        if (_animationFrame > 16777215)
        {
            _animationFrame = 0;
        }
    }

    // AOWPyreScrn.pas:77
    public void PyreAnimationDraw(LockedSurface lockedSurface)
    {
        int x = PyreAnimationView.WinWidth / 2;
        int y = Math.Max(TextTop, val2: TextStartTop - (_animationFrame / 2)) + DeadPanel.AbsoluteTop - PictureRise;
        x += DeadPanel.AbsoluteLeft;
        string text;
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        // The screen is open only with its log.
        switch (strategicMap.Players[GameOverEvent!.Player].GameOverStatus)
        {
            case GameOverStatus.Lost:
                int frame = _animationFrame / UpdatesPerFireFrame % FireFrameCount;
                if (UI.Engine.Demo)
                {
                    frame = 0;
                }
                ImageDraw.Required(UI.Graphics.PyreFrames, index: frame).Show(DeadPanel.AbsoluteLeft + PyreAnimationView.WinLeft, DeadPanel.AbsoluteTop + FireTop - PictureRise, lockedSurface);
                text = $"{strategicMap.Players[GameOverEvent.Player].GetNameWithRace()}, {UI.Engine.TranslateResourceString(s_yourReignHasEndedText)}";
                UI.Fonts.Age15BlackOnBrown.SetTextCentered(x, y, text, lockedSurface);
                break;
            case GameOverStatus.Won:
                ImageDraw.Required(UI.Graphics.VictoryFrames, index: 0).Show(DeadPanel.AbsoluteLeft + PyreAnimationView.WinLeft, DeadPanel.AbsoluteTop - PictureRise, lockedSurface);
                text = $"{UI.Engine.StrategicMap.Players[GameOverEvent.Player].GetNameWithRace()}, {UI.Engine.TranslateResourceString(s_youWereVictoriousText)}";
                UI.Fonts.Age15WhiteOnGrey.SetTextCentered(x, y, text, lockedSurface);
                break;
            case GameOverStatus.None:
            default:
                break;
        }
    }

    // AOWPyreScrn.pas:110
    [SuppressMessage("Style", "IDE0010:Populate switch", Justification = "A key this method does not read does nothing.")]
    public void DeadPnlKeyDown(in VirtualKey key, ShiftStates shift)
    {
        switch (key)
        {
            case VirtualKey.Enter:
            case VirtualKey.Escape:
                FinishScreen();
                break;
            default:
                break;
        }
    }

    private static readonly string s_continueText = "Continue";

    private static readonly string s_replayText = "Replay";

    private static readonly string s_youWereVictoriousText = "you were victorious!";

    private static readonly string s_yourReignHasEndedText = "your reign has ended!";

    private static void ShowResults(ResultsWindow window)
    {
        _ = AudioPlayback.PlaySong(window.UI.Engine.Demo ? "Songs\\Special\\end2.s3m" : "Songs\\Special\\Sunset.it", fadeOut: 2, fadeIn: 2, loop: true);

        _ = (AudioHost.SoundSystem?.SetMusicVolume(0));
        AudioPlayback.FadeMusicVolume(window.UI.SoundDialog.MusicVolumeSlider.Position, speed: 1);
        window.Players.Clear();
        StrategicMap strategicMap = window.UI.Engine.StrategicMap;
        for (int playerIndex = 1, last = strategicMap.Players.Count - 1; playerIndex <= last; playerIndex++)
        {
            if (strategicMap.Players[playerIndex].PlayerType != PlayerType.Independent)
            {
                window.Players.Add(PlayerId.FromInt32(playerIndex));
            }
        }

        for (int controlIndex = 0; controlIndex < window.Controls.Count; controlIndex++)
        {
            window.Controls[controlIndex].Visible = controlIndex < window.Players.Count;
            bool isSeatedPlayer = controlIndex < window.Players.Count && window.Players[controlIndex] == window.UI.Engine.StrategicMap.SeatedPlayer;
            window.Controls[controlIndex].Checked = isSeatedPlayer;
        }

        if (window.UI.Engine.Campaign is not null && window.UI.Engine.StrategicMap.Players[window.UI.Engine.StrategicMap.SeatedPlayer].GameOverStatus == GameOverStatus.Lost)
        {
            string replay = window.UI.Engine.TranslateResourceString(s_replayText);
            window.ContinueButton.Text = replay;
            window.ExitButton.Visible = true;
        }
        else
        {
            string continueText = window.UI.Engine.TranslateResourceString(s_continueText);
            window.ContinueButton.Text = continueText;
            window.ExitButton.Visible = false;
        }

        window.UI.ResultsWindow.ResultsPanel.Visible = true;
    }
}
