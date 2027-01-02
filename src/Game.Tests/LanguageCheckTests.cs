using System.Text;
using Aow.Formats.Texts;
using Aow.ModTool;
using Aow.ModTool.Texts;
using Aow.Rtl.Localize;
using Xunit.Abstractions;
using static Aow.ModTool.Texts.LanguageCheck;

namespace Aow.Game.Tests;

/// <summary>The check of language files and the test language (docs/specs/texts.md section 11). The texts are invented, except in the tests with the installed game.</summary>
public sealed class LanguageCheckTests(ITestOutputHelper output)
{
    private const string Good = """
        msgid ""
        msgstr ""
        "Language: zz\n"

        #: AoW/TOne/A
        msgid "&Shut"
        msgstr "&Zolu"

        #: ResStr
        msgid "Take %s and %d."
        msgstr "%1:d ta %0:s."

        #: ResStr
        #, fuzzy
        msgid "Not %s yet"
        msgstr "Nu"

        #: ResStr
        msgid "Empty %s"
        msgstr ""

        #~ msgid "Gone %s"
        #~ msgstr "Nulo"
        """;

    [Theory]
    [InlineData("Take %s and %d.", "%1:d ta %0:s.", true)]
    [InlineData("Take %s and %d.", "%s ta %d, %0:s.", true)]
    [InlineData("Take %0:s.", "0%:s ta.", false)]
    [InlineData("Take %s and %d.", "%d ta %s.", false)]
    [InlineData("Take %s and %d.", "%s ta.", false)]
    [InlineData("Take %s.", "%s ta %s.", false)]
    [InlineData("Take %s.", "Ta.", false)]
    [InlineData("Take %s.", "Ta % s.", false)]
    [InlineData("Take %-5.2d.", "Ta %d.", true)]
    [InlineData("Half is 50%.", "Hafo ta 50%.", true)]
    [InlineData("Half is 50%%, %s.", "%s 50%% ta.", true)]
    [InlineData("Half.", "Hafo %s.", false)]
    public void ValuesOfATranslationAreThoseOfTheText(string text, string translation, bool isSame)
        => Assert.Equal(isSame, actual: TextValues.AreSame(text, translation));

    [Fact]
    public void FilesWithoutAMistakeAndTheirCounts()
    {
        (int exitCode, string text) = Check(("1-good.po", Good));
        Assert.Equal(Program.Success, exitCode);
        Assert.Equal("1-good.po: 2 translated, 1 to check, 1 without a translation, 1 old.\nNo mistakes.\n", text.ReplaceLineEndings("\n"));
    }

