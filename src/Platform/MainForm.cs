using Aow.Formats;
using Aow.Game;
using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Host;
using Aow.Game.Layout;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;

namespace Aow.Platform;

/// <summary>The host window and frame procedure from AoWUnit.pas.</summary>
public sealed class MainForm : IGameHost, IDisplayEvents, IDisposable
{
    public Display Display { get; }
    public SdlDisplayController WinDisplayController { get; }
    public SdlDisplayController DisplayController => WinDisplayController;
    public int FCursor { get; set; }
    public LibraryImage? FCursorImage { get; set; }
    public Rect FLastCursorRectangle { get; private set; }
    public bool FCursorChanged { get; private set; }
    public bool IsClosed { get; private set; }
    public bool IsDisposed { get; private set; }
    public LayoutSession Layouts { get; }
    public UIContext UI { get; }

    private readonly IDisplayHost _host;
    private readonly bool _playsIntro;
    private readonly bool _allowsResume;
    private bool _resumeWritesAllowed;
    private bool _ownsResume;
    private bool _systemEnded;
    private DateTime? _resumeWriteTime;
    private bool _created;
    private WindowState _windowState;

    /// <summary>The seat that another program plays (deviations.md section 363), or null.</summary>
    internal SeatWatch? SeatWatch { get; private set; }

    private MainForm(IDisplayHost host, LayoutSession layouts, UIContext ui, bool playsIntro, bool allowsResume)
    {
        _host = host;
        _playsIntro = playsIntro;
        _allowsResume = allowsResume;
        Layouts = layouts;
        UI = ui;
        GameHost.MainForm = this;
        Display = new Display(null)
        {
            Host = host,
            EventSink = this,
            Terminated = () => IsClosed
        };
        WinDisplayController = new SdlDisplayController(host);
    }

    /// <summary>Starts the game on a host.</summary>
    /// <param name="playIntro">True for the played game. A test or a fixture leaves the film out and starts
    /// on the title scene, whatever the settings say.</param>
    public static MainForm Create(IDisplayHost host, string argument = "", bool mute = true, bool audioOutput = false, bool playIntro = false, Action<GameEngine>? engineCreated = null, bool allowsResume = false)
    {
        Startup.InitializeAll();
        // The engine takes the input before the context exists, and the input reads the context at each choice.
        UIContext? ui = null;
        GameEngine engine = Startup.CreateEngine(new Game.UI.LocalPlayerInput(() => ui));
        engineCreated?.Invoke(engine);
        SdlSoundSystem.Install(mute, audioOutput);
        LayoutSession layouts = new();
        ui = new(engine);
        GameLayouts.Initialize(layouts, ui: ui);
        if (layouts.Modules.Count != 77)
        {
            throw new InvalidDataException("The startup requires 77 data modules.");
        }

        MainForm form = new(host, layouts: layouts, ui: ui, playsIntro: playIntro, allowsResume);
        try
        {
            form.Initialize(argument);
            return form;
        }
        catch
        {
            form.Dispose();
            throw;
        }
    }

    private void Initialize(string argument)
    {
        // The playable host only. A test that builds this form leaves the flag false and stays fail-fast.
        if (_host is SdlDisplayHost display && display.ReportInputExceptions)
        {
            InputFault.WritePostmortem = () => PostmortemSave.Write(UI.Engine);
            InputFault.ShowMessage = LegacyApplication.ShowMessage;
            DrawFault.Reporting = true;
            DrawFault.ShowMessage = LegacyApplication.ShowMessage;
        }
        Display.SetUpdateFrameHandler(DisplayUpdateFrame);
        Display.SetResizeBackSurfaceHandler((_, width, height) => DisplayResizeBackSurface(width, height));
        Display.SetSurfaceDataLostHandler((_, _) => UI.General.Manager.Aligned = false);
        Display.SetSwapDisplayControllerHandler(_ => DisplaySwapDisplayController());
        Display.PrimaryDisplayController = WinDisplayController;
        Display.SecondaryDisplayController = WinDisplayController;
        FormCreate();
        _created = true;
        if (_host is SdlDisplayHost window)
        {
            // A phone ends the game in the background without Dispose.
            window.Suspending = Suspend;
            window.SessionEnded = () =>
            {
                _systemEnded = true;
                IsClosed = true;
            };
        }

        _ = Display.ActivateDisplayController(WinDisplayController);
        // The game reads its command line as a path on its own drive, so a host path becomes the file system's public path.
        FormShow(ExpandCommandLine(argument));
        _resumeWritesAllowed = _allowsResume && argument.Length == 0;
        OfferResume();
        // SDL drops a present made while the window is hidden. Show the window, then present the
        // cleared title-size frame, so nothing stretches a smaller image across the desktop.
        _host.Reveal();
        Display.PresentInitialFrame();
    }

