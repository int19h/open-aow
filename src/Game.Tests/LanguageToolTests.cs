using System.Text;
using Aow.Formats;
using Aow.Formats.Texts;
using Aow.Game.Text;
using Aow.ModTool;
using Aow.ModTool.Texts;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>The tool for language files (docs/specs/texts.md section 11). All texts here are invented.</summary>
public sealed class LanguageToolTests
{
    private const string Export = """
        # Title
        msgid ""
        msgstr ""
        "Language: \n"
        "Content-Type: text/plain; charset=UTF-8\n"

        #. de: Schliessen
        #: AoW/TOne/Close AoW/TTwo/Close ResStr
        msgid "Shut the gate"
        msgstr ""

        #: AoW/TOne/Menu
        msgid "Leave for the harbour"
        msgstr ""

        #: AoW/TOne/Menu
        msgid "Look at the map"
        msgstr ""

        #: ResStr ResStr/GameText.Tale
        #, object-pascal-format
        msgid ""
        "First %s.\n"
        "Second line."
        msgstr ""

        """;

    private const string Old = """
        # Title
        # My own line about the file.
        msgid ""
        msgstr ""
        "Language: zz\n"
        "Content-Type: text/plain; charset=UTF-8\n"
        "Last-Translator: Somebody\n"

        # A word of the sea.
        #: AoW/TOne/Menu
        msgid "Leave for the sea"
        msgstr "Zula mar"

        # Warm.
        #: AoW/TOne/Close
        msgid "Shut the gate"
        msgstr "Zolu"

        #: ResStr
        msgctxt "the order"
        msgid "Shut the gate"
        msgstr "Zolibu"

        #: ResStr
        msgid ""
        "First %s.\n"
        "Second line."
        msgstr "Pirima %s.\nSeguna."

        #: ResStr
        msgid "Nobody needs this now"
        msgstr "Nulo"

        # The end.
        """;

    [Fact]
    public void MergeKeepsEveryTranslationAndEveryNote()
    {
        string merged = Merge(Old, Export);
        Assert.Equal(expected: """
            # Title
            # My own line about the file.
            msgid ""
            msgstr ""
            "Language: zz\n"
            "Content-Type: text/plain; charset=UTF-8\n"
            "Last-Translator: Somebody\n"

            # Warm.
            #. de: Schliessen
            #: AoW/TOne/Close AoW/TTwo/Close
            msgid "Shut the gate"
            msgstr "Zolu"

            #. de: Schliessen
            #: ResStr
            msgctxt "the order"
            msgid "Shut the gate"
            msgstr "Zolibu"

            # A word of the sea.
            #: AoW/TOne/Menu
            #, fuzzy
            #| msgid "Leave for the sea"
            msgid "Leave for the harbour"
            msgstr "Zula mar"

            #: AoW/TOne/Menu
            msgid "Look at the map"
            msgstr ""

            #: ResStr ResStr/GameText.Tale
            #, object-pascal-format
            msgid ""
            "First %s.\n"
            "Second line."
            msgstr ""
            "Pirima %s.\n"
            "Seguna."

            #: ResStr
            #~ msgid "Nobody needs this now"
            #~ msgstr "Nulo"

            # The end.

            """.ReplaceLineEndings("\n"), actual: merged);
    }

    [Fact]
    public void SecondMergeChangesNothing()
    {
        string merged = Merge(Old, Export);
        Assert.Equal(merged, actual: Merge(merged, Export));
    }

    [Fact]
    public void TextThatComesBackFindsItsOldEntry()
    {
        string without = Merge(Old, Export);
        string export = $"{Export.ReplaceLineEndings("\n")}\n#: ResStr\nmsgid \"Nobody needs this now\"\nmsgstr \"\"\n";
        PoEntry entry = Document(Merge(without, export)).Entries.Single(entry => entry.Text.Text == "Nobody needs this now");
        Assert.Equal("Nulo", entry.Text.Translation);
        Assert.False(entry.IsOld);
    }

    [Fact]
    public void TranslationOfAnotherPlaceIsToCheck()
    {
        PoEntry entry = Document(Merge(old: "#: ResStr\nmsgid \"Look at the map\"\nmsgstr \"Viro\"\n", Export)).Entries.Single(entry => entry.Text.Text == "Look at the map");
        Assert.Equal("Viro", entry.Text.Translation);
        Assert.True(entry.IsFuzzy);
    }

