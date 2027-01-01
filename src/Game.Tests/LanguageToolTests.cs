using System.Text;
using Aow.Formats.Texts;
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
            Assert.DoesNotContain((byte)'\r', collection: bytes);
            Assert.Equal("", actual: errors.ToString());

            Assert.Equal(Program.Error, actual: Program.Run(["text", "merge", "--old", old, "--new", export, "--out", old], output: TextWriter.Null, errors));
            Assert.Contains("not empty", actualString: errors.ToString());
            Assert.Equal(Program.Error, actual: Program.Run(["text", "merge", "--old", old, "--new", published, "--out", Path.Combine(root.FullName, "x")], output: TextWriter.Null, errors));
            Assert.Contains("codes", actualString: errors.ToString());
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
