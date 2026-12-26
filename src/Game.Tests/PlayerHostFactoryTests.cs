using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 720. The player host reports an input or drawing error and continues. The postmortem
/// save is written under the player directory. Settings stay in the settings directory. A host
/// built for a test lets the error leave the run.
/// </summary>
[Collection("SDL window")]
public sealed class PlayerHostFactoryTests
{
    [SdlWindowFact]
    public void APlayerHostReportsErrorsAndKeepsSettingsBesideThePlayerDirectory()
    {
        if (SdlWindowTestHost.Dispatch(typeof(PlayerHostFactoryTests), methodName: nameof(APlayerHostReportsErrorsAndKeepsSettingsBesideThePlayerDirectory), output: null))
        {
            return;
        }

        string root = Path.Combine(Path.GetTempPath(), "openaow-g720-" + Guid.NewGuid().ToString("N"));
        string game = Path.Combine(root, "game");
        string player = Path.Combine(root, "player");
        string settings = Path.Combine(root, "settings");
        _ = Directory.CreateDirectory(game);
        try
        {
            using (SdlHost playerHost = SdlHost.ForPlayer(game, userDirectory: player, settingsDirectory: settings, fullscreen: false, hidden: true, vsync: false))
            {
                Assert.True(playerHost.Display.ReportInputExceptions);
                string userDirectory = ((LayeredFileSystem)playerHost.Files).UserDirectory;
                Assert.Equal(Path.TrimEndingDirectorySeparator(Path.GetFullPath(player)), userDirectory);
                playerHost.Settings.Write("Video/Width", value: 640);
            }

            Assert.True(File.Exists(Path.Combine(settings, "settings.json")));
            Assert.False(File.Exists(Path.Combine(player, "settings.json")));

            using SdlHost plain = new(game, userDirectory: player, settingsDirectory: settings, fullscreen: false, hidden: true, vsync: false);
            Assert.False(plain.Display.ReportInputExceptions);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