    [Fact]
    public void PublicFormHasNoEnglishTextAndComesBackByteForByte()
    {
        // The old entry and the earlier wording are texts that the export does not have, so they are left out here.
        string working = Merge(Old.Replace("Leave for the sea", newValue: "Leave for the harbour").Replace("Nobody needs this now", newValue: "Look at the map"), Export);
        LanguageFolder published = PublicForm.From(Folder(working), warnings: []);
        string text = published.Files[0].Document.ToString();
        foreach (string english in new[] { "Shut", "harbour", "First", "Look", "Schliessen", "pascal" })
        {
            Assert.DoesNotContain(english, actualString: text);
        }

        Assert.Contains($"msgid \"{TextCode.Of("Shut the gate")}\"", actualString: text);
        Assert.Contains("# Warm.", actualString: text);
        Assert.Contains("\"X-OpenAoW-Form: public\\n\"", actualString: text);
        Assert.Equal(working, actual: Merge(text, Export));
    }

    [Fact]
    public void EarlierWordingAndOldEntriesHaveCodesToo()
    {
        string text = PublicForm.From(Folder(Merge(Old, Export)), warnings: []).Files[0].Document.ToString();
        Assert.DoesNotContain("sea\"", actualString: text);
        Assert.DoesNotContain("Nobody", actualString: text);
        Assert.Contains($"#| msgid \"{TextCode.Of("Leave for the sea")}\"", actualString: text);
        Assert.Contains($"#~ msgid \"{TextCode.Of("Nobody needs this now")}\"", actualString: text);

        // Opening and publishing it again gives the same file.
        Assert.Equal(text, actual: PublicForm.From(Folder(Merge(text, Export)), warnings: []).Files[0].Document.ToString());
    }

    [Fact]
    public void PublishingWarnsAboutANoteThatQuotesTheGame()
    {
        List<string> warnings = [];
        _ = PublicForm.From(Folder("# Like \"Look at the map\".\n#: AoW/TOne/Menu\nmsgid \"Look at the map\"\nmsgstr \"Viro\"\n"), warnings);
        _ = PublicForm.From(Folder("# Like \"Look at the big map\".\n#: AoW/TOne/Menu\nmsgid \"Look at the big map\"\nmsgstr \"Viro\"\n"), warnings);
        Assert.Contains("AoW/TOne/Menu", actualString: Assert.Single(warnings));
        Assert.DoesNotContain("Look at", actualString: warnings[0]);
    }

    [Fact]
    public void GameAnswersTheSameFromBothForms()
    {
        string working = Merge(Old, Export);
        string text = PublicForm.From(Folder(working), warnings: []).Files[0].Document.ToString();
        PoFile published = Read(text);
        Assert.True(published.IsPublic);
        TextCatalog fromWorking = new(Read(working).Entries, tag: "zz");
        TextCatalog fromPublished = new(published.Entries, tag: "zz");
        foreach ((string english, TextPlace place, string expected) in new[]
        {
            ("Shut the gate", new TextPlace("AoW", Form: "TOne", Component: "Close"), "Zolu"),
            ("Shut the gate", new TextPlace("ResStr"), "Zolibu"),
            ("First %s.<eol>Second line.", new TextPlace("ResStr"), "Pirima %s.\nSeguna."),
            ("Leave for the harbour", new TextPlace("AoW", Form: "TOne", Component: "Menu"), "Leave for the harbour"),
        })
        {
            Assert.Equal(expected, actual: fromWorking.Translate(english, place));
            Assert.Equal(expected, actual: fromPublished.Translate(english, place));
        }
    }

    [Fact]
    public void ExportHasOneEntryForEachTranslationOfTheOriginal()
    {
        LanguageFolder export = LanguageExport.From(
        [
            new("Shut", References: ["AoW/TOne/A"], Official: ["Zu", "", "", ""]),
            new("Shut", References: ["AoW/TTwo/B"], Official: ["Zu", "", "", ""]),
            new("Shut", References: ["ResStr"], Official: ["Ab", "", "", ""]),
            new("Take %0:s", References: ["Release/units.X/Name"], Official: ["", "", "", ""]),
        ], tag: "zz");
        Assert.Equal<string>(["AoW/TOne/A", "AoW/TTwo/B"], actual: export.Files[0].Document.Entries.Single().Text.References);
        Assert.Equal<string>(["ResStr"], actual: export.Files[1].Document.Entries.Single().Text.References);
        Assert.Equal<string>(["object-pascal-format"], actual: export.Files[2].Document.Entries.Single().Text.Flags);
        Assert.Equal(" de: Zu", actual: export.Files[0].Document.Entries[0].TextNotes.Single());
        foreach (LanguageFile file in export.Files)
        {
            Assert.Equal(file.Document.ToString(), actual: Document(file.Document.ToString()).ToString());
        }
    }

