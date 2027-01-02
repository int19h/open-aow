using Aow.Game.Host;
using Aow.Platform;
using Aow.Platform.Import;
using Aow.Platform.Logging;
using Aow.Rtl;
using Aow.Rtl.Host;
using Microsoft.Extensions.Logging;
using static SDL.SDL3;

namespace Aow.Mobile;

/// <summary>
/// Starts the game as <c>src/Aow/Program.cs</c> does, with folders in place of a command line.
/// It names no Android type, so it compiles on a desktop too.
/// </summary>
internal static class GameStart
{
    public static bool Run(string root, int scale)
    {
        GameReadFailures.Open();
        string game = GameFolders.Game(root);
        string user = Path.Combine(root, path2: "user");
        try
        {
            _ = Directory.CreateDirectory(user);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ShowError(HostSentences.FoldersNotCreated(root, error));
            return true;
        }

        using ILoggerFactory loggerFactory = HostLogging.Create(user);
        GlobalExceptionHandlers.Install(loggerFactory);
        RtlHost.LoggerFactory = loggerFactory;
        if (!GameDataImporter.ReadyToPlay(game))
        {
            return false;
        }

        try
        {
            _ = Directory.CreateDirectory(game);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ShowError(HostSentences.FoldersNotCreated(root, error));
            return true;
        }

        bool playing = false;
        try
        {
            // Set before Create. Cleared once Create has returned, so an error while the program
            // closes is not a failed start.
            playing = true;
            if (GateSwitches.CultureError("OpenAoW") is { } culture)
            {
                ShowError(culture);
                return true;
            }

            GateSwitches.Enter("Game", arguments: []);
            PlayerFolders.EnsureFolders(user, logger: loggerFactory.CreateLogger("OpenAoW"));
            _ = SDL_SetHint("SDL_ORIENTATIONS", "LandscapeLeft LandscapeRight");
            // Without this, Back ends the activity in the middle of a game.
            _ = SDL_SetHint("SDL_ANDROID_TRAP_BACK_BUTTON", "1");
            using SdlHost host = SdlHost.ForPlayer(game, userDirectory: user, scale: scale, fullscreen: false, loggerFactory: loggerFactory, displayModeForced: true, playerSeesFiles: RtlHost.PlayerSeesFiles, minimumImage: (VideoScale.MobileMinimumWidth, VideoScale.MobileMinimumHeight));
            RtlHost.InstallHost(host);
            using MainForm form = MainForm.Create(host.Display, mute: false, audioOutput: true, playIntro: true, allowsResume: true);
            // Create presents the first frame. A game file that did not read stops here, before the loop.
            if (ImportScreenText.DamagedStart(game) is { } damaged)
            {
                ShowError(damaged);
                return true;
            }

            playing = false;
            ImportScreenText.WatchLateFiles(game, offerAgain: true);
            try
            {
                form.Run();
                return true;
            }
            catch (Exception error)
            {
                HostLog.HostError(loggerFactory.CreateLogger("OpenAoW"), error: error, location: "GameStart.Run");
                ShowError(HostSentences.Stopped(error, logFolder: user));
                return true;
            }
        }
        catch (Exception error)
        {
            HostLog.HostError(loggerFactory.CreateLogger("OpenAoW"), error: error, location: "GameStart.Run");
            if (playing)
            {
                if (ImportScreenText.DamagedStart(game) is { } damaged)
                {
                    try
                    {
                        ShowError(damaged);
                    }
                    catch (Exception shown)
                    {
                        HostLog.HostError(loggerFactory.CreateLogger("OpenAoW"), error: shown, location: "GameStart.Run");
                    }

                    return true;
                }

                if (GameDataImporter.Next(game, playerFolder: user, failure: error) == MobileStart.ImportDamaged)
                {
                    ShowError(ImportScreenText.FailedStartMessage(error));
                    return true;
                }
            }

            ShowError(HostSentences.Stopped(error, logFolder: user));
            return true;
        }
    }

    private static void ShowError(string text) => HostErrorBox.Show(text);
}