    /// <summary>Each kind of mistake that the files alone show, with its file and its line.</summary>
    [Fact]
    public void FilesShowEachKindOfMistake()
    {
        using Folder folder = new(
            ("1-good.po", Good),
            ("2-broken.po", "msgid \"One\"\nmsgstr \"uno\" two\n"),
            ("3-lost.po", $"msgid \"{TextCode.Of("One")}\"\nmsgstr \"uno\"\n"),
            ("4-mixed.po", $"msgid \"\"\nmsgstr \"\"\n\"Language: yy\\n\"\n\nmsgid \"{TextCode.Of("One")}\"\nmsgstr \"uno\"\n\nmsgid \"Two\"\nmsgstr \"du\"\n"),
            ("5-texts.po", """
                #: AoW/TOne/A ResStr
                msgid "&Shut"
                msgstr "Zolu"

                #: ResStr
                msgid "&Shut"
                msgstr "Z&olo"

                #: ResStr
                msgid "Take %s"
                msgstr "Ta %d \u0142"
                """.Replace("\\u0142", newValue: "\u0142")),
            ("6-public.po", $"msgid \"\"\nmsgstr \"\"\n\"X-OpenAoW-Form: public\\n\"\n\n#: ResStr\nmsgid \"Two\"\nmsgstr \"du\"\n\n#. de: eins\nmsgid \"{TextCode.Of("One")}\"\nmsgstr \"{TextCode.Of("One")}\"\n"));
        IReadOnlyDictionary<Mistake, List<string>> mistakes = Files(folder.Path).Mistakes;
        Assert.Equal(["2-broken.po, line 2", "3-lost.po, line 1"], actual: mistakes[Mistake.BrokenFile].Select(line => line.Split(": ")[0]));
        Assert.Equal<string>(["4-mixed.po, line 5"], actual: mistakes[Mistake.CodesWithoutHeader]);
        Assert.Equal<string>(["4-mixed.po: the header names yy, and the first file names zz."], actual: mistakes[Mistake.OtherLanguage]);
        Assert.Equal<string>(["5-texts.po, line 2 and line 6: ResStr"], actual: mistakes[Mistake.TwoTranslations]);
        Assert.Equal<string>(["6-public.po, line 10"], actual: mistakes[Mistake.CodeAsTranslation]);
        Assert.Equal<string>(["5-texts.po, line 10: Take %s -> Ta %d \u0142"], actual: mistakes[Mistake.Values]);
        Assert.Equal<string>(["5-texts.po, line 2: &Shut -> Zolu"], actual: mistakes[Mistake.ShortcutLetter]);
        Assert.Equal<string>(["5-texts.po: \u0142 (U+0142), 1 times"], actual: mistakes[Mistake.Characters]);
        Assert.Equal<string>(["6-public.po, line 6: ResStr", "6-public.po, line 10: not named"], actual: mistakes[Mistake.EnglishInPublishedFile]);
        Assert.Equal(9, mistakes.Count);

        StringWriter text = new();
        Assert.Equal(Program.Mistakes, actual: Program.Run(["text", "check", folder.Path], output: text, errors: TextWriter.Null));
        Assert.Contains("11 mistakes.", actualString: text.ToString());
    }

    /// <summary>An ampersand is a shortcut letter at a control only. What a good translation can have is no mistake.</summary>
    [Fact]
    public void LinesToLookAtAreNoMistakes()
    {
        using Folder folder = new(("1.po", """
            #: Campaign
            msgid "The house of Oak &Ash stands."
            msgstr "Zo domo Kerko kaj Frakseno staras."

            #: AoW
            msgid "&Shut"
            msgstr "Zolu"

            #: ResStr
            msgid "%0:s is full. Empty %0:s."
            msgstr "%0:s ta plena."

            #: Campaign
            msgid "One.\n\nTwo.\nThree."
            msgstr "Unu. Du. Tri."

            #: Campaign
            msgid "One.\nTwo."
            msgstr "Unu. Du."
            """));
        LanguageCheck check = Files(folder.Path);
        Assert.Equal<string>(["1.po, line 10: %0:s is full. Empty %0:s. -> %0:s ta plena."], actual: check.Mistakes[Mistake.FewerValues]);
        Assert.Equal<string>(["1.po, line 14: One.\\n\\nTwo.\\nThree. -> Unu. Du. Tri."], actual: check.Mistakes[Mistake.ParagraphBreaks]);
        Assert.Equal(2, check.Mistakes.Count);

        StringWriter text = new();
        Assert.Equal(Program.Success, actual: Program.Run(["text", "check", folder.Path], output: text, errors: TextWriter.Null));
        Assert.Contains("No mistakes. 2 lines to look at.", actualString: text.ToString());
    }

    /// <summary>Each line of a list is a text of its own, so a break in the translation gives the list one line more.</summary>
    [Fact]
    public void LineBreakInALineOfAFormIsAMistake()
    {
        using Folder folder = new(("1.po", "#: AoW/TOne/Menu\nmsgid \"Shut\"\nmsgstr \"Zo\\nlu\"\n"));
        Assert.Equal<string>(["1.po, line 2: Shut -> Zo\\nlu"], actual: Assert.Single(Files(folder.Path).Mistakes).Value);
        Assert.Equal(Program.Mistakes, actual: Program.Run(["text", "check", folder.Path], output: TextWriter.Null, errors: TextWriter.Null));
    }

