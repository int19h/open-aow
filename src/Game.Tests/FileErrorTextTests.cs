using System.Reflection;
using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Saves;
using Aow.Game.Text;
using Aow.Platform;
using Aow.Platform.Import;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>Issue 536. The sentences for a file that was not read or written, and those of the screen for the game files.</summary>
[Collection("Engine")]
[EngineState]
public sealed class FileErrorTextTests
{
    private static readonly FormatDiagnostic s_range = new(Codes.Range, Message: "Level is 9, above 4.") { Path = "Players[1].Level", Value = "9" };

    [Fact]
    public void EnglishKeepsTheExactSentence()
    {
        using SavedLanguage english = new(GameSettings.Language.English);
        Assert.Equal(s_range.PlayerSentence(), FileErrorText.Sentence(s_range));
        Assert.Equal(FileErrorText.NotRead, FileErrorText.Sentence(null));
        Assert.Equal(PortText.FileNotOpened, FileErrorText.Sentence(null, unknown: PortText.FileNotOpened));
    }

    [Fact]
    public void AnotherLanguageNamesTheKindThePlaceAndTheValue()
    {
        using SavedLanguage german = new(GameSettings.Language.German);
        Assert.Equal("Die Datei enth\u00E4lt einen Wert, der nicht erlaubt ist. Players[1].Level. Wert: 9.", FileErrorText.Sentence(s_range));
        Assert.Equal("Die Datei wurde nicht gelesen.", FileErrorText.Sentence(null));
        Assert.Equal(PortMessage.Translate(PortText.CampaignWithoutMap), FileErrorText.Sentence(new(Codes.MissingMember, Message: PortText.CampaignWithoutMap)));
    }

    [Fact]
    public void AReasonOfTheSystemStandsBehindTheSentence()
    {
        using SavedLanguage german = new(GameSettings.Language.German);
        FormatDiagnostic error = FileBoundary.RecordRefusedWrite("one.oasg", profile: GameProfile.WorldMap, error: new IOException("The disk is full.")).Report.Error!;
        Assert.Equal("The file cannot be written: The disk is full.", error.Message);
        Assert.Equal("Die Datei kann nicht geschrieben werden: The disk is full.", FileErrorText.Sentence(error));
    }

    [Fact]
    public void AFaultOfTheProgramDoesNotBlameTheFile()
    {
        using SavedLanguage german = new(GameSettings.Language.German);
        ConversionException missing = Assert.Throws<ConversionException>(static () => EnumCatalog.Require("NoSuchEnum", file: "one.oasg", path: "root.Kind"));
        Assert.Equal("Das Programm konnte die Datei nicht lesen: The enum NoSuchEnum is not in the catalog. root.Kind.", FileErrorText.Sentence(missing.Diagnostic));
        missing = Assert.Throws<ConversionException>(static () => RecordCatalog.Require("NoSuchRecord", file: "one.oasg", path: "root.Kind"));
        Assert.Equal("Das Programm konnte die Datei nicht lesen: The record NoSuchRecord is not in the catalog. root.Kind.", FileErrorText.Sentence(missing.Diagnostic));
        Assert.Equal("Das Programm konnte die Datei nicht lesen: No mapping. root.Kind.", FileErrorText.Sentence(new(Codes.Mapping, Message: "No mapping.") { Path = "root.Kind" }));
    }

    /// <summary>A code without a group gives the sentence that says the least.</summary>
    [Fact]
    public void EachCodeHasASentence()
    {
        string[] codes = [.. typeof(Codes).GetFields(BindingFlags.Public | BindingFlags.Static).Where(static field => field.IsLiteral).Select(static field => (string)field.GetRawConstantValue()!)];
        Assert.True(codes.Length > 30);
        Assert.All(codes, static code => Assert.NotEqual(FileErrorText.NotRead, FileErrorText.TextOf(new(code, Message: "x"))));
    }

    [Theory]
    [InlineData("de-DE", "Spieldateien hinzuf\u00FCgen")]
    [InlineData("fr", "Ajoute les fichiers du jeu")]
    [InlineData("pl-PL", ImportText.Title)]
    [InlineData("not a tag", ImportText.Title)]
    [InlineData(null, ImportText.Title)]
    public void TheImportScreenHasTheLanguageOfTheDevice(string? tag, string title)
    {
        ISettingsStore? settings = RtlHost.Settings;
        try
        {
            RtlHost.Settings = null;
            LanguageFiles.Install();
            ImportScreenText.UseDeviceLanguage(tag);
            Assert.Equal(title, ImportScreenText.TitleFor(MobileStart.Import));
            // A device with a language that the port does not have gets no complaint about a missing folder.
            Assert.Empty(LocalizationRuntime.TakeFaults());
            // The settings of the player are stronger.
            RtlHost.Settings = new MemorySettingsStore();
            Assert.Equal(ImportText.Title, ImportScreenText.TitleFor(MobileStart.Import));
        }
        finally
        {
            RtlHost.Settings = settings;
            LanguageFiles.Install();
        }
    }

    [Fact]
    public void ARefusedImportHasAnEnglishMessageAndASentenceForThePlayer()
    {
        using SavedLanguage german = new(GameSettings.Language.German);
        GameImportException error = new(ImportText.CannotBeWritten, innerException: new IOException("The disk is full."), showsReason: true);
        Assert.Equal($"{ImportText.CannotBeWritten}\n\nThe disk is full.", error.Message);
        Assert.Equal("Die Spieldateien k\u00F6nnen nicht geschrieben werden. Das Ger\u00E4t braucht etwa 400 MB freien Speicher.\n\nThe disk is full.", ImportScreenText.Failure(error));
        Assert.Equal("Android \u00F6ffnet diese Datei nicht.", GameImportException.NotOpened("Android").PlayerMessage);
    }

    [Fact]
    public void APhoneShowsTheKindOfASystemErrorInTheLanguageOfThePlayer()
    {
        using SavedLanguage german = new(GameSettings.Language.German);
        using IDisposable seen = RtlHost.IsolatePlayerSeesFiles(sees: false);
        UnauthorizedAccessException error = new("Access to the path '/var/mobile/Library/a.oasg' is denied.");
        const string Reason = "Das System l\u00E4sst das Spiel die Datei nicht benutzen.";
        Assert.Equal($"Der Import ist fehlgeschlagen.\n\n{Reason}", ImportScreenText.Failure(error));
        Assert.Equal($"OpenAoW wurde beendet.\n\n{Reason}", HostSentences.Stopped(error));
        Assert.Equal($"Die Datei kann nicht gelesen werden: {Reason}", FileErrorText.Sentence(GameBoundary.UnexpectedFileError(error, fileName: "a.oasg").Diagnostic));
        Assert.Equal("Die Datei kann nicht gelesen werden.", FileErrorText.Sentence(GameBoundary.UnexpectedFileError(new IOException("Input/output error : '/var/mobile/a.oasg'", hresult: 5), fileName: "a.oasg").Diagnostic));
    }
}