    [Fact]
    public void SmallChangeOfATextWithoutAPlaceIsFollowed()
    {
        const string old = """
            msgid "The list has %d lines of text."
            msgstr "Lizo %d"

            # Short.
            #: CustMaps
            msgid "Ulan"
            msgstr "Ulano"
            """;
        const string export = """
            #: ResStr
            msgid "The list has %0:d lines of text."
            msgstr ""

            #: CustMaps
            msgid "Ulma"
            msgstr ""
            """;
        string merged = Merge(old, export);
        PoDocument document = Document(merged);
        Assert.Equal("Lizo %d", document.Entries[0].Text.Translation);
        Assert.Equal("The list has %d lines of text.", document.Entries[0].PreviousText);
        Assert.True(document.Entries[0].IsFuzzy);
        Assert.Equal("", document.Entries[1].Text.Translation);
        Assert.Equal(("Ulan", true), (document.Entries[2].Text.Text, document.Entries[2].IsOld));
        Assert.Equal(merged, actual: Merge(merged, export));
    }

    /// <summary>One text is not enough to tell two lines of a menu apart. The more similar line gets the translation.</summary>
    [Fact]
    public void ChangedLineOfAMenuGoesToTheLineThatIsMostLikeIt()
    {
        const string export = """
            #: AoW/TOne/Menu
            msgid "Choose a picture"
            msgstr ""

            #: AoW/TOne/Menu
            msgid "Leave for the islands"
            msgstr ""
            """;
        PoDocument document = Document(Merge(old: "#: AoW/TOne/Menu\nmsgid \"Leave for the sea\"\nmsgstr \"Zula mar\"\n", export));
        Assert.Equal(["", "Zula mar"], actual: document.Entries.Select(entry => entry.Text.Translation));
    }

    /// <summary>The translator confirms an entry by removing the mark. What the tool wrote above it goes at the next merge.</summary>
    [Fact]
    public void ConfirmedEntryStaysConfirmed()
    {
        string merged = Merge(Old, Export);
        string confirmed = merged.Replace("#, fuzzy\n#| msgid \"Leave for the sea\"\n", newValue: "");
        Assert.NotEqual(merged, confirmed);
        Assert.Equal(confirmed, actual: Merge(merged.Replace("#, fuzzy\n", newValue: ""), Export));
        Assert.Equal(confirmed, actual: Merge(confirmed, Export));
    }

    /// <summary>A later file corrects an earlier one. The one that lost keeps its translation as an old entry.</summary>
    [Fact]
    public void CorrectionInALaterFileWinsAndNothingIsLost()
    {
        LanguageFolder old = new(
        [
            new LanguageFile("1.po", document: Document("# First.\nmsgid \"\"\nmsgstr \"Language: zz\\n\"\n\n#: ResStr\nmsgid \"Shut the gate\"\nmsgstr \"Zolu\"\n")),
            new LanguageFile("9-own.po", document: Document("# My corrections.\nmsgid \"\"\nmsgstr \"Language: zz\\n\"\n\n#: ResStr\nmsgid \"Shut the gate\"\nmsgstr \"Zolano\"\n\n# Last words.\n")),
        ]);
        PoDocument merged = LanguageMerge.Merge(old, export: Folder(Export), counts: out _).Files.Single().Document;
        Assert.Equal("Zolano", merged.Entries[0].Text.Translation);
        PoEntry lost = Assert.Single(merged.Entries, entry => entry.IsOld);
        Assert.Equal("Zolu", lost.Text.Translation);
        Assert.Equal<string>([" First."], actual: merged.HeaderNotes);
        Assert.Equal<string>([" My corrections.", " Last words."], actual: merged.EndNotes);
        Assert.Equal(merged.ToString(), actual: Merge(merged.ToString(), Export));
    }

