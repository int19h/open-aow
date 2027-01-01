using System.Text;
using Aow.Formats.Texts;
using Aow.Rtl.Localize;

namespace Aow.Formats.Tests;

public sealed class PoFileTests
{
    [Fact]
    public void ReadsTheHeaderNotesLabelsContinuationsAndPluralForms()
    {
        const string source = """
            # Header
            msgid ""
            msgstr ""
            "Language: fr\n"
            "Content-Type: text/plain; charset=UTF-8\n"
            "Plural-Forms: nplurals=2; plural=(n > 1);\n"

            # A translator's note
            #. A note from the game
            #: AoW/TForm/One AoW/TForm/Two
            #: ResStr
            #, fuzzy, c-format
            #| msgid "Former"
            msgctxt "meaning 1"
            msgid "Line\n"
            "two"
            msgstr "Été\t\"ici\""
            "\\fin"

            #, fuzzy
            #: Old
            #~ msgid "Obsolete"
            #~ msgstr "Ancien"
            msgid "Day"
            msgid_plural "Days"
            msgstr[0] "Jour"
            msgstr[1] "Jour"
            "s"
            msgid "Empty"
            msgstr ""
            """;
        PoFile file = Read(Encoding.UTF8.GetBytes("\uFEFF" + source.ReplaceLineEndings("\r\n")));
        Assert.Equal("fr", file.Language);
        Assert.Equal("text/plain; charset=UTF-8", file.ContentType);
        Assert.Equal("nplurals=2; plural=(n > 1);", file.PluralForms);
        Assert.Equal(3, file.Entries.Length);
        TextEntry entry = file.Entries[0];
        Assert.Equal("meaning 1", entry.Label);
        Assert.Equal("Line\ntwo", entry.Text);
        Assert.Equal("Été\t\"ici\"\\fin", entry.Translation);
        Assert.Equal<string>(["AoW/TForm/One", "AoW/TForm/Two", "ResStr"], entry.References);
        Assert.Equal<string>(["fuzzy", "c-format"], entry.Flags);
        Assert.Equal("Day", file.Entries[1].Text);
        Assert.Empty(file.Entries[1].References);
        Assert.Empty(file.Entries[1].Flags);
        Assert.Equal("Days", file.Entries[1].Plural);
        Assert.Equal<string>(["Jour", "Jours"], file.Entries[1].PluralTranslations);
        Assert.Equal("", file.Entries[2].Translation);
    }

    [Fact]
    public void ReadsTranslatorCommentsTrailingSemicolonAndControlCharacters()
    {
        const string source = """
            msgid ""
            msgstr ""
            "Content-Type: text/plain; charset=UTF-8;\n"

            #translator note
            #? another note
            msgid "line\r\n"
            msgstr "\a\b\f\r\v"
            """;
        PoFile file = Read(Encoding.UTF8.GetBytes(source));
        Assert.Equal("text/plain; charset=UTF-8;", file.ContentType);
        TextEntry entry = Assert.Single(file.Entries);
        Assert.Equal("line\r\n", entry.Text);
        Assert.Equal("\a\b\f\r\v", entry.Translation);
    }

    [Theory]
    [InlineData("charset=utf-8")]
    [InlineData("CHARSET=Utf-8;")]
    [InlineData("charset=\\\"UTF-8\\\"")]
    public void TheHeaderNamesUtf8InAnyLetterCaseAndInQuotes(string charset)
    {
        PoFile file = Read(Encoding.UTF8.GetBytes($"msgid \"\"\nmsgstr \"\"\n\"Content-Type: Text/Plain; {charset}\\n\"\n\nmsgctxt \"x\"\nmsgid \"a\"\nmsgstr \"b\"\n"));
        TextEntry entry = Assert.Single(file.Entries);
        Assert.Equal("b", entry.Translation);
        Assert.Equal(6, entry.Line);
    }

    [Theory]
    [InlineData("msgid \"a\"\nmsgstr \"b\"\nbad \"x\"", 3)]
    [InlineData("msgid \"\"\nmsgstr \"\"\n\"Content-Type: text/plain; charset=UTF-8; extra\\n\"", 3)]
    [InlineData("\"without a keyword\"", 1)]
    [InlineData("msgid unquoted", 1)]
    [InlineData("msgid \"no end", 1)]
    [InlineData("msgid \"end\" after", 1)]
    [InlineData("msgid \"extra\"quote\"", 1)]
    [InlineData("msgid \"unfinished\\\"", 1)]
    [InlineData("msgid \"a\"\nmsgstr \"\\q\"", 2)]
    [InlineData("msgctxt \"a\"\nmsgctxt \"b\"", 2)]
    [InlineData("msgid \"a\"", 1)]
    [InlineData("msgstr \"a\"", 1)]
    [InlineData("msgid \"a\"\nmsgstr[0] \"b\"", 2)]
    [InlineData("msgid \"a\"\nmsgid_plural \"b\"\nmsgstr \"c\"", 3)]
    [InlineData("msgid \"a\"\nmsgid_plural \"b\"\nmsgstr[0] \"c\"\nmsgstr[2] \"d\"", 4)]
    [InlineData("msgid \"\"\nmsgstr \"\"\n\"Content-Type: text/plain; charset=Latin1\\n\"", 3)]
    [InlineData("msgid \"\"\nmsgstr \"Bad header\\n\"", 2)]
    [InlineData("msgid \"\"\nmsgstr \"\"\n\"content-type: text/plain; charset=UTF-16\"\n\nmsgid \"a\"", 3)]
    [InlineData("msgid \"\"\nmsgstr \"\"\nmsgid \"\"\nmsgstr \"\"", 3)]
    public void ABrokenFileNamesOneLine(string source, int line)
        => AssertError(Encoding.UTF8.GetBytes(source), line: line);

    [Fact]
    public void InvalidUtf8NamesItsLine() => AssertError([.. "# note\n"u8, 0xFF], line: 2);

    private static void AssertError(byte[] bytes, int line)
    {
        ConversionException error = Assert.Throws<ConversionException>(() => Read(bytes));
        Assert.Equal("E_PO", error.Diagnostic.Code);
        Assert.Equal("sample.po", error.Diagnostic.File);
        Assert.Equal(line, error.Diagnostic.Span.Line);
    }

    private static PoFile Read(byte[] bytes)
    {
        using MemoryStream stream = new(bytes);
        return PoFile.Read(stream, file: "sample.po");
    }
}