    /// <summary>The form for one thing has no number in many languages.</summary>
    [Fact]
    public void EachFormForSeveralNumbersIsChecked()
    {
        const string start = "msgid \"\"\nmsgstr \"\"\n\"Plural-Forms: nplurals=2; plural=(n != 1);\\n\"\n\n#: ResStr\nmsgid \"One ship\"\nmsgid_plural \"%d ships\"\n";
        using Folder good = new(("1.po", start + "msgstr[0] \"Unu navo\"\nmsgstr[1] \"%d navoj\"\n"));
        Assert.Empty(Files(good.Path).Mistakes);

        using Folder bad = new(("1.po", start + "msgstr[0] \"Unu navo \u0142\"\nmsgstr[1] \"%s navoj\"\n"));
        IReadOnlyDictionary<Mistake, List<string>> mistakes = Files(bad.Path).Mistakes;
        Assert.Equal<string>(["1.po, line 6: One ship -> %s navoj"], actual: mistakes[Mistake.Values]);
        Assert.Equal<string>(["1.po: \u0142 (U+0142), 1 times"], actual: mistakes[Mistake.Characters]);

        LanguageFolder export = new([new LanguageFile("1.po", document: Document(start + "msgstr[0] \"\"\nmsgstr[1] \"\"\n"))]);
        TestLanguage.Fill(export);
        PoDocument written = Document(export.Files[0].Document.ToString());
        Assert.Equal<string>(["[One ship xxx]", "[%d ships xx]"], actual: written.Entries[0].Translations);
        Assert.Equal("nplurals=2; plural=(n != 1);", LanguageHeader.Field(written, name: LanguageHeader.PluralForms));
    }

    /// <summary>What only the texts of a game show. Both forms of the files give the same answer.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GameShowsWhatTheFilesDoNotHaveAndWhatItDoesNotKnow(bool isPublished)
    {
        const string export = """
            #: AoW/TOne/A AoW/TTwo/A
            msgid "Shut"
            msgstr ""

            #: ResStr ResStr/Code.TakeText
            msgid "Take %s"
            msgstr ""

            #: ResStr
            msgid "Nobody did this"
            msgstr ""

            #: Release/units.A/Name
            msgid "Gnarl"
            msgstr ""
            """;
        const string language = """
            #: AoW/TOne/A AoW/TGone/A
            msgid "Shut"
            msgstr "Zolu"

            #: ResStr ResStr/Code.OldText
            msgid "Take %s"
            msgstr "Ta %d"

            #: Release
            msgid "Gnarl"
            msgstr "Norlo"

            #: Campaign
            msgid "Nobody knows this"
            msgstr "Nulo"
            """;
        LanguageFolder files = new([new LanguageFile("1.po", document: Document(language))]);
        using Folder folder = new([.. (isPublished ? PublicForm.From(files, warnings: []) : files).Files.Select(file => (file.Name, file.Document.ToString()))]);
        LanguageCheck check = ReadForGame(folder.Path);
        List<string> missing = [];
        check.CheckGame(new([new LanguageFile("1.po", document: Document(export))]), missing);
        Assert.Equal<string>(["ResStr: Nobody did this"], actual: missing);
        Assert.EndsWith("the game does not have this text. The places are Campaign.", Assert.Single(check.Mistakes[Mistake.UnknownText]), comparisonType: StringComparison.Ordinal);
        Assert.EndsWith("the game does not have the text at AoW/TGone/A.", Assert.Single(check.Mistakes[Mistake.UnknownPlace]), comparisonType: StringComparison.Ordinal);
        Assert.EndsWith("Take %s -> Ta %d", Assert.Single(check.Mistakes[Mistake.Values]), comparisonType: StringComparison.Ordinal);
        Assert.Equal(3, check.Mistakes.Count);
    }