    [Fact]
    public void WriterAndReaderAgreeOnEveryPartOfAnEntry()
    {
        const string text = """
            # A note.
            #
            #. About the text.
            #: AoW/TOne/A AoW/TOne/B
            #, fuzzy, no-wrap
            #| msgctxt "before"
            #| msgid ""
            #| "One\n"
            #| "two"
            msgctxt "now"
            msgid "Tab\t, quote \" and \\ sign"
            msgstr "\r\n"

            #: ResStr
            msgid "%d ship"
            msgid_plural "%d ships"
            msgstr[0] "%d navo"
            msgstr[1] "%d navi"

            # Gone.
            #: ResStr
            #, fuzzy
            #~| msgid "Older"
            #~ msgctxt "label"
            #~ msgid ""
            #~ "Old\n"
            #~ "text"
            #~ msgstr "Vedo"

            #~ msgid "%d wolf"
            #~ msgid_plural "%d wolves"
            #~ msgstr[0] "%d lupo"

            # The last note.

            """;
        PoDocument document = Document(text);
        Assert.Equal(text.ReplaceLineEndings("\n"), actual: document.ToString());
        Assert.Equal("One\ntwo", document.Entries[0].PreviousText);
        Assert.Equal([false, false, true, true], actual: document.Entries.Select(entry => entry.IsOld));
        Assert.Equal("Older", document.Entries[2].PreviousText);

        // The game reads the same file and takes no note of the old entries.
        Assert.Equal(2, Read(text.ReplaceLineEndings("\n")).Entries.Length);
    }

    [Fact]
    public void BrokenNoteStopsTheToolWithItsLineAndNotTheGame()
    {
        const string text = "msgid \"One\"\nmsgstr \"uno\"\n\n# Note.\n#~ msgid \"Two\"\n#~ msgstr duo\n";
        Assert.Equal("uno", Read(text).Entries.Single().Translation);
        ConversionException error = Assert.Throws<ConversionException>(() => Document(text));
        Assert.Equal(6, error.Diagnostic.Span.Line);
    }

    /// <summary>A player adds an entry with its English text to a file with codes, and both serve. The later one wins.</summary>
    [Fact]
    public void EntryWithItsTextWorksInAPublishedFile()
    {
        string file = PublicForm.From(Folder(Merge(Old, Export)), warnings: []).Files[0].Document.ToString();
        file += "\n#: AoW/TOne/Menu\nmsgid \"Look at the map\"\nmsgstr \"Viro\"\n\n#: AoW/TOne/Close\nmsgid \"Shut the gate\"\nmsgstr \"Zolano\"\n";
        TextCatalog catalog = new(Read(file).Entries, tag: "zz");
        Assert.Equal("Viro", catalog.Translate("Look at the map", place: new("AoW", Form: "TOne", Component: "Menu")));
        Assert.Equal("Zolano", catalog.Translate("Shut the gate", place: new("AoW", Form: "TOne", Component: "Close")));
        Assert.Equal("Zolibu", catalog.Translate("Shut the gate", place: new("ResStr")));
        string again = PublicForm.From(Folder(file), warnings: []).Files[0].Document.ToString();
        Assert.DoesNotContain("Look at", actualString: again);
    }

    [Fact]
    public void UnknownFormOfAFileIsAnErrorWithItsLine()
    {
        ConversionException error = Assert.Throws<ConversionException>(() => Read("msgid \"\"\nmsgstr \"\"\n\"X-OpenAoW-Form: secret\\n\"\n"));
        Assert.Equal(3, error.Diagnostic.Span.Line);
    }

