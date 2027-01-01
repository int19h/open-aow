using System.Collections.Concurrent;
using System.Text;
using Aow.Game.Magic.Abilities;
using Aow.Game.Text;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.ModTool.Texts;
using Aow.Platform;
using Aow.Rtl.Localize;
using Microsoft.Extensions.Logging;

namespace Aow.Game.Tests;

/// <summary>
/// The language folders of docs/specs/texts.md with the invented language of testdata/language/zz. No test here needs
/// an installed game.
/// </summary>
[Collection("Engine")]
public sealed class LanguageFolderTests
{
    private const string TestTag = "zz";

    private static readonly string[] s_testFiles =
    [
        "1-screens.po", "2-messages.po", "3-rules.po", "4-story.po", "5-map-texts.po", "6-names.po", "7-untranslated-so-far.po",
    ];

    /// <summary>The form of the files that a translator passes on has codes in place of the English texts, and it gives the same game.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextOfSevenFilesIsFoundByItsPlace(bool isPublished)
    {
        using Folders folders = new();
        folders.AddTestLanguage();
        if (isPublished)
        {
            folders.PublishTestLanguage();
        }

        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: TestTag);

        Assert.Equal("Zolu", Form("Close", form: "TWorldMap", component: "Cancel"));
        Assert.Equal("Zolibu", Form("Close", form: "TIWindow", component: "Close"));
        Assert.Equal("Umoru", Form("Undead", form: "TWorldMap", component: "Undead"));
        Assert.Equal("Umori", Text("ResStr", text: "Undead"));
        Assert.Equal("Kasiru %s.", Text("ResStr", text: "%s has been cast."));
        Assert.Equal("Pirima.\nSeguna.\nTeriza.", Text("Release", text: "First line.<eol>Second line."));
        Assert.Equal("Gera kominu.", Text("Campaign", text: "The war begins."));
        Assert.Equal("Vilo sileno", Text("CampMaps", text: "A quiet village"));
        Assert.Equal("Garado mapo", Text("CustMaps", text: "Guard"));
        Assert.Equal("Aludo", Text("Release", text: "Alda"));
        Assert.Equal("Zungo", Form("Language", form: "TGamePlayDlg", component: "LanguageLbl"));
        foreach (string domain in new[] { "AoW", "ResStr", "Release", "Campaign", "CampMaps", "CustMaps" })
        {
            Assert.Equal("Nulo esu.", Text(domain, text: "Nobody is here."));
        }