    [Fact]
    public void FormsShowTextsThatAreTooLongAndCharactersWithoutAPicture()
    {
        using Folder folder = new(("1.po", Good));
        LanguageCheck check = ReadForGame(folder.Path);
        check.CheckForms(
            english: [Shown("AoW/TOne/A", text: "Shut", needed: 10), Shown("AoW/TOne/B", text: "Long already", needed: 30), Shown("AoW/TOne/C", text: "###", needed: 30), Shown("AoW/TOne/E", text: "\u00B7 Row", needed: 5, missing: "\u00B7")],
            translated: [Shown("AoW/TOne/A", text: "Zolulu", needed: 21), Shown("AoW/TOne/B", text: "Longa", needed: 40), Shown("AoW/TOne/C", text: "###", needed: 30), Shown("AoW/TOne/D", text: "Z\u00FF", needed: 5, missing: "\u00FF"), Shown("AoW/TOne/E", text: "\u00B7 Lino", needed: 5, missing: "\u00B7")]);
        Assert.Equal<string>(["AoW/TOne/A: the text needs 21 pixels, and the control has 20: Zolulu"], actual: check.Mistakes[Mistake.TooLong]);
        Assert.Equal<string>(["AoW/TOne/D: the font Small does not have \u00FF (U+00FF): Z\u00FF"], actual: check.Mistakes[Mistake.MissingGlyph]);

        static ShownText Shown(string place, string text, int needed, string missing = "")
            => new(place, Line: 1, text, Needed: needed, Room: 20, Unit: "pixels", Font: "Small", MissingCharacters: missing);
    }

    [Theory]
    [InlineData("Shut", "[Shut xx]")]
    [InlineData("&Take %s,\nand go to the islands.", "[&Take %s,\nand go to the islands. xxxxxx xx]")]
    public void TestLanguageMarksATextAndMakesItLonger(string text, string expected)
    {
        Assert.Equal(expected, TestLanguage.Translation(text));
        Assert.True(TextValues.AreSame(text, translation: expected));
    }

    /// <summary>
    /// The dictionaries of the original have 20 translations whose values are not those of the English text. The check finds
    /// each of them.
    /// </summary>
    [InstalledFact]
    public void CheckFindsTheBrokenValuesOfTheShippedTranslations()
    {
        string[] languages = ["de", "fr", "it", "es"];
        List<string> broken = [];
        foreach ((string domain, IReadOnlyList<MldEntry> rows) in InstalledGame.Dictionaries(InstalledSave.Root))
        {
            foreach (MldEntry row in rows)
            {
                for (int i = 0; i < languages.Length; i++)
                {
                    if (row.Translations[i + 1] is { Length: > 0 } translation && !TextValues.AreSame(row.Native, translation))
                    {
                        broken.Add($"{domain} {row.Index} {languages[i]}");
                    }
                }
            }
        }

        output.WriteLine(string.Join('\n', values: broken));
        Assert.Equal(20, broken.Count);
    }

    /// <summary>The game runs in the test language, and the check of its forms finds the texts that are longer than their control.</summary>
    [InstalledFact]
    public void TestLanguageReachesTheFormsOfTheGame()
    {
        IReadOnlyList<ShownText> english = [];
        WindowLayoutCheck.Boot(640, 480, body: (form, _) => english = ShownText.Of(form));
        LanguageFolder export = LanguageExport.From(GameTexts.Collect(InstalledGame.Dictionaries(InstalledSave.Root), asked: [], codeNames: CodeTexts.Read(), codeTexts: CodeTexts.Literals(), plurals: CodeTexts.Plurals()), tag: "");
        TestLanguage.Fill(export);
        using Folder folder = new([.. export.Files.Select(file => (file.Name, file.Document.ToString()))]);
        Assert.Empty(Files(folder.Path).Mistakes);

        IReadOnlyList<ShownText> translated = [];
        WindowLayoutCheck.Boot(640, 480, prepare: (userDirectory, settings) =>
        {
            export.Write(Path.Combine(userDirectory, "Text", TestLanguage.Tag));
            settings.Write(LocalizationRuntime.LanguageTagKey, value: TestLanguage.Tag);
        }, body: (form, _) => translated = ShownText.Of(form));
        int markedCount = translated.Count(text => text.Text.StartsWith('[') && text.Text.EndsWith(']'));
        LanguageCheck check = ReadForGame(folder.Path);
        check.CheckForms(english, translated);
        output.WriteLine($"{english.Count} and {translated.Count} texts, {markedCount} in brackets, {english.Count(text => text.IsTooLong)} too long in English");
        foreach ((Mistake kind, List<string> lines) in check.Mistakes)
        {
            output.WriteLine($"{kind} {lines.Count}\n{string.Join('\n', values: lines)}");
        }

        Assert.Equal(english.Count, translated.Count);
        Assert.True(markedCount > 400, userMessage: $"{markedCount} texts");
        Assert.NotEmpty(check.Mistakes[Mistake.TooLong]);
        Assert.DoesNotContain(Mistake.MissingGlyph, collection: check.Mistakes.Keys);
    }