    private void OfferResume()
    {
        if (!_resumeWritesAllowed)
        {
            return;
        }

        ResumeSaveInfo? resume;
        try
        {
            resume = ResumeSave.Read(UI.Engine);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ConversionException or InvalidDataException)
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: "MainForm.OfferResume");
            LegacyApplication.ShowMessage(PortMessage.Translate(PortText.ResumeFailed));
            return;
        }
        if (resume is null)
        {
            return;
        }

        _ownsResume = true;
        _resumeWriteTime = RtlHost.Files.LastWriteTime(resume.LogicalPath);
        ResumeSaveInfo chosen = resume;
        foreach (DocumentKind kind in new[] { DocumentKind.Save, DocumentKind.CampaignSave })
        {
            string autosaveName = $"autosave{FileBoundary.WriteExtension(kind)}";
            string autosavePath = $"{UI.Engine.StartupDirectory}Save\\{autosaveName}";
            try
            {
                if (ResumeSave.ReadNamed(UI.Engine, logicalPath: autosavePath) is { } autosave
                    && RtlHost.Files.LastWriteTime(autosave.LogicalPath) > RtlHost.Files.LastWriteTime(chosen.LogicalPath))
                {
                    chosen = autosave;
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ConversionException or InvalidDataException)
            {
                HostLog.HostError(RtlHost.Logger, error: error, location: "MainForm.OfferResume.Autosave");
            }
        }

        string shownName = Path.GetFileName(chosen.RealFileName.Replace('\\', Path.DirectorySeparatorChar));
        string question = PortMessage.Format(PortText.ResumeQuestion, arguments: [shownName, chosen.Day]);
        UI.ConfirmationDialog.Confirm(PortMessage.Translate(PortText.ResumeTitle), text: question, onConfirmed: () =>
        {
            UI.FileDialogWindow.LastFileName = chosen.LogicalPath;
            GameHost.DeferredSetupAction = DeferredSetupAction.OpenSelectedGame;
        });
    }

    private void FormCreate()
    {
        CombatClasses.Register(UI.Engine);
        // A drop of the release set stays in the log. No dialog is open.
        _ = UI.Engine.InitializeHexSpriteSet($"{UI.Engine.StartupDirectory}RELEASE\\RELEASE.HSS", progress: null);
        _windowState = UI.Engine.Registry.ReadMainWindowState();
        UI.SoundDialog.MusicVolumeSlider.Position = UI.Engine.Registry.ReadMusicVolume();
        UI.SoundDialog.EffectsVolumeSlider.Position = UI.Engine.Registry.ReadSfxVolume();
        SoundSettings musicSettings = UI.SoundDialog.Settings;
        musicSettings.MusicEnabled = UI.Engine.Registry.ReadMusicEnabled();
        UI.SoundDialog.Settings = musicSettings;
        SoundSettings sfxSettings = UI.SoundDialog.Settings;
        sfxSettings.SfxEnabled = UI.Engine.Registry.ReadSfxEnabled();
        UI.SoundDialog.Settings = sfxSettings;
        SoundSettings directSoundSettings = UI.SoundDialog.Settings;
        directSoundSettings.UseDirectSound = UI.Engine.Registry.ReadUseDirectSound();
        UI.SoundDialog.Settings = directSoundSettings;
        UI.SoundDialog.SoundQuality = UI.Engine.Registry.ReadSoundQuality();
        SoundSettings sampleVoiceSettings = UI.SoundDialog.Settings;
        sampleVoiceSettings.SampleVoices = 16;
        UI.SoundDialog.Settings = sampleVoiceSettings;
        SoundSettings sampleRateSettings = UI.SoundDialog.Settings;
        sampleRateSettings.SampleRate = UI.SoundDialog.SoundQuality == SoundDialog.LowSoundQuality ? SoundSettings.LowSampleRate : SoundSettings.FullSampleRate;
        UI.SoundDialog.Settings = sampleRateSettings;
        SoundSettings outputModeSettings = UI.SoundDialog.Settings;
        outputModeSettings.OutputMode = UI.SoundDialog.SoundQuality switch
        {
            SoundDialog.LowSoundQuality => SoundOutputModes.Mono | SoundOutputModes.Bits8,
            SoundDialog.MediumSoundQuality => SoundOutputModes.Mono | SoundOutputModes.Bits16,
            SoundDialog.HighSoundQuality => SoundOutputModes.Stereo | SoundOutputModes.Bits16,
            _ => SoundOutputModes.Stereo | SoundOutputModes.Bits16 | SoundOutputModes.HighQuality
        };
        UI.SoundDialog.Settings = outputModeSettings;
        if (UI.SoundDialog.SoundQuality != SoundDialog.NoSound)
        {
            _ = AudioPlayback.InitializeSoundSystem("SDL", UI.SoundDialog.Settings);
            AudioPlayback.SetMusicVolume(UI.SoundDialog.MusicVolumeSlider.Position);
            AudioPlayback.SetSfxVolume(UI.SoundDialog.EffectsVolumeSlider.Position);
        }
        UI.VideoDialog.LargeTitleScreen = UI.Engine.Registry.ReadLargeTitleScreen();
        VideoDialog.SetVideoMode(UI.VideoDialog, fullScreen: _host.Fullscreen ? VideoDialog.ScreenMode.Game : VideoDialog.ScreenMode.Windowed);
        if (_host.Fullscreen)
        {
            (int titleWidth, int titleHeight) = UI.VideoDialog.FullscreenTitleSize();
            _host.ResizeImage(titleWidth, titleHeight);
            Display.ResizeBackSurfaces(titleWidth, titleHeight);
        }

        UI.General.Manager.WinWidth = Display.BackSurfaceWidth;
        UI.General.Manager.WinHeight = Display.BackSurfaceHeight;
        UI.General.Manager.Aligned = false;
        string name = UI.Engine.Registry.ReadString(0);
        if (!DelphiStrings.IsEmpty(name))
        {
            UI.MultiWindow.TcpNameEdit.Text = name;
            UI.MultiWindow.IpxNameEdit.Text = name;
        }
        string address = UI.Engine.Registry.ReadString(1);
        if (!DelphiStrings.IsEmpty(address))
        {
            UI.MultiWindow.IPAddressEdit.Text = address;
        }

        WindowActions.RestoreWindowLayout(UI.General);
        _ = RtlHost.Files.SetCurrentDirectory(UI.Engine.StartupDirectory);
        UI.Engine.CombatFont = UI.Fonts.Age8;
    }

    // A refused command line is the same as a name that is not a file. FormShow then leaves the intro or the title up.
    private static string ExpandCommandLine(string argument)
    {
        if (argument.Length == 0)
        {
            return argument;
        }

        try
        {
            if (argument.Length < 2 || argument[1] != ':')
            {
                argument = Path.GetFullPath(argument);
            }
            return RtlHost.Files.ExpandPath(argument);
        }
        catch (Exception error) when (error is ArgumentException or UnauthorizedAccessException or NotSupportedException or PathTooLongException)
        {
            return argument;
        }
    }

    // A command-line save names a world or campaign save by its original or own extension (own-formats.md 2.9).
    public static bool IsSaveName(string argument)
        => DocumentKind.Save.HasExtension(Path.GetExtension(argument)) || DocumentKind.CampaignSave.HasExtension(Path.GetExtension(argument));

    private void FormShow(string argument)
    {
        // The startup has installed the sound host.
        AudioHost.SongPlayer.SetSongChangeHandler(_ => UI.SoundDialog.SongChange());
        UI.Engine.OutputDebugString($"ParamStr: {argument}");
        if (argument.Length != 0 && RtlHost.Files.FileExists(argument) && IsSaveName(argument))
        {
            UI.TitleScene.ShowScene(false);
            GameHost.DeferredSetupAction = DeferredSetupAction.OpenSelectedGame;
            UI.FileDialogWindow.LastFileName = argument;
            return;
        }
        if (_playsIntro && !UI.Engine.Registry.ReadDebugMode() && !UI.Engine.Registry.ReadSkipIntro())
        {
            UI.IntroScene.Execute();
        }
        else
        {
            UI.TitleScene.ShowScene(true);
        }
    }

    // AoWUnit.pas:448 DisplaySwapDC gives the full screen controller its size, and its activation
    // sizes the back surfaces to it (TDDrawFullScrDC.Activate). AoWUnit.pas:397 DisplayActivateDC
    // marks the windowed mode, and the display's Resize after this handler sizes the back surfaces
    // to the window (TWindowsDC.Activate). The one controller runs this after the host switched.
    private void DisplaySwapDisplayController()
    {
        SaveWindowedOutputSize();
        if (_host.Fullscreen)
        {
            UI.VideoDialog.RestoreFullscreenMode();
            (int width, int height) = UI.VideoDialog.FullscreenSize();
            Display.ResizeBackSurfaces(width, height);
        }
        else
        {
            VideoDialog.SetVideoMode(UI.VideoDialog, fullScreen: VideoDialog.ScreenMode.Windowed);
        }

        if (UI.VideoDialog.Window.Visible)
        {
            UI.VideoDialog.ShowModes();
        }
    }

    public void DisplayResizeBackSurface(int width, int height)
    {
        // Desktop full screen keeps 640 by 480. Phones and tablets use their shared minimum in
        // every system mode, including the read-only full screen of an iPad.
        (int minimumWidth, int minimumHeight) = _host.FullscreenCapability == FullscreenCapability.Changeable && _host.Fullscreen ? (640, 480) : _host.MinimumImage;
        UI.General.Manager.WinWidth = Math.Max(minimumWidth, Display.BackSurfaceWidth);
        UI.General.Manager.WinHeight = Math.Max(minimumHeight, Display.BackSurfaceHeight);
        UI.General.FollowImage();
    }

    /// <summary>Lets another program play a seat of each map that the player opens.</summary>
    public void WatchSeat(SeatRequest request) => SeatWatch = new SeatWatch(request, ui: UI, layouts: Layouts);

    public void Run(int frames = 0)
    {
        if (frames > 0 && Display.PresentedFrames >= frames)
        {
            return;
        }

        Display.FramePresented = frame =>
        {
            if (frames > 0 && frame >= frames)
            {
                Display.StopUpdateFrameLoop();
            }
        };
        Display.StartUpdateFrameLoop();
    }

    public void DisplayUpdateFrame(object sender, DisplayController? displayController, int surfaceType)
    {
        RtlHost.Clock.WaitMilliseconds(UI.Engine.Registry.ReadDebugMode() ? 1 : 0);
        switch (GameHost.DeferredSetupAction)
        {
            // The setup screen asks for this action, and it has its control while it is open.
            case DeferredSetupAction.PlayerSetupDone:
                GameHost.DeferredSetupAction = DeferredSetupAction.None;
                _ = UI.ScenarioSetup.SetupControl.PlayerSetupDone();
                break;
            case DeferredSetupAction.OpenSelectedGame:
                GameHost.DeferredSetupAction = DeferredSetupAction.None;
                FileDialogWindow.OpenSelectedGame(UI.FileDialogWindow);
                break;
            case DeferredSetupAction.None:
                break;
            default:
                break;
        }
        if (UI.SetupEvents.DirectPlay.DPlay is not null)
        {
            UI.SetupEvents.DirectPlay.CheckMessages();
        }

        try
        {
            try
            {
                AudioPlayback.ProcessSound();
            }
            catch (Exception error)
            {
                if (!DrawFault.Record(error, itemKind: "ProcessSound"))
                {
                    throw;
                }
            }

            try
            {
                if (SeatWatch is not null)
                {
                    SeatWatch.RunFrame(UI.Engine.StrategicMapOrNull);
                }
                else
                {
                    UI.Engine.StrategicMapOrNull?.NewFrame();
                }
            }
            catch (Exception error)
            {
                InputFault.MarkStateUnknown();
                HostLog.CatchDialog(RtlHost.Logger, location: "MainForm.DisplayUpdateFrame.NewFrame", text: "Exception during AoWHSMap.NewFrame", error: error);
                LegacyApplication.ShowMessage("Exception during AoWHSMap.NewFrame");
            }

            if (displayController?.GetSurface(1) is Surface back)
            {
                (int x, int y) = Display.GetMousePosition();
                // The map scrolls at a finger too, but only a mouse has a cursor.
                int cursorX = _host.CursorShown ? x : -1;
                bool haveRectangle = false;
                Rect rectangle = default;
                try
                {
                    rectangle = GetCursorRectangle(cursorX, y);
                    haveRectangle = true;
                }
                catch (Exception error)
                {
                    if (!DrawFault.Record(error, itemKind: "Cursor"))
                    {
                        throw;
                    }
                }

                if (haveRectangle)
                {
                    StrategicMap? strategicMap = UI.Engine.StrategicMapOrNull;
                    FCursorChanged |= (strategicMap is not null && strategicMap.Mouse.CursorVisible) ||
                        FLastCursorRectangle.Left != rectangle.Left || FLastCursorRectangle.Top != rectangle.Top ||
                        FLastCursorRectangle.Right != rectangle.Right || FLastCursorRectangle.Bottom != rectangle.Bottom;
                }

                // Scroll runs even when the cursor cannot be drawn. Pen hover never scrolls. A failed cursor is not drawn.
                try
                {
                    if (UI.Engine.StrategicMapOrNull is not null && _host.EdgeScrollAllowed)
                    {
                        ScrollMap(x, y);
                    }
                }
                catch (Exception error)
                {
                    if (!DrawFault.Record(error, itemKind: "ScrollMap"))
                    {
                        throw;
                    }
                }

                try
                {
                    UI.General.Manager.DrawSurface(back);
                }
                catch (Exception error)
                {
                    if (!DrawFault.Record(error, itemKind: "DrawSurface"))
                    {
                        throw;
                    }
                }

                if (haveRectangle)
                {
                    if (cursorX != -1 && back.Lock() is { IsReady: true, Surface: var descriptor })
                    {
                        try
                        {
                            try
                            {
                                DrawCursor(cursorX, y, surface: descriptor);
                            }
                            catch (Exception error)
                            {
                                if (!DrawFault.Record(error, itemKind: "Cursor"))
                                {
                                    throw;
                                }
                            }
                        }
                        finally
                        {
                            _ = back.Unlock();
                        }
                    }

                    FLastCursorRectangle = rectangle;
                }

                try
                {
                    UI.DebugWindow.ShowFrameRate(Display.CurrentFrameRate);
                }
                catch (Exception error)
                {
                    if (!DrawFault.Record(error, itemKind: "ShowFrameRate"))
                    {
                        throw;
                    }
                }
            }

            UI.PyreScreen.EndFailedScreen();
            if (_host.TextInputShown && UI.General.Manager.FocusedTextField() is null)
            {
                _host.HideTextInput();
            }

            StrategicMap? engineStrategicMap = UI.Engine.StrategicMapOrNull;
            if (engineStrategicMap is not null && engineStrategicMap.ExitPending)
            {
                UI.General.ReturnToTitle();
            }

            try
            {
                UI.VideoDialog.ApplyMode();
            }
            catch (Exception error)
            {
                if (!DrawFault.Record(error, itemKind: "ApplyMode"))
                {
                    throw;
                }
            }
        }
        finally
        {
            ShowPendingMessages();
        }
    }

    /// <summary>The settings file and the named files come first, then the language files. A draw message that is still waiting follows them.</summary>
    internal static void ShowPendingMessages()
    {
        ShowSettingsFaults();
        GameReadFailures.ShowPending();
        ShowLanguageFaults();
        DrawFault.ShowPending();
    }

    private static void ShowSettingsFaults()
    {
        try
        {
            if (RtlHost.Settings?.TakeUnreadFile() is { } unread)
            {
                LegacyApplication.ShowMessage(PlayerFiles.Sentence(HostText.SettingsUnread, closed: HostText.SettingsUnreadClosed, paths: [unread], isLogged: true));
            }

            if (RtlHost.Settings?.TakeRefusedFile() is var (file, copy))
            {
                LegacyApplication.ShowMessage(PlayerFiles.Sentence(HostText.SettingsRefused, closed: HostText.SettingsRefusedClosed, paths: [file, copy], isLogged: true));
            }
        }
        catch (Exception error)
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: "MainForm.ShowSettingsFaults");
        }
    }

    // The game goes on without the files, so one message names them all.
    private static void ShowLanguageFaults()
    {
        IReadOnlyList<string> faults = LocalizationRuntime.TakeFaults();
        if (faults.Count == 0)
        {
            return;
        }

        try
        {
            LegacyApplication.ShowMessage(string.Join(separator: "\n\n", values: faults));
        }
        catch (Exception error)
        {
            HostLog.HostError(RtlHost.Logger, error: error, location: "MainForm.ShowLanguageFaults");
        }
    }

    private int CursorIndex => FCursor == MapWindow.MapMouseCursor && UI.Engine.StrategicMapOrNull is not null ? UI.Engine.StrategicMap.Mouse.Cursor : FCursor;

    public Rect GetCursorRectangle(int x, int y)
    {
        Rect rectangle = default;
        if (x == -1)
        {
            return rectangle;
        }

        void Include(LibraryImage? image, int deltaX, int deltaY)
        {
            if (image is null)
            {
                return;
            }

            Rect bounds = image.VisualDimensions;
            bounds.Left += x + deltaX;
            bounds.Right += x + deltaX;
            bounds.Top += y + deltaY;
            bounds.Bottom += y + deltaY;
            _cursorBounds = _cursorBounds.Union(bounds);
        }
        _cursorBounds = default;
        if (UI.Engine.StrategicMapOrNull is not null)
        {
            Include(FCursorImage, -15, -20);
            if (CursorIndex != 1)
            {
                Include(ImageDraw.OptionalSlot(UI.Engine.GamePack.CursorImages, index: CursorIndex), -25, -25);
            }
        }
        else if (FCursor != 1)
        {
            Include(ImageDraw.Optional(UI.Graphics.Cursors, index: FCursor), -25, -25);
        }

        rectangle = _cursorBounds;
        return rectangle;
    }

    private Rect _cursorBounds;

    public void DrawCursor(int x, int y, in LockedSurface surface)
    {
        if (x == -1)
        {
            return;
        }

        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (strategicMap is not null && strategicMap.Status.Contains(HexSpriteMapStatuses.Activated))
        {
            FCursorImage?.Show(x - 15, y - 20, lockedSurface: surface);
            LibraryImage? image = CursorIndex != 1 ? ImageDraw.OptionalSlot(UI.Engine.GamePack.CursorImages, index: CursorIndex) : null;
            if (image is null)
            {
                return;
            }

            if (strategicMap.SeatedPlayer is not null && strategicMap.CombatMap is null)
            {
                Player? player = strategicMap.Players[strategicMap.SeatedPlayer];
                if (player.IsBusy && player.GameOverStatus == GameOverStatus.None)
                {
                    image.ShowBlended(x - 25, y - 25, lockedSurface: surface, table: GraphicsState.AlphaBlendTable.GetLookupTables(Math.Abs(((strategicMap.Frame << 2) % 100) - 50) + 30));
                    FCursorChanged = true;
                    return;
                }
            }
            image.Show(x - 25, y - 25, lockedSurface: surface);
        }
        else if (FCursor != 1 && ImageDraw.Optional(UI.Graphics.Cursors, index: FCursor) is { } drawnImage)
        {
            drawnImage.ShowClipped(x - 25, y - 25, lockedSurface: surface);
        }
    }

    public void ScrollMap(int x, int y)
    {
        if (General.HasModalWindow(UI.General) || x == -1 || !_host.HasFocus)
        {
            return;
        }

        if (x <= 1)
        {
            UI.MapWindow.MapViewer.SceneX -= 16;
        }
        // DisplayUpdateFrame scrolls for a frame of the active controller, which has a front surface.
        if (x >= Display.ActiveDisplayController!.GetSurface(0)!.Width - 1)
        {
            UI.MapWindow.MapViewer.SceneX += 16;
        }
        if (y <= 1)
        {
            UI.MapWindow.MapViewer.SceneY -= 16;
        }
        if (y >= Display.ActiveDisplayController!.GetSurface(0)!.Height - 1)
        {
            UI.MapWindow.MapViewer.SceneY += 16;
        }
    }

    // What the fingers moved the map that made no whole step yet.
    private int _panX, _panY;

    private bool MapFollowsFingers => UI.Engine.StrategicMapOrNull is not null && !General.HasModalWindow(UI.General);

    /// <summary>One finger, two fingers on a trackpad and a wheel move the map or the list under them. Elsewhere a finger is the left button of a mouse.</summary>
    public FingerDrag DragAt(int x, int y)
        => TargetAt(x, y) with { TurnsPages = UI.General.Manager.TurnsPagesAt(x, y) };

    /// <summary>A swipe to the side turns the page of a book. The first and the last page stay.</summary>
    public void TurnPage(bool isForward, int x, int y) => UI.General.Manager.WindowUnder(x, y)?.TurnPage(isForward);

    /// <summary>Tells later whether the window at this point is still the one there, in the same scene and turn.</summary>
    public Func<GesturePlace> WatchPlace(int x, int y)
    {
        UIComponent? window = UI.General.Manager.WindowUnder(x, y);
        (StrategicMap? Map, CombatMap? Battle, PlayerId? Player, PlayerId? Fighter, int Day) scene = Scene();
        return () => Scene() != scene ? GesturePlace.SceneChanged
            : ReferenceEquals(UI.General.Manager.WindowUnder(x, y), objB: window) ? GesturePlace.Same
            : GesturePlace.WindowGone;

        (StrategicMap?, CombatMap?, PlayerId?, PlayerId?, int) Scene()
            => UI.Engine.StrategicMapOrNull is { } map
                ? (map, map.CombatMap, map.SeatedPlayer, map.CombatMap?.SeatedPlayer, map.Day)
                : default;
    }

    private FingerDrag TargetAt(int x, int y)
        => UI.General.Manager.WheelStepHeight(x, y) is > 0 and var stepHeight
            ? new FingerDrag(FingerDragTarget.List, stepHeight)
            : MapFollowsFingers && ReferenceEquals(UI.General.Manager.WindowUnder(x, y), objB: UI.MapWindow.MainWindow)
                ? new FingerDrag(FingerDragTarget.Map)
                : default;

    /// <summary>The map follows the fingers and the wheel, where no dialog is above it.</summary>
    public void Pan(int x, int y)
    {
        if (!MapFollowsFingers)
        {
            return;
        }

        // The fog and the shadows are a checkerboard of single pixels that belongs to the map. A move by
        // an odd number of pixels swaps its two colors on the screen, which flickers.
        const int grain = 2;
        _panX += x;
        _panY += y;
        (int stepsX, _panX) = Math.DivRem(_panX, grain);
        (int stepsY, _panY) = Math.DivRem(_panY, grain);
        UI.MapWindow.MapViewer.SceneX -= stepsX * grain;
        UI.MapWindow.MapViewer.SceneY -= stepsY * grain;
    }

    // The on-screen keyboard opens for a click in a text field, not for a field that a dialog
    // focuses by itself, and closes when the field loses the focus or its window closes.
    private void ShowTextInput(int x, int y)
    {
        if (UI.General.Manager.FocusedTextField() is { Window: { } window } field)
        {
            int left = window.AbsoluteLeft + field.WinLeft, top = window.AbsoluteTop + field.WinTop;
            if (x >= left && x < left + field.WinWidth && y >= top && y < top + field.WinHeight)
            {
                _host.ShowTextInput(top, bottom: top + field.WinHeight);
            }
        }
    }

    public void MouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        Display.MouseButtons = shift;
        UI.General.Manager.CheckMouseDown(button, shift, x, y);
    }

    public void MouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Display.MouseButtons = shift;
        try
        {
            UI.General.Manager.CheckMouseUp(button, shift, x, y);
            if (button == MouseButton.Left)
            {
                ShowTextInput(x, y);
            }
        }
        finally
        {
            if (UI.Engine.StrategicMapOrNull?.Mouse is GameMapMouse mouse)
            {
                mouse.ResetRectangleSelection();
            }
        }
    }

    public void MouseMove(ShiftStates shift, int x, int y)
    {
        Display.MouseButtons = shift;
        UI.General.Manager.CheckMouseMove(shift, x, y);
    }

    public void MouseWheel(int steps, ShiftStates shift, int x, int y) => UI.General.Manager.CheckMouseWheel(steps, shift, x, y);

    public void KeyDown(VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Enter && shift.Contains(ShiftStates.Alt))
        {
            // Alt+Enter is the player choosing the other mode. The note is set before the switch.
            _host.NoteDisplayModeChosenByPlayer();
            _ = Display.SwapDisplayController();
            return;
        }
        key = UI.General.Manager.CheckKeyDown(key, shift);
        if (key == VirtualKey.F1 && UI.Engine.StrategicMapOrNull is not null && UI.Engine.StrategicMap.GameType == GameType.Tutorial)
        {
            TutorialWindow.ShowTutorialMessage(UI.TutorialWindow);
        }
    }

    public void KeyUp(VirtualKey key, ShiftStates shift) => UI.MapWindow.ReleaseEndTurnKey(key);

    public void KeyPress(byte key) => _ = UI.General.Manager.CheckKeyPress(key);

    public void DoubleClick()
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (strategicMap is not null && !General.HasModalWindow(UI.General))
        {
            strategicMap.Mouse.DoubleClick();
        }
    }

    public void Resize(int width, int height)
    {
        // In full screen, Display.Resize reads ClientSize (the current image) and runs
        // DisplayResizeBackSurface without changing the size. Windowed, skip Display.Resize when
        // ClientSize already matches the back surface (such as a 1-pixel drag at scale > 1 or a
        // clamp at the minimum), so the windows are not laid out for nothing.
        if (!_host.Fullscreen)
        {
            (int clientWidth, int clientHeight) = _host.ClientSize;
            if (clientWidth != Display.BackSurfaceWidth || clientHeight != Display.BackSurfaceHeight)
            {
                Display.Resize();
            }
        }

        // A pixel-size change, including a density change. Full screen reads the real output again.
        UI.VideoDialog.DesktopChanged();
    }

    public void DesktopChanged() => UI.VideoDialog.DesktopChanged();

    public void FocusChanged(bool active)
    {
        if (!active)
        {
            Display.MouseButtons = default;
            UI.MapWindow.ReleaseEndTurnKeys();
        }
    }

    public bool CloseRequested()
    {
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (strategicMap is null)
        {
            return IsClosed = true;
        }

        if (strategicMap.CombatMap is null)
        {
            strategicMap.ExitGame(ExitGameMode.Terminate, (_, exited) => IsClosed |= exited);
            return IsClosed |= UI.Engine.StrategicMap.ExitPending;
        }
        UI.ConfirmationDialog.Confirm(UI.Engine.TranslateResourceString(LobbyText.ConfirmText), text: UI.Engine.TranslateResourceString(PopupWindows.QuitCombatText),
            onConfirmed: UI.PopupWindows.SurrenderCombat);
        return false;
    }

    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        IsDisposed = true;
        if (_host is SdlDisplayHost window)
        {
            window.Suspending = null;
            window.SessionEnded = null;
        }

        SeatWatch?.Dispose();
        Display.Dispose();
        WinDisplayController.Dispose();
        AudioPlayback.ReleaseSoundSystem();
        if (_created)
        {
            SaveSettings();
        }
        if (_ownsResume && !_systemEnded)
        {
            try
            {
                ResumeSave.InvalidateIfUnchanged(UI.Engine, expectedWriteTime: _resumeWriteTime);
            }
            catch (Exception error)
            {
                HostLog.HostError(RtlHost.Logger, error: error, location: "MainForm.Dispose.Resume");
            }
        }
        if (GameHost.MainForm == this)
        {
            GameHost.MainForm = null;
        }
    }

    private void Suspend()
    {
        SaveSettings();
        if (!_resumeWritesAllowed)
        {
            return;
        }

        bool dialogOpen = General.HasModalWindow(UI.General) || UI.ProgressDialog.Window.Visible || UI.FileDialogWindow.Window.Visible;
        if (!ResumeSave.CanWrite(UI.Engine, hasOpenDialog: dialogOpen))
        {
            ResumeSave.Reconcile(UI.Engine);
            return;
        }

        ResumeSaveInfo written = ResumeSave.WriteSnapshot(UI.Engine);
        _resumeWriteTime = RtlHost.Files.LastWriteTime(written.LogicalPath);
        _ownsResume = true;
    }

    private void SaveWindowedOutputSize()
    {
        if (_host is SdlDisplayHost display && display.WindowSizeToStore is { } size)
        {
            UI.Engine.Registry.WriteMainWindowPosition(new Rect(0, 0, size.Width, size.Height));
        }
    }

    // The settings that no dialog writes when it closes. The exit and the way to the background both save them here.
    private void SaveSettings()
    {
        UI.Engine.EmailGames.SaveAgain();
        UI.General.SaveLayout();
        GameSettings registry = UI.Engine.Registry;
        if (_host is SdlDisplayHost currentDisplay)
        {
            _windowState = currentDisplay.CurrentWindowState;
            SaveWindowedOutputSize();
        }

        registry.WriteMainWindowState(_windowState);
        registry.WriteString(0, value: UI.MultiWindow.TcpNameEdit.Text);
        registry.WriteString(1, value: UI.MultiWindow.IPAddressEdit.Text);
        // Command-line values apply to this run. Applying a real change in the dialog saves the
        // changed choices. Alt+Enter saves the mode and leaves a forced scale for this run only.
        bool modeForcedAndUntouched = _host is SdlDisplayHost display && display.DisplayModeForced && !display.DisplayModeChosenByPlayer;
        bool scaleForcedAndUntouched = _host is SdlDisplayHost scaleDisplay && scaleDisplay.ScaleForced && !scaleDisplay.ScaleChosenByPlayer;
        bool modeMayBeStored = _host is not SdlDisplayHost modeDisplay || modeDisplay.DisplayModeChoiceMayBeStored;
        bool scaleMayBeStored = _host is not SdlDisplayHost scaleChoiceDisplay || scaleChoiceDisplay.ScaleChoiceMayBeStored;
        bool largeTitleMayBeStored = _host is not SdlDisplayHost largeTitleDisplay || largeTitleDisplay.LargeTitleChoiceMayBeStored;
        if (!modeForcedAndUntouched && modeMayBeStored)
        {
            registry.WriteDisplayMode(_host.Fullscreen ? 1 : 0);
        }

        if (!scaleForcedAndUntouched && scaleMayBeStored)
        {
            registry.WriteDisplayScale(_host.RequestedScale);
        }

        if (largeTitleMayBeStored)
        {
            registry.WriteLargeTitleScreen(UI.VideoDialog.LargeTitleScreen);
        }
        registry.WriteUseDirectSound(UI.SoundDialog.Settings.UseDirectSound);
        registry.WriteSfxEnabled(UI.SoundDialog.Settings.SfxEnabled);
        registry.WriteMusicEnabled(UI.SoundDialog.Settings.MusicEnabled);
        registry.WriteSoundQuality(UI.SoundDialog.SoundQuality);
        registry.WriteSfxVolume(UI.SoundDialog.EffectsVolumeSlider.Position);
        registry.WriteMusicVolume(UI.SoundDialog.MusicVolumeSlider.Position);
    }
}
