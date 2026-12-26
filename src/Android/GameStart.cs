using Aow.Platform;
using Aow.Platform.Import;
using Aow.Platform.Logging;
using Aow.Rtl;
using Aow.Rtl.Host;
using Microsoft.Extensions.Logging;
using SDL;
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
        string game = GameFolders.Game(root);
        string user = Path.Combine(root, "user");
        if (!GameDataImporter.ReadyToPlay(game))
        {
            return false;
        }

        try
        {
            _ = Directory.CreateDirectory(game);
            _ = Directory.CreateDirectory(user);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ShowError($"The game folders cannot be created in {root}.\n\n{error.Message}");
            return true;
        }

        using ILoggerFactory loggerFactory = HostLogging.Create(user);
        GlobalExceptionHandlers.Install(loggerFactory);
        RtlHost.LoggerFactory = loggerFactory;
        try
        {
            if (GateSwitches.CultureError("OpenAoW") is { } culture)
            {
                ShowError(culture);
                return true;
            }

            GateSwitches.Enter("Game", arguments: []);
            PlayerFolders.EnsureTurnFolders(user, logger: loggerFactory.CreateLogger("OpenAoW"));
            _ = SDL_SetHint("SDL_ORIENTATIONS", "LandscapeLeft LandscapeRight");
            // Without this, Back ends the activity in the middle of a game.
            _ = SDL_SetHint("SDL_ANDROID_TRAP_BACK_BUTTON", "1");
            using SdlHost host = SdlHost.ForPlayer(game, userDirectory: user, scale: scale, fullscreen: false, loggerFactory: loggerFactory, displayModeForced: true, minimumImage: (640, 320));
            RtlHost.InstallHost(host);
            using MainForm form = MainForm.Create(host.Display, mute: false, audioOutput: true, playIntro: true);
            form.Run();
            return true;
        }
        catch (Exception error)
        {
            if (GameDataImporter.IsGameDataFailure(error, game))
            {
                try
                {
                    GameDataImporter.OfferAgain(game);
                }
                catch (Exception write) when (write is IOException or UnauthorizedAccessException)
                {
                    HostLog.HostError(loggerFactory.CreateLogger("OpenAoW"), error: write, location: "GameStart.OfferAgain");
                }

                HostLog.HostError(loggerFactory.CreateLogger("OpenAoW"), error: error, location: "GameStart.Run");
                ShowError($"The Age of Wonders game files cannot be read.\n\n{error.Message}\n\nThe next start asks for the game again. Saved games stay in:\n{user}");
                return true;
            }

            HostLog.HostError(loggerFactory.CreateLogger("OpenAoW"), error: error, location: "GameStart.Run");
            ShowError($"OpenAoW stopped.\n\n{error.Message}\n\nThe log is in:\n{user}");
            return true;
        }
    }

    private static unsafe void ShowError(string text)
        => _ = SDL_ShowSimpleMessageBox(SDL_MessageBoxFlags.SDL_MESSAGEBOX_ERROR, title: "OpenAoW", message: text, window: null);
}