    [Fact]
    public void TextsOfAGameComeFromItsRowsFromTheRunningGameAndFromThePort()
    {
        Dictionary<string, IReadOnlyList<MldEntry>> rows = new()
        {
            ["AoW"] = [Row("Shut", german: "Zu", form: "TOne", component: "A"), Row("####", german: "####", form: "TOne", component: "B")],
            ["ResStr"] = [Row("Line one.<eol>Line two.", german: "Eins.<eol>Zwei.")],
            ["Release"] = [Row("Gnarl", german: "Knorz"), Row("Unseen", german: "Ungesehen"), Row("\0\0maged", german: "\0schaedigt")],
            ["CustMaps"] = [.. Enumerable.Range(0, count: 8).Select(index => Row($"Village {index}", german: ""))],
        };
        AskedText[] asked =
        [
            new("Gnarl", Place: new("Release", Component: "Name", Entry: "units.B")),
            new("Gnarl", Place: new("Release", Component: "Name", Entry: "units.A")),
            new("Nowhere", Place: new("AoW", Form: "TOne", Component: "C")),
            new("123", Place: new("AoW", Form: "TOne", Component: "D")),
            .. Enumerable.Range(0, count: 8).Select(index => new AskedText($"Village {index}", Place: new("CustMaps"), Map: "Shipped.hsm")),
            new("Hamlet", Place: new("CustMaps"), Map: "Shipped.hsm"),
            new("Hamlet", Place: new("CustMaps"), Map: "Added.hsm"),
            new("Castle", Place: new("CustMaps"), Map: "Added.hsm"),
            new("Tower", Place: new("CustMaps"), Map: "Last.csm"),
        ];
        ILookup<string, string> codeNames = new[] { "ResStr/Code.LinesText" }.ToLookup(_ => "Line one.\nLine two.");
        IReadOnlyList<PlacedText> texts = GameTexts.Collect(rows, asked: asked, codeNames: codeNames);
        Assert.Equal(
            ["Shut: AoW/TOne/A", "Line one.\nLine two.: ResStr ResStr/Code.LinesText", "Gnarl: Release/units.A/Name Release/units.B/Name", "Unseen: Release",
                .. Enumerable.Range(0, count: 8).Select(index => $"Village {index}: CustMaps"),
                "Nowhere: AoW/TOne/C", "Hamlet: CustMaps", "Tower: CustMaps"],
            actual: texts.Where(text => !text.Notes.IsDefault || !text.Official.IsEmpty).Where(text => !IsPortText(text)).Select(text => $"{text.Text}: {string.Join(separator: ' ', values: text.References)}"));
        Assert.Equal<string>(["map: Shipped.hsm, Added.hsm"], actual: texts.Single(text => text.Text == "Hamlet").Notes);
        Assert.Contains(texts, text => text.Text == PortText.LanguageName && text.Domain == TextPlace.PortDomain);

        PlacedText added = GameTexts.Collect(rows, asked: asked, codeNames: codeNames, includesAddedMaps: true).Single(text => text.IsOfAddedMap);
        Assert.Equal("Castle", added.Text);

        static bool IsPortText(PlacedText text) => EmbeddedTexts.Entries("de").Any(entry => entry.Text == text.Text && entry.References.SequenceEqual(text.References));

        static MldEntry Row(string text, string german, string form = "", string component = "")
            => new(0, Offset: 0, Native: text, Form: form, Component: component, Translations: new([text, german, "", "", ""]));
    }

    [Fact]
    public void CommandsWriteNewFoldersOnly()
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory("openaow-tool-");
        try
        {
            string old = Path.Combine(root.FullName, "old");
            string export = Path.Combine(root.FullName, "export");
            string merged = Path.Combine(root.FullName, "merged");
            string published = Path.Combine(root.FullName, "published");
            Folder(Old).Write(old);
            Folder(Export).Write(export);
            StringWriter errors = new();
            Assert.Equal(Program.Success, actual: Program.Run(["text", "merge", "--old", old, "--new", export, "--out", merged], output: TextWriter.Null, errors));
            Assert.Equal(Program.Success, actual: Program.Run(["text", "publish", "--in", merged, "--out", published], output: TextWriter.Null, errors));
            byte[] bytes = File.ReadAllBytes(Path.Combine(merged, "1.po"));
            Assert.Equal(Merge(Old, Export), actual: Encoding.UTF8.GetString(bytes));
            Assert.DoesNotContain("\r", actualString: Encoding.UTF8.GetString(bytes));
            Assert.Equal("", actual: errors.ToString());

            Assert.Equal(Program.Error, actual: Program.Run(["text", "merge", "--old", old, "--new", export, "--out", old], output: TextWriter.Null, errors));
            Assert.Contains("not empty", actualString: errors.ToString());
            Assert.Equal(Program.Error, actual: Program.Run(["text", "merge", "--old", old, "--new", published, "--out", Path.Combine(root.FullName, "x")], output: TextWriter.Null, errors));
            Assert.Contains("codes", actualString: errors.ToString());

            // A merge without the added maps turns their translations into old entries, which the game does not read.
            string withMaps = Path.Combine(root.FullName, "with-maps");
            new LanguageFolder([new LanguageFile(LanguageExport.AddedMapsFile, document: Document(Old))]).Write(withMaps);
            Assert.Equal(Program.Error, actual: Program.Run(["text", "merge", "--old", withMaps, "--new", export, "--out", Path.Combine(root.FullName, "x")], output: TextWriter.Null, errors));
            Assert.Contains("--added-maps", actualString: errors.ToString());
            Assert.False(Directory.Exists(Path.Combine(root.FullName, "x")));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static string Merge(string old, string export)
        => LanguageMerge.Merge(Folder(old), export: Folder(export), counts: out _).Files[0].Document.ToString();

    private static LanguageFolder Folder(string text) => new([new LanguageFile("1.po", document: Document(text))]);

    private static PoDocument Document(string text)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\n")));
        return PoFile.ReadComplete(stream, file: "1.po").Document!;
    }

    private static PoFile Read(string text)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(text));
        return PoFile.Read(stream, file: "1.po");
    }
}