    /// <summary>
    /// The repository holds no text of the original game. A language file in it has the texts of the port, or codes. The
    /// invented language of the tests is the one exception.
    /// </summary>
    [Fact]
    public void EveryLanguageFileOfTheRepositoryIsOneOfThePortOrHasCodes()
    {
        string root = TestData.RepositoryRoot ?? throw new DirectoryNotFoundException(TestData.MissingRootMessage);
        // A copy of the tree for a check can lack docs.
        string[] files = [.. new[] { "src", "docs", "testdata" }.Where(folder => Directory.Exists(Path.Combine(root, folder))).SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), searchPattern: "*.po", searchOption: SearchOption.AllDirectories))
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', newChar: '/')).Where(path => !path.Contains("/obj/", comparisonType: StringComparison.Ordinal) && !path.Contains("/bin/", comparisonType: StringComparison.Ordinal))];
        Assert.Contains("src/Game/Text/de/openaow.po", collection: files);
        Assert.DoesNotContain(files, filter: path => !path.EndsWith("/openaow.po", comparisonType: StringComparison.Ordinal) && !path.StartsWith("testdata/language/zz/", comparisonType: StringComparison.Ordinal)
            && !IsPublishedFile(File.ReadAllText(Path.Combine(root, path))));

        // The check of this test itself: the invented language fails in the one form and passes in the other.
        PoDocument working = Document(File.ReadAllText(Path.Combine(root, "testdata", "language", "zz", "1-screens.po")));
        Assert.False(IsPublishedFile(working.ToString()));
        Assert.True(IsPublishedFile(PublicForm.From(new([new LanguageFile("1.po", document: working)]), warnings: []).Files[0].Document.ToString()));

        static bool IsPublishedFile(string text) => Document(text).Entries.All(IsPublished);
    }

    /// <summary>The texts of the port are its own. Its files repair single texts of the code, and they take no text of the rules, the story or the maps.</summary>
    [InstalledFact]
    public void FilesOfThePortHaveNoTextOfTheRulesTheStoryOrTheMaps()
    {
        HashSet<string> rows = [.. InstalledGame.Dictionaries(InstalledSave.Root).Where(domain => domain.Key is not (GameTexts.Screens or GameTexts.Messages))
            .SelectMany(domain => domain.Value).Select(row => GameTexts.Lines(row.Native)).Where(text => text.Contains(' '))];
        Assert.NotEmpty(rows);
        Assert.Empty(new[] { "en", "de", "fr", "it", "es" }.SelectMany(tag => Text.EmbeddedTexts.Entries(tag)).Where(entry => rows.Contains(entry.Text)).Select(entry => entry.Line));
    }

    private static (int ExitCode, string Text) Check(params ReadOnlySpan<(string Name, string Text)> files)
    {
        using Folder folder = new(files);
        StringWriter text = new();
        return (Program.Run(["text", "check", folder.Path], output: text, errors: TextWriter.Null), text.ToString());
    }

    private static PoDocument Document(string text)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\n")));
        return PoFile.ReadComplete(stream, file: "1.po").Document!;
    }

    private sealed class Folder : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("openaow-check-");

        public Folder(params ReadOnlySpan<(string Name, string Text)> files)
        {
            foreach ((string name, string text) in files)
            {
                File.WriteAllText(System.IO.Path.Combine(Path, name), contents: text);
            }
        }

        public string Path => _directory.FullName;

        public void Dispose() => _directory.Delete(recursive: true);
    }
}