        Assert.Empty(LocalizationRuntime.TakeFaults());
    }

    [Fact]
    public void TextWithoutATranslationStaysEnglish()
    {
        using Folders folders = new();
        folders.AddTestLanguage();
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: TestTag);

        Assert.Equal("Win", Text("ResStr", text: "Win"));
        Assert.Equal("Draw", Text("ResStr", text: "Draw"));
        Assert.Equal("Nobody knows this text", Text("ResStr", text: "Nobody knows this text"));
        // The English file of the port is the last language of the chain.
        Assert.Equal("Undead", Text("ResStr", text: "Undead(plural)"));
        // The name of the language is no translation of the word.
        Assert.Equal("English", Text("CustMaps", text: "English"));
    }

    [Theory]
    [InlineData("OpenAoW")]
    [InlineData("OpenAoW/PortText.LanguageName")]
    public void NameOfTheLanguageIsNoTranslationOfTheWordElsewhere(string place)
    {
        using Folders folders = new();
        folders.Write("game/Text/jbo/a.po", Entry("English", translation: "jbobau", place: place));
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: "jbo");

        Assert.Equal("English", Text("CustMaps", text: "English"));
        Assert.Equal("jbobau", PortMessage.Translate(PortText.LanguageName));
    }

    [Fact]
    public void TextFromElsewhereServesAMapOfAPlayer()
    {
        using Folders folders = new();
        folders.AddTestLanguage();
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: TestTag);

        Assert.Equal("Gera kominu.", Text("CustMaps", text: "The war begins."));
        Assert.Equal("Vilo sileno", Text("Release", text: "A quiet village"));
    }

    [Fact]
    public void VariantAsksItsLanguageAndThenEnglish()
    {
        using Folders folders = new();
        folders.Write("user/Text/pt-BR/a.po", Entry("One", translation: "Um do Brasil"));
        folders.Write("user/Text/pt/a.po", Entry("One", translation: "Um"), Entry("Two", translation: "Dois"));
        folders.Write("user/Text/en/a.po", Entry("Two", translation: "2"), Entry("Three", translation: "3"));
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: "pt-BR");

        Assert.Equal("Um do Brasil", Text("ResStr", text: "One"));
        Assert.Equal("Dois", Text("ResStr", text: "Two"));
        Assert.Equal("3", Text("ResStr", text: "Three"));
        Assert.Equal("Four", Text("ResStr", text: "Four"));
    }

    [Fact]
    public void LaterFileWinsAndTheFolderOfThePlayerHidesTheFolderOfTheGame()
    {
        using Folders folders = new();
        folders.Write("game/Text/zz/1-screens.po", Entry("One", translation: "game one"), Entry("Two", translation: "game two"));
        folders.Write("user/Text/ZZ/1-screens.PO", Entry("One", translation: "player one"));
        folders.Write("game/Text/zz/2-more.po", Entry("Two", translation: "second"), Entry("Three", translation: "second"));
        folders.Write("user/Text/ZZ/zz-fixes.po", Entry("Three", translation: "fixed"));
        folders.Write("user/Text/ZZ/._zzz.po", "a file of macOS with other content");
        folders.Write("user/Text/ZZ/notes.txt", "not a text file of the game");
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: TestTag);

        Assert.Equal("player one", Text("ResStr", text: "One"));
        Assert.Equal("second", Text("ResStr", text: "Two"));
        Assert.Equal("fixed", Text("ResStr", text: "Three"));
        Assert.Empty(LocalizationRuntime.TakeFaults());
    }

    [Fact]
    public void FileOfTheLanguageCorrectsAPortText()
    {
        using Folders folders = new();
        folders.Write("user/Text/de/fixes.po", Entry(PortText.Website, translation: "Seite im Netz", place: "OpenAoW"));
        folders.Settings.Write(LocalizationRuntime.LanguageKey, value: (int)GameSettings.Language.German);

        Assert.Equal("Seite im Netz", PortMessage.Translate(PortText.Website));
        Assert.Equal("Beschreibung", PortMessage.Translate(PortText.Description));
    }

    /// <summary>Every text that a class with <see cref="PortTextsAttribute"/> holds, so a new one is in this test too.</summary>
    [Fact]
    public void FolderTranslatesEveryTextOfThePort()
    {
        using Folders folders = new();
        Dictionary<string, string> texts = TextCatalogTests.PortConstants();
        folders.Write("user/Text/zz/port.po", entries: [.. texts.Concat(TextCatalogTests.PortPlurals().SelectMany(static text => new[] { text.Value.Singular, text.Value.Plural }, resultSelector: static (text, form) => new KeyValuePair<string, string>(text.Key, value: form)))
            .Select(text => Entry(text.Value, translation: $"[{text.Value}]", place: text.Key))]);
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: TestTag);

        Assert.All(texts.Values, text => Assert.Equal($"[{text}]", PortMessage.Translate(text)));
        Assert.Equal("[The game loaded with 10 objects that could not be read:]", PortMessage.FormatPlural(PortText.DroppedObjects, count: 10, arguments: [10]));
        using (new EmulatedOriginalBugs(isOn: false))
        {
            Assert.Equal($"[{PortText.NoPlaceToWarp}]", AbilityRules.TranslatePortText(PortText.NoPlaceToWarp));
        }

        DroppedObjectReport report = new("one.oasg");
        report.Dropped.Add(new("Unit", Path: "root.Units[1]", Message: "lost", Error: new KeyNotFoundException()));
        Assert.Equal([$"[{PortText.DroppedObjects.Singular}]", "[Unit at root.Units[1]: lost]", $"[{PortText.FullDroppedList}]"], actual: [.. report.Lines()]);
    }

    [Theory]
    [InlineData("%0:d Dateien")]
    [InlineData("%3:s")]
    [InlineData("100 % von %0:s")]
    public void WrongValueInAMessageOfThePortShowsTheEnglishMessage(string translation)
    {
        using Folders folders = new();
        folders.Write("user/Text/zz/port.po", Entry(PortText.KeptTurnFile, translation: translation, place: "OpenAoW"));
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: TestTag);

        Assert.Equal("Check E-mail did not finish moving the turn file. The copy is still at turn.asg.", PortMessage.Format(PortText.KeptTurnFile, arguments: ["turn.asg"]));
    }

    [Fact]
    public void TwoTranslationsForOnePlaceInOneFileGiveOneLineInTheLog()
    {
        using Folders folders = new();
        const string labeled = "#: ResStr AoW/TForm/One\nmsgctxt \"button\"\nmsgid \"One\"\nmsgstr \"first\"\n\n"
            + "#: ResStr AoW/TForm/One\nmsgctxt \"window\"\nmsgid \"One\"\nmsgstr \"second\"\n\n";
        folders.Write("user/Text/zz/a.po", labeled, Entry("One", translation: "elsewhere", place: "AoW/TForm/Two"),
            "msgid \"Two\"\nmsgstr \"2\"\n\nmsgid \"Two\"\nmsgstr \"II\"\n\n",
            Entry("Three", translation: "3"), Entry("Three", translation: "3"), Entry("Four", translation: ""), Entry("Four", translation: "4"));
        folders.Write("user/Text/zz/b.po", Entry("Three", translation: "three corrected"));
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: TestTag);

        Assert.Equal("second", Text("ResStr", text: "One"));
        Assert.Equal("elsewhere", Form("One", form: "TForm", component: "Two"));
        Assert.Equal("II", Text("ResStr", text: "Two"));
        Assert.Equal("three corrected", Text("ResStr", text: "Three"));
        string file = folders.HostPath("user/Text/zz/a.po");
        Assert.Equal(
            [
                $"The language file {file} has two translations for ResStr in line 3 and line 8, and the one in line 8 counts: One",
                $"The language file {file} has two translations for every place in line 15 and line 18, and the one in line 18 counts: Two",
            ],
            actual: folders.Lines(LogLevel.Warning));
        Assert.Empty(LocalizationRuntime.TakeFaults());
    }

    [Theory]
    [InlineData("zz", "fr", true)]
    [InlineData("pt-BR", "pt_PT", true)]
    [InlineData("pt-BR", "pt_br", false)]
    [InlineData("pt_BR", "pt-BR", false)]
    [InlineData("pt-BR", "pt", false)]
    [InlineData("de", "de_DE", false)]
    [InlineData("sr", "sr@latin", false)]
    [InlineData("zz", "", false)]
    public void FileOfAnotherLanguageIsNamedAndStillServes(string tag, string header, bool isNamed)
    {
        using Folders folders = new();
        folders.Write($"user/Text/{tag}/a.po", $"msgid \"\"\nmsgstr \"\"\n\"Language: {header}\\n\"\n\n", Entry("One", translation: "uno"));
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: tag);
        List<string> shown = [];
        LegacyApplication.MessageHandler = shown.Add;

        Assert.Equal("uno", Text("ResStr", text: "One"));
        MainForm.ShowPendingMessages();
        Assert.Equal(isNamed
            ? [$"The language file {Path.Combine("Text", tag, "a.po")} is in the folder of the language {tag}, but it says that it is for the language {header}. The game uses it."]
            : [], shown);
        Assert.Equal(isNamed
            ? [$"The language file {folders.HostPath($"user/Text/{tag}/a.po")} is in the folder of the language {tag}, but its header names the language {header}. The game uses the file."]
            : [], folders.Lines(LogLevel.Warning));
    }

    /// <summary>The folder of one language, or the folder of all languages, of the player or of the game.</summary>
    [Theory]
    [InlineData("user/Text/nl", "user/Text/nl")]
    [InlineData("user/Text", "user/Text/nl")]
    [InlineData("game/Text/nl", "game/Text/nl")]
    [InlineData("game/Text", "game/Text/nl")]
    public void FolderThatTheGameIsNotAllowedToReadGivesOneLineAndTheGameGoesOn(string refused, string language)
    {
        using Folders folders = new();
        folders.Write($"{language}/a.po", Entry("One", translation: "een"));
        using (new RefusedPath(folders.HostPath(refused)))
        {
            folders.NewFileSystem();
            folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: "nl");
            string text = Text("ResStr", text: "One");
            IReadOnlyList<LanguageChoice> first = LanguageList.Read();
            IReadOnlyList<LanguageChoice> second = LanguageList.Read();
            if (!RefusedPath.IsEffective)
            {
                return;
            }

            Assert.Equal("One", text);
            Assert.Equal([new("en", Name: "English")], first);
            Assert.Equal(first, second);
            string line = Assert.Single(folders.Lines(LogLevel.Warning));
            Assert.StartsWith("A folder or a file cannot be read, and the game goes on without it. ", line, comparisonType: StringComparison.Ordinal);
            Assert.Contains($"'{folders.HostPath(refused)}'", line, comparisonType: StringComparison.Ordinal);
            Assert.Equal($"The game finds no readable files of the language Nederlands in the folder {Path.Combine("Text", "nl")}. The texts appear in English.", Assert.Single(LocalizationRuntime.TakeFaults()));
        }

        folders.NewFileSystem();
        Assert.Equal("een", Text("ResStr", text: "One"));
    }

    [Fact]
    public void FileThatTheGameIsNotAllowedToReadIsNamedInTheLogAndToThePlayerOfItsLanguage()
    {
        using Folders folders = new();
        folders.Write("user/Text/nl/a.po", Entry("One", translation: "een"));
        folders.Write("user/Text/nl/b.po", Entry("Two", translation: "twee"));
        string file = folders.HostPath("user/Text/nl/b.po");
        using RefusedPath refused = new(file);
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal([new("en", Name: "English"), new("nl", Name: "Nederlands")], LanguageList.Read());
        }

        folders.AddResourceDictionary();
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: "nl");
        Assert.Equal("een", Text("ResStr", text: "One"));
        if (!RefusedPath.IsEffective)
        {
            return;
        }

        Assert.Equal("Two", Text("ResStr", text: "Two"));
        Assert.StartsWith($"The language file {file} was not read. ", Assert.Single(folders.Lines(LogLevel.Warning)), comparisonType: StringComparison.Ordinal);
        Assert.Empty(folders.Lines(LogLevel.Error));
        Assert.Equal(
            $"The language file {Path.Combine("Text", "nl", "b.po")} cannot be read. Texts without another translation appear in English.",
            Assert.Single(LocalizationRuntime.TakeFaults()));
    }

    [Fact]
    public void SentenceAboutABrokenFileHasTheLanguageOfTheGameAndTheLogHasEnglish()
    {
        using Folders folders = new();
        folders.WriteRaw("user/Text/de/cut.po", content: "msgid \"One\"\n"u8);
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: "de");
        Assert.Equal("Beschreibung", PortMessage.Translate(PortText.Description));

        string sentence = Assert.Single(LocalizationRuntime.TakeFaults());
        Assert.StartsWith($"Die Sprachdatei {Path.Combine("Text", "de", "cut.po")} hat einen Fehler in Zeile 1 und wird nicht benutzt. ", sentence, comparisonType: StringComparison.Ordinal);
        Assert.StartsWith("The language file ", Assert.Single(folders.Lines(LogLevel.Warning)), comparisonType: StringComparison.Ordinal);
    }

    /// <summary>A few failures of the host have a message without a path, and each folder or file has its own line.</summary>
    [Fact]
    public void WarningNamesThePathWhenTheReasonDoesNot()
    {
        using Folders folders = new();
        folders.Write("user/Text/nl/a.po");
        folders.Write("user/Text/nl/b.po");
        LayeredFileSystem files = (LayeredFileSystem)RtlHost.Files;
        string[] paths = [folders.HostPath("user/Text/nl/a.po"), folders.HostPath("user/Text/nl/b.po")];
        for (int i = 0; i < 2; i++)
        {
            foreach (string path in paths)
            {
                files.NoteRefusal(path, error: new OverflowException("bare"));
            }
        }

        const string lead = "A folder or a file cannot be read, and the game goes on without it. ";
        Assert.Equal(paths.Select(path => $"{lead}{path}: bare"), folders.Lines(LogLevel.Warning));

        // The time of a file that is gone is no valid time, and the time of a file can be broken too.
        files.NoteRefusal(folders.HostPath("user/Text/nl/gone.po"), error: new ArgumentOutOfRangeException(paramName: null, message: "time"));
        Assert.Equal(2, folders.Lines(LogLevel.Warning).Count);
        files.NoteRefusal(paths[0], error: new ArgumentOutOfRangeException(paramName: null, message: "time"));
        Assert.Equal($"{lead}{paths[0]}: time", folders.Lines(LogLevel.Warning)[^1]);
    }

    /// <summary>Linux has two folders whose names differ only in the letter case. Windows and most disks of macOS do not.</summary>
    [UnixModeFact]
    public void OnLinuxTwoFoldersOfOneLanguageInTheGameFolderDoNotStopTheStart()
    {
        using Folders folders = new();
        folders.Write("game/Text/NL/a.po", Entry("One", translation: "een"));
        if (Directory.Exists(folders.HostPath("game/Text/nl")))
        {
            return;
        }

        folders.Write("game/Text/qq/a.po", Entry("One", translation: "uno"));
        // Each new file of the game makes a new file system, and only the last one sees both folders.
        folders.Write("game/Text/nl/a.po", Entry("One", translation: "twee"));
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: "nl");
        Assert.Equal("een", Text("ResStr", text: "One"));
        Assert.Equal(["en", "NL", "qq"], LanguageList.Read().Select(language => language.Tag));
        Assert.Equal(
            [$"Two names differ only in the letter case. The game uses {folders.HostPath("game/Text/NL")} and ignores {folders.HostPath("game/Text/nl")}."],
            actual: folders.Lines(LogLevel.Warning));
    }

    /// <summary>The folder of the player follows the same rule, and the log names both folders.</summary>
    [UnixModeFact]
    public void OnLinuxTheFirstOfTwoFoldersOfThePlayerCountsAndTheLogNamesBoth()
    {
        using Folders folders = new();
        folders.Write("user/Text/NL/a.po", Entry("One", translation: "een"));
        if (Directory.Exists(folders.HostPath("user/Text/nl")))
        {
            return;
        }

        folders.Write("user/Text/nl/a.po", Entry("One", translation: "twee"));
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: "nl");
        Assert.Equal(["en", "NL"], LanguageList.Read().Select(language => language.Tag));
        Assert.Equal(["en", "NL"], LanguageList.Read().Select(language => language.Tag));
        Assert.Equal("een", Text("ResStr", text: "One"));
        Assert.Equal(
            [$"Two names differ only in the letter case. The game uses {folders.HostPath("user/Text/NL")} and ignores {folders.HostPath("user/Text/nl")}."],
            actual: folders.Lines(LogLevel.Warning));
    }

    /// <summary>The player removed the folder of the language that the settings name.</summary>
    [Theory]
    [InlineData("jbo", "jbobau", true)]
    [InlineData("nl", "Nederlands", true)]
    [InlineData("sr-Latn", "sr-Latn", true)]
    [InlineData("qq-AA", "", false)]
    [InlineData("de-AT", "", false)]
    [InlineData("en-GB", "", false)]
    [InlineData("de", "", false)]
    [InlineData("en", "", false)]
    public void LanguageOfTheSettingsWithoutFilesIsToldAtTheStart(string tag, string name, bool isTold)
    {
        using Folders folders = new();
        folders.Write("user/Text/qq/a.po", Entry("One", translation: "uno"));
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: tag);
        List<string> shown = [];
        LegacyApplication.MessageHandler = shown.Add;
        _ = Text("ResStr", text: "One");
        MainForm.ShowPendingMessages();
        MainForm.ShowPendingMessages();
        Assert.Equal(isTold ? [$"The game finds no readable files of the language {name} in the folder {Path.Combine("Text", tag)}. The texts appear in English."] : [], shown);
    }

    /// <summary>A translator of a new language translates the sentences about the files too. An entry with a wrong value shows English.</summary>
    [Theory]
    [InlineData("la'o gy. %0:s .gy. srera fi'o stuzi %1:s", true)]
    [InlineData("srera %1:d", false)]
    public void SentenceAboutABrokenFileComesFromTheFilesOfANewLanguage(string translation, bool isUsed)
    {
        using Folders folders = new();
        folders.Write("user/Text/jbo/1-port.po", Entry(PortText.LanguageFileBroken, translation: translation, place: "OpenAoW"));
        folders.WriteRaw("user/Text/jbo/2-cut.po", content: "msgid \"One\"\n"u8);
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: "jbo");
        Assert.Equal("One", Text("ResStr", text: "One"));
        string file = Path.Combine("Text", "jbo", "2-cut.po");
        Assert.Equal(isUsed
            ? $"la'o gy. {file} .gy. srera fi'o stuzi 1"
            : $"The language file {file} has an error in line 1 and is not used. Texts without another translation appear in English.",
            Assert.Single(LocalizationRuntime.TakeFaults()));
    }

    /// <summary>A translation program breaks a text into parts at any letter.</summary>
    [Theory]
    [InlineData("msgid \"\"\n\"Eng\"\n\"lish\"\n")]
    [InlineData("msgid \"\"\r\n\"English\"\r\n")]
    [InlineData("msgid \"English\"\n\"\"\n")]
    [InlineData("msgid \"E\"\n  \"\"\n\t\"nglish\"\n")]
    public void PickerFindsTheNameOfALanguageInParts(string text)
    {
        using Folders folders = new();
        folders.Write("user/Text/qq/a.po", $"#: OpenAoW\n{text}msgstr \"Kvebana\"\n");
        Assert.Equal([new("en", Name: "English"), new("qq", Name: "Kvebana")], LanguageList.Read());
    }

    /// <summary>A folder can allow the list of its names and nothing more. Windows has no such folder.</summary>
    [UnixModeFact]
    public void OnLinuxAndMacOSAFolderThatShowsOnlyItsNamesGivesOneLineForEachFile()
    {
        using Folders folders = new();
        folders.Write("user/Text/nl/a.po", Entry("One", translation: "een"));
        using RefusedPath refused = new(folders.HostPath("user/Text/nl"), mode: UnixFileMode.UserRead);
        IReadOnlyList<LanguageChoice> languages = LanguageList.Read();
        Assert.Equal([new("en", Name: "English")], languages);
        Assert.Contains(folders.HostPath("user/Text/nl/a.po"), Assert.Single(folders.Lines(LogLevel.Warning)), comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyTextFolderChangesNothing()
    {
        using Folders folders = new();
        _ = Directory.CreateDirectory(folders.HostPath("user/Text"));
        Assert.Equal([new("en", Name: "English")], LanguageList.Read());
        Assert.Equal("One", Text("ResStr", text: "One"));
        Assert.False(LocalizationRuntime.HasLanguageFolder);
        Assert.Empty(LocalizationRuntime.TakeFaults());

        _ = Directory.CreateDirectory(folders.HostPath("user/Text/nl"));
        Assert.Equal([new("en", Name: "English")], LanguageList.Read());
    }

    [Theory]
    [InlineData("One", "nl", "Nederlands")]
    [InlineData("One", "NL", "Nederlands")]
    [InlineData("One", "pt-BR", "Portugu\u00EAs (pt-BR)")]
    [InlineData("One", "de_AT", "Deutsch (de_AT)")]
    [InlineData("One", "qq", "qq")]
    [InlineData("English", "jbo", "jbobau")]
    [InlineData("English", "nl", "jbobau")]
    public void FileNamesItsLanguageAndElseTheGameKnowsTheNameOrShowsTheTag(string text, string tag, string name)
    {
        using Folders folders = new();
        folders.Write($"user/Text/{tag}/a.po", Entry(text, translation: "jbobau", place: "OpenAoW"));
        Assert.Equal([new("en", Name: "English"), new(tag, Name: name)], LanguageList.Read());
    }

    /// <summary>A translation program can drop the header line of a file with codes. The player gets a sentence and not a silent English game.</summary>
    [Fact]
    public void PublishedFileWithoutItsHeaderLineIsNamedAtTheStart()
    {
        using Folders folders = new();
        folders.Write("user/Text/zz/1-a.po", $"msgid \"\"\nmsgstr \"\"\n\"Language: zz\\n\"\n\n", Entry(TextCode.Of("One"), translation: "uno"));
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: "zz");
        Assert.Equal("One", Text("ResStr", text: "One"));
        Assert.Equal($"The language file {Path.Combine("Text", "zz", "1-a.po")} has an error in line 1 and is not used. Texts without another translation appear in English.", Assert.Single(LocalizationRuntime.TakeFaults()));
        Assert.Contains("X-OpenAoW-Form: public", Assert.Single(folders.Lines(LogLevel.Warning)), comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void PickerFindsTheNameOfALanguageInAPublishedFile()
    {
        using Folders folders = new();
        folders.AddTestLanguage();
        IReadOnlyList<LanguageChoice> working = LanguageList.Read();
        folders.PublishTestLanguage();
        Assert.Equal([new("en", Name: "English"), new(TestTag, Name: "Zuzuri")], working);
        Assert.Equal(working, LanguageList.Read());
    }

    [Theory]
    [InlineData("msgid \"One\"\nmsgstr \"two\" three\n", 2)]
    [InlineData("msgid \"One\"\nmsgstr \"never closed\n", 2)]
    [InlineData("msgid \"One\"\nmsgstr \"\\q\"\n", 2)]
    [InlineData("no PO file at all\n", 1)]
    public void BrokenFileGivesOneSentenceWithItsLineAndTheOtherFilesServe(string content, int line)
    {
        using Folders folders = new();
        folders.AddResourceDictionary();
        folders.Write("user/Text/zz/1-good.po", Entry("One", translation: "uno"));
        folders.WriteRaw("user/Text/zz/2-broken.po", content: Encoding.UTF8.GetBytes(content));
        folders.Write("user/Text/zz/3-good.po", Entry("Two", translation: "duo"));
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: TestTag);
        List<string> shown = [];
        LegacyApplication.MessageHandler = shown.Add;

        Assert.Equal("uno", Text("ResStr", text: "One"));
        Assert.Equal("duo", Text("ResStr", text: "Two"));
        MainForm.ShowPendingMessages();
        MainForm.ShowPendingMessages();

        string message = Assert.Single(shown);
        Assert.Equal($"The language file {Path.Combine("Text", "zz", "2-broken.po")} has an error in line {line} and is not used. Texts without another translation appear in English.", message);
        // The picker reads the file again and adds no line.
        _ = LanguageList.Read();
        _ = LanguageList.Read();
        Assert.StartsWith($"The language file {folders.HostPath("user/Text/zz/2-broken.po")} has an error in line {line} and is not used. ", Assert.Single(folders.Lines(LogLevel.Warning)), comparisonType: StringComparison.Ordinal);
        Assert.Empty(folders.Lines(LogLevel.Error));
    }

    [Fact]
    public void FileInAnotherEncodingNamesItsLineAndAnEmptyFileIsNoError()
    {
        using Folders folders = new();
        folders.WriteRaw("user/Text/zz/1-latin.po", content: [.. Encoding.UTF8.GetBytes(Entry("One", translation: "uno")), .. "msgid \"Two\"\nmsgstr \"d\xFCo\"\n"u8[..^5], 0xFC, .. "\"\n"u8]);
        folders.WriteRaw("user/Text/zz/2-empty.po", content: []);
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: TestTag);

        Assert.Equal("One", Text("ResStr", text: "One"));
        string fault = Assert.Single(LocalizationRuntime.TakeFaults());
        Assert.Contains("1-latin.po has an error in line 6 and is not used. Texts", fault, comparisonType: StringComparison.Ordinal);
        Assert.EndsWith("1-latin.po has an error in line 6 and is not used. The line is not UTF-8.", Assert.Single(folders.Lines(LogLevel.Warning)), comparisonType: StringComparison.Ordinal);
        Assert.Contains(folders.Lines(LogLevel.Information), text => text.Contains("2-empty.po (0 texts)", comparisonType: StringComparison.Ordinal));
    }

    [Fact]
    public void CharacterWithoutAGlyphIsAQuestionMarkAndOneLineInTheLog()
    {
        using Folders folders = new();
        // A letter with a separate accent, a letter of another script, a picture sign of two units, and the letter again.
        folders.Write("user/Text/zz/a.po", Entry("One", translation: "e\u0301 \u0416 \U0001F409 \u0416"), Entry("Two", translation: "\u201Eokay\u201C \u20AC"));
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: TestTag);

        Assert.Equal("\u00E9 ? ? ?", Text("ResStr", text: "One"));
        Assert.Equal("\u201Eokay\u201C \u20AC", Text("ResStr", text: "Two"));
        string warning = Assert.Single(folders.Lines(LogLevel.Warning));
        Assert.EndsWith("\u0416 (U+0416), \U0001F409 (U+1F409).", warning, comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void MissingTextIsInTheLogOnceForEachPlace()
    {
        using Folders folders = new();
        folders.AddTestLanguage();
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: TestTag);
        for (int i = 0; i < 3; i++)
        {
            _ = Text("ResStr", text: "Sky<eol>Sea");
            _ = Text("Release", text: "Sky<eol>Sea");
            _ = Text("ResStr", text: "Undead");
        }

        Assert.Equal(["The language zz has no text for ResStr: Sky\\nSea", "The language zz has no text for Release: Sky\\nSea"],
            actual: folders.Lines(LogLevel.Debug).Where(text => text.Contains("has no text for", comparisonType: StringComparison.Ordinal)));
    }

    [Fact]
    public void TagOfTheSettingsWinsOverTheNumber()
    {
        using Folders folders = new();
        foreach ((int languageNumber, string tag) in new[] { (0, "en"), (1, "en"), (2, "de"), (3, "fr"), (4, "es"), (5, "it"), (9, "en") })
        {
            folders.Settings.Write(LocalizationRuntime.LanguageKey, value: languageNumber);
            Assert.Equal(tag, LocalizationRuntime.ReadTag(folders.Settings));
            Assert.Equal(tag, new GameSettings().ReadLanguageTag());
        }

        foreach ((string tag, GameSettings.Language language, int column) in new[]
        {
            ("de", GameSettings.Language.German, 2), ("fr-CA", GameSettings.Language.French, 3), ("es_MX", GameSettings.Language.Spanish, 5),
            ("IT", GameSettings.Language.Italian, 4), ("zz", GameSettings.Language.English, 1), ("en", GameSettings.Language.English, 1),
        })
        {
            folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: tag);
            Assert.Equal(tag, LocalizationRuntime.RunningTag);
            Assert.Equal(language, new GameSettings().ReadLanguage());
            Assert.Equal(column, LocalizationRuntime.ReadLanguage(folders.Settings));
        }

        // A name that leads out of the folder of the languages is no tag.
        foreach (string noTag in new[] { "", "..", "..\\saves", "a/b", "-de", "de-", "c:" })
        {
            folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: noTag);
            folders.Settings.Write(LocalizationRuntime.LanguageKey, value: 3);
            Assert.Equal("fr", LocalizationRuntime.RunningTag);
        }
    }

    [Fact]
    public void RunningGameKeepsItsLanguageAndTheNextStartHasTheNewOne()
    {
        using Folders folders = new();
        folders.AddTestLanguage();
        folders.Settings.Write(LocalizationRuntime.LanguageKey, value: (int)GameSettings.Language.German);
        Assert.Equal("Beschreibung", PortMessage.Translate(PortText.Description));

        GameSettings settings = new();
        settings.WriteLanguageTag(TestTag);
        Assert.Equal(TestTag, settings.ReadLanguageTag());
        Assert.Equal(GameSettings.Language.English, settings.ReadLanguage());
        Assert.Equal(1, folders.Settings.Read(LocalizationRuntime.LanguageKey));
        Assert.Equal("de", LocalizationRuntime.RunningTag);
        Assert.Equal(2, LocalizationRuntime.RunningColumn);
        Assert.Equal("Beschreibung", PortMessage.Translate(PortText.Description));

        settings.WriteLanguageTag("fr");
        Assert.Equal("de", LocalizationRuntime.RunningTag);
        Assert.Equal((int)GameSettings.Language.French, folders.Settings.Read(LocalizationRuntime.LanguageKey));

        settings.WriteLanguageTag(TestTag);
        MemorySettingsStore next = new();
        next.Write(LocalizationRuntime.LanguageTagKey, value: settings.ReadLanguageTag());
        RtlHost.Settings = next;
        Assert.Equal(TestTag, LocalizationRuntime.RunningTag);
        Assert.Equal("Zungo", PortMessage.Translate(PortText.Language));
    }

    [Fact]
    public void ListOffersTheInstalledLanguagesByTheirOwnNames()
    {
        using Folders folders = new();
        Assert.Equal([new("en", Name: "English")], LanguageList.Read());

        folders.AddTestLanguage();
        folders.Write("game/Text/nn/a.po", Entry("One", translation: "ein"));
        folders.Write("game/Text/pt-BR/a.po", Entry("English", translation: "Portugu\u00EAs", place: "OpenAoW"));
        folders.WriteRaw("user/Text/qq/a.po", content: "msgid \"English\" and a broken line"u8);
        folders.WriteRaw("user/Text/empty/readme.txt", content: []);
        Assert.Equal([new("en", Name: "English"), new("nn", Name: "Norsk nynorsk"), new("pt-BR", Name: "Portugu\u00EAs"), new("qq", Name: "qq"), new("zz", Name: "Zuzuri")],
            actual: LanguageList.Read());

        folders.WriteRaw("game/Dict/ResStr.mld", content: []);
        folders.Write("user/Text/de/a.po", Entry("One", translation: "eins"));
        Assert.Equal(["English", "Deutsch", "Fran\u00E7ais", "Italiano", "Espa\u00F1ol", "Norsk nynorsk", "Portugu\u00EAs", "qq", "Zuzuri"],
            actual: LanguageList.Read().Select(language => language.Name));
        // The list names no broken file. The game does that when it starts in the language.
        Assert.Empty(LocalizationRuntime.TakeFaults());
    }

    [Fact]
    public void TwoUnitsWithOneNameHaveTwoTranslationsAndThePlainEntryServesTheOthers()
    {
        using Folders folders = new();
        folders.AddTestLanguage();
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: TestTag);
        GameEngine engine = EngineFixture.Engine;
        UnitResourceList resources = new(null) { Holder = engine };
        try
        {
            UnitResource[] units = [new(resources), new(resources), new(resources)];
            foreach (UnitResource unit in units)
            {
                typeof(UnitResource).GetProperty(nameof(UnitResource.Name))!.SetValue(unit, value: "Guard");
            }

            // No Release.mld is installed here, and the files of the language need none.
            engine.TranslateEngineObjectFromFile(resources, fileName: @"Dict\Release.mld");

            Assert.Equal(["Garado arako", "Garado pirisu", "Garado"], actual: units.Select(unit => unit.Name));
        }
        finally
        {
            resources.Dispose();
        }
    }

    [Fact]
    public void WalkWithoutADictionaryAndWithoutAFolderChangesNothing()
    {
        using Folders folders = new();
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: TestTag);
        Assert.False(LocalizationRuntime.HasLanguageFolder);
        folders.AddTestLanguage();
        Assert.False(LocalizationRuntime.HasLanguageFolder);
        folders.NewFileSystem();
        Assert.True(LocalizationRuntime.HasLanguageFolder);
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: "zz-XX");
        Assert.True(LocalizationRuntime.HasLanguageFolder);
        folders.Settings.Write(LocalizationRuntime.LanguageTagKey, value: "de");
        Assert.False(LocalizationRuntime.HasLanguageFolder);
    }

    private sealed class UnixModeFactAttribute : FactAttribute
    {
        public UnixModeFactAttribute() => Skip = OperatingSystem.IsWindows() || !RefusedPath.IsEffective ? "Windows has no such folder, and a privileged process ignores the mode." : null;
    }

    private static string Text(string domain, string text)
    {
        using IvBinaryDictionary dictionary = IvBinaryDictionary.OpenFile($@"Dict\{domain}.mld", language: LocalizationRuntime.RunningColumn);
        return dictionary.Translate(text);
    }

    private static string Form(string text, string form, string component)
    {
        using IvBinaryDictionary dictionary = IvBinaryDictionary.OpenFile(@"Dict\AoW.mld", language: LocalizationRuntime.RunningColumn);
        return dictionary.TranslateContext(text, form: form, component: component);
    }

    private static string Entry(string text, string translation, string place = "ResStr") => $"#: {place}\nmsgid \"{text}\"\nmsgstr \"{translation}\"\n\n";

    // A game folder and a folder of the player on the disk, and everything of the process that the tests change.
    private sealed class Folders : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("openaow-p536c-");
        private readonly IFileSystem _files = RtlHost.Files;
        private readonly ISettingsStore? _settings = RtlHost.Settings;
        private readonly ILoggerFactory _loggerFactory = RtlHost.GlobalLoggerFactory;
        private readonly string _startupDirectory = LocalizationRuntime.StartupDirectory;
        private readonly Action<string> _messageHandler = LegacyApplication.MessageHandler;
        private readonly CollectingLoggerFactory _log = new();

        public Folders()
        {
            _ = Directory.CreateDirectory(Path.Combine(_root.FullName, "game"));
            _ = Directory.CreateDirectory(Path.Combine(_root.FullName, "user"));
            RtlHost.GlobalLoggerFactory = _log;
            RtlHost.Settings = Settings;
            LocalizationRuntime.StartupDirectory = "";
            NewFileSystem();
            _ = LocalizationRuntime.TakeFaults();
        }

        public MemorySettingsStore Settings { get; } = new();

        public void NewFileSystem()
            => RtlHost.Files = new LayeredFileSystem(Path.Combine(_root.FullName, "game"), userDirectory: Path.Combine(_root.FullName, "user"));

        public string HostPath(string path) => Path.Combine([_root.FullName, .. path.Split('/')]);

        public void Write(string path, params string[] entries) => WriteRaw(path, content: Encoding.UTF8.GetBytes(string.Concat(entries)));

        public void WriteRaw(string path, ReadOnlySpan<byte> content)
        {
            string file = HostPath(path);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, bytes: content);
            // The file system reads the folders of an installed game once.
            if (path.StartsWith("game/", comparisonType: StringComparison.Ordinal))
            {
                NewFileSystem();
            }
        }

        public void AddTestLanguage()
        {
            string source = Path.Combine(TestData.Directory ?? throw new DirectoryNotFoundException(TestData.MissingRootMessage), "language", TestTag);
            foreach (string name in s_testFiles)
            {
                WriteRaw($"user/Text/{TestTag}/{name}", content: File.ReadAllBytes(Path.Combine(source, name)));
            }
        }

        public void PublishTestLanguage()
        {
            string folder = HostPath($"user/Text/{TestTag}");
            foreach (LanguageFile file in PublicForm.From(LanguageFolder.Read(folder), warnings: []).Files)
            {
                File.WriteAllBytes(Path.Combine(folder, file.Name), bytes: file.Document.ToBytes());
            }
        }

        // A game without this dictionary is damaged, and the opening of it writes an error. With it the picker has four more languages.
        public void AddResourceDictionary()
        {
            using MemoryStream stream = new();
            using BinaryWriter writer = new(stream);
            RelationBandTests.WriteDictionary(writer, source: "No test asks for this text", translated: "");
            WriteRaw("user/Dict/ResStr.mld", content: stream.ToArray());
        }

        public IReadOnlyList<string> Lines(LogLevel level) => [.. _log.Entries.Where(entry => entry.Level == level).Select(entry => entry.Text)];

        public void Dispose()
        {
            RtlHost.Files = _files;
            RtlHost.Settings = _settings;
            RtlHost.GlobalLoggerFactory = _loggerFactory;
            LocalizationRuntime.StartupDirectory = _startupDirectory;
            LegacyApplication.MessageHandler = _messageHandler;
            _ = LocalizationRuntime.TakeFaults();
            _root.Delete(recursive: true);
        }
    }

    private sealed class CollectingLoggerFactory : ILoggerFactory
    {
        public ConcurrentQueue<(LogLevel Level, string Text)> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => new Collector(Entries);

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public void Dispose()
        {
        }

        private sealed class Collector(ConcurrentQueue<(LogLevel Level, string Text)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => entries.Enqueue((logLevel, formatter(state, exception)));
        }
    }
}
