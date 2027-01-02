using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Aow.Game.Host;
using Aow.Platform;
using Aow.Platform.Import;
using Aow.Platform.Logging;
using Aow.Rtl;
using Aow.Rtl.Host;
using Microsoft.Extensions.Logging;
using static SDL.SDL3;

namespace Aow.Ios;

/// <summary>The iOS entry. UIKit owns the main thread, so SDL starts the application and
/// calls back into <see cref="RunGame"/> once it has launched, where the game runs its own
/// frame loop as on the desktop.</summary>
internal static unsafe class Program
{
    public static int Main()
    {
        NativeLibrary.SetDllImportResolver(typeof(SDL.SDL3).Assembly, resolver: ResolveSdl);
        SceneFiles.Attach();
        return SDL_RunApp(0, argv: null, mainFunction: &RunGame, reserved: 0);
    }

    // The xcframework embeds SDL3.framework in the bundle's Frameworks directory.
    private static nint ResolveSdl(string name, Assembly assembly, DllImportSearchPath? path)
        => name == "SDL3" ? NativeLibrary.Load("@rpath/SDL3.framework/SDL3", assembly, searchPath: path) : 0;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int RunGame(int argumentCount, byte** argumentValues)
    {
        // SDL keeps the application alive after this returns, with an empty screen. The process
        // services of the game start once, so a second start needs a new process anyway.
        Environment.Exit(Run());
        return 0;
    }

    private static void ShowError(string text)
    {
        ScreenTurn.Finish();
        HostErrorBox.Show(text);
    }

    private static int Run()
    {
        GameReadFailures.Open();
        string library = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library");
        string gameRoot = Path.Combine(library, "Application Support", "GameData");
        string settingsDirectory = Path.Combine(library, "Application Support", "OpenAoW");
        // The Files app shows this folder, so the player can copy saves and e-mail games in and out.
        string playerDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents");
        // Before the first message. InstallHost sets the same choice again from the host.
        RtlHost.ChoosePlayerSeesFiles(sees: false, gameRoot, settingsDirectory, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        try
        {
            _ = Directory.CreateDirectory(settingsDirectory);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            string parent = Path.GetDirectoryName(settingsDirectory) ?? library;
            ShowError(HostSentences.FoldersNotCreated(parent, error));
            return 1;
        }
        // iPadOS gives the application a window of any shape and turns it with the iPad. SDL swaps the width and
        // the height of its view when it knows only landscape, and the picture then has another size than the window.
        bool isPhone = UIDevice.CurrentDevice.UserInterfaceIdiom == UIUserInterfaceIdiom.Phone;
        _ = SDL_SetHint(SDL_HINT_ORIENTATIONS, value: isPhone ? "LandscapeLeft LandscapeRight" : "LandscapeLeft LandscapeRight Portrait PortraitUpsideDown");
        // The silent switch mutes the game, and the player's own music goes on. SDL's default ignores the switch.
        _ = SDL_SetHint(SDL_HINT_AUDIO_CATEGORY, value: "ambient");

        using ILoggerFactory loggerFactory = HostLogging.Create(settingsDirectory, honorEnvironmentOverrides: false);
        GlobalExceptionHandlers.Install(loggerFactory);
        RtlHost.LoggerFactory = loggerFactory;
        ILogger logger = loggerFactory.CreateLogger("OpenAoW");
        PlayerFolders.Prepare(playerDirectory, settingsDirectory, logger);
        ImportScreenText.UseDeviceLanguage(NSLocale.PreferredLanguages.FirstOrDefault());
        bool playing = false;
        try
        {
            // Set before Create. Cleared once Create has returned, so an error while the program
            // closes is not a failed start.
            playing = true;
            MobileStart next = GameDataImporter.Next(gameRoot, playerFolder: playerDirectory);
            if (next is MobileStart.Import or MobileStart.ImportAfterDamage or MobileStart.ImportIncomplete)
            {
                ImportScreen.Run(gameRoot, log: error => HostLog.HostError(logger, error: error, location: "Ios.ImportScreen"), mode: next);
            }

            // One game pixel for one point: 3 on an iPhone 15 Pro, 2 on an iPad.
            int scale = Math.Max(1, (int)Math.Round(UITraitCollection.CurrentTraitCollection.DisplayScale));
            using SdlHost host = SdlHost.ForPlayer(gameRoot, userDirectory: playerDirectory, settingsDirectory: settingsDirectory, scale: scale, fullscreen: false, loggerFactory: loggerFactory, displayModeForced: true, playerSeesFiles: false, minimumImage: (VideoScale.MobileMinimumWidth, VideoScale.MobileMinimumHeight), fullscreenCapability: isPhone ? FullscreenCapability.Hidden : FullscreenCapability.ReadOnly);
            SdlPinch.Remove(host.Display);
            host.Display.SystemWindow = isPhone ? null : SystemWindow.Of(host.Display);
            host.Display.MessageBoxOpening = ScreenTurn.Finish;
            RtlHost.InstallHost(host);
            using TextFieldCursor textFieldCursor = new();
            using MainForm form = MainForm.Create(host.Display, argument: "", mute: false, audioOutput: true);
            using PencilInteraction? pencil = PencilInteraction.Attach(host.Display);
            using TrackpadZoom? trackpad = TrackpadZoom.Attach(host.Display);
            SceneFiles.Start(form.OpenFile);
            // An iPhone has no menu bar, and an iPad has one since iPadOS 26.
            if (!isPhone && OperatingSystem.IsIOSVersionAtLeast(26))
            {
                SystemMenuBar.Attach(form, host.Display);
            }

            // Create presents the first frame. A game file that did not read stops here, before the loop.
            if (ImportScreenText.DamagedStart(gameRoot) is { } damaged)
            {
                ShowError(damaged);
                return 1;
            }

            playing = false;
            ImportScreenText.WatchLateFiles(gameRoot, offerAgain: true);
            try
            {
                form.Run();
                return 0;
            }
            catch (Exception error)
            {
                HostLog.HostError(logger, error: error, location: "Ios.RunGame");
                ShowError(HostSentences.Stopped(error));
                return 1;
            }
        }
        catch (Exception error)
        {
            HostLog.HostError(logger, error: error, location: "Ios.RunGame");
            if (playing)
            {
                if (ImportScreenText.DamagedStart(gameRoot) is { } damaged)
                {
                    try
                    {
                        ShowError(damaged);
                    }
                    catch (Exception shown)
                    {
                        HostLog.HostError(logger, error: shown, location: "Ios.RunGame");
                    }

                    return 1;
                }

                if (GameDataImporter.Next(gameRoot, playerFolder: playerDirectory, failure: error) == MobileStart.ImportDamaged)
                {
                    ShowError(ImportScreenText.FailedStartMessage(error));
                    return 1;
                }
            }

            ShowError(HostSentences.Stopped(error));
            return 1;
        }
    }
}
