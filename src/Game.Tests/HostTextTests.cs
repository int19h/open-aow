using Aow.Platform;
using Aow.Platform.Import;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>The sentences of the hosts at the start and the stop of the game (deviations.md section 361).</summary>
[Collection("Engine")]
[EngineState]
public sealed class HostTextTests
{
    [Fact]
    public void SentenceOfAStopHasTheLanguageOfTheGame()
    {
        IOException error = new("The disk is full.");
        Assert.Equal("OpenAoW stopped.\n\nThe disk is full.", HostSentences.Stopped(error));
        Assert.Equal("The game folders cannot be created in root.\n\nThe disk is full.", HostSentences.FoldersNotCreated("root", error));
        using SavedLanguage german = new(GameSettings.Language.German);
        Assert.Equal("OpenAoW wurde beendet.\n\nThe disk is full.\n\nDas Protokoll liegt in diesem Ordner:\nuser", HostSentences.Stopped(error, logFolder: "user"));
        Assert.Equal("Die Ordner des Spiels k\u00F6nnen in root nicht angelegt werden.\n\nThe disk is full.", HostSentences.FoldersNotCreated("root", error));
    }

    [Fact]
    public void SentenceOfAFailedStartHasTheLanguageOfTheGame()
    {
        using SavedLanguage german = new(GameSettings.Language.German);
        Assert.Equal("Das Spiel ist nicht gestartet.\n\nThe disk is full.", ImportScreenText.DesktopOuterMessage(starting: true, error: new IOException("The disk is full.")));
        Assert.StartsWith("Die Spieldateien von Age of Wonders ", ImportScreenText.FailedStartMessage(), comparisonType: StringComparison.Ordinal);
    }

    /// <summary>Issue 800. The first frame tells the player once that the settings of this run are defaults.</summary>
    [Fact]
    public void SettingsFileThatWasNotReadIsNamedOnce()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-o800-");
        ISettingsStore? settings = RtlHost.Settings;
        Action<string> previous = LegacyApplication.MessageHandler;
        List<string> messages = [];
        try
        {
            string file = Path.Combine(folder.FullName, "settings.json");
            File.WriteAllText(file, contents: "{}");
            using (new FileStream(file, mode: FileMode.Open, access: FileAccess.ReadWrite, share: FileShare.None))
            {
                RtlHost.Settings = new JsonSettingsStore(folder.FullName);
            }

            LegacyApplication.MessageHandler = messages.Add;
            MainForm.ShowPendingMessages();
            MainForm.ShowPendingMessages();
            Assert.Equal([PortMessage.Format(HostText.SettingsUnread, arguments: [file])], messages);
        }
        finally
        {
            LegacyApplication.MessageHandler = previous;
            RtlHost.Settings = settings;
            folder.Delete(true);
        }
    }

    /// <summary>Issue 800. The first frame tells the player once that the settings were damaged and where the copy is.</summary>
    [Fact]
    public void DamagedSettingsFileIsNamedOnceWithItsCopy()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-o800-");
        ISettingsStore? settings = RtlHost.Settings;
        Action<string> previous = LegacyApplication.MessageHandler;
        List<string> messages = [];
        try
        {
            string file = Path.Combine(folder.FullName, "settings.json");
            File.WriteAllText(file, contents: "{ not");
            RtlHost.Settings = new JsonSettingsStore(folder.FullName);
            LegacyApplication.MessageHandler = messages.Add;
            MainForm.ShowPendingMessages();
            MainForm.ShowPendingMessages();
            Assert.Equal([PortMessage.Format(HostText.SettingsRefused, arguments: [file, file + ".rejected"])], messages);
        }
        finally
        {
            LegacyApplication.MessageHandler = previous;
            RtlHost.Settings = settings;
            folder.Delete(true);
        }
    }

    [Theory]
    [InlineData("Die Spieldatei A.ILB ist besch\u00E4digt. Ihre Bilder fehlen.", @"Images\A.ILB")]
    [InlineData("Die Spieldateien A.ILB und B.ILB sind besch\u00E4digt. Ihre Bilder fehlen.", @"Images\A.ILB", @"Images\B.ILB")]
    [InlineData("Die Spieldateien A.MLD, B.MLD und C.MLD sind besch\u00E4digt. Ihre Texte fehlen.", @"Dict\A.MLD", @"Dict\B.MLD", @"Dict\C.MLD")]
    [InlineData("Die Spieldateien A.ILB und B.MLD sind besch\u00E4digt.", @"Images\A.ILB", @"Dict\B.MLD")]
    public void DamagedFilesAreNamedInTheLanguageOfTheGame(string sentence, params string[] files)
    {
        using SavedLanguage german = new(GameSettings.Language.German);
        Assert.Equal(sentence, ImportScreenText.LateFiles(files, offerAgain: false));
        Assert.Equal($"{sentence}\n\nBeim n\u00E4chsten Start k\u00F6nnen Sie die Spieldateien neu hinzuf\u00FCgen.", ImportScreenText.LateFiles(files, offerAgain: true));
    }
}
