using System.Text.RegularExpressions;
using Aow.Formats.Texts;
using Aow.ModTool.Texts;
using Aow.Rtl.Localize;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>The export of the tool for language files, with the texts of the installed game (docs/specs/texts.md section 11).</summary>
public sealed partial class LanguageExportTests(ITestOutputHelper output)
{
    // The rows that the design counted in the installed game.
    private const int RowsCount = 5_649;

    [InstalledFact]
    public void EveryRowOfTheDictionariesHasOneEntryAtItsPlaceAndNoPublishedLineHasItsText()
    {
        TextRecorder? recorder = null;
        try
        {
            WindowLayoutCheck.Boot(640, 480, prepare: (_, _) => recorder = new(), body: (form, _) =>
            {
                string[] maps = ["Storm.CAM", "Valley01.CSM", "Mountain Clash.hsm"];
                string[] paths = [.. InstalledGame.Stories(InstalledSave.Root).Where(path => maps.Contains(Path.GetFileName(path), comparer: StringComparer.OrdinalIgnoreCase))];
                Assert.Equal(maps.Length, paths.Length);
                StringWriter progress = new();
                InstalledGame.ReadStories(form.UI.Engine, paths: paths, recorder: recorder!, progress: progress);
                Assert.DoesNotContain("not read", actualString: progress.ToString());

                Dictionary<string, IReadOnlyList<MldEntry>> dictionaries = InstalledGame.Dictionaries(InstalledSave.Root);
                LanguageFolder export = LanguageExport.From(GameTexts.Collect(dictionaries, asked: recorder!.Texts, codeNames: CodeTexts.Read(), codeTexts: CodeTexts.Literals(), plurals: CodeTexts.Plurals()), tag: "zz");
                PoEntry[] entries = [.. export.Files.SelectMany(file => file.Document.Entries)];
                CheckRows(dictionaries, entries);
                Assert.All(export.Files, action: file => Assert.DoesNotContain(file.Document.ToString(), filter: character => char.IsControl(character) && character != '\n'));

                // The one text of the story that no dictionary has comes from the map.
                Assert.Contains(export.Files[6].Document.Entries, entry => entry.TextNotes.Contains(" map: Valley01.CSM"));
                LanguageFolder published = PublicForm.From(export, warnings: []);
                string[] lines = [.. published.Files.SelectMany(file => file.Document.Entries.Count == 0 ? [] : file.Document.ToString().Split("\n\n", count: 2)[1].Split('\n'))];
                Assert.Empty(lines.Where(line => !PublishedLine.IsMatch(line)).Take(5));
                (LanguageFolder opened, MergeCounts counts) = LanguageMerge.Merge(published, export);
                Assert.Equal(0, counts.OldCount);
                Assert.Equal(export.Files.Select(file => file.Document.ToString()), actual: opened.Files.Select(file => file.Document.ToString()));
            });
        }
        finally
        {
            recorder?.Dispose();
        }
    }

    private void CheckRows(Dictionary<string, IReadOnlyList<MldEntry>> dictionaries, PoEntry[] entries)
    {
        Dictionary<(string Text, string Reference), int> counts = [];
        foreach ((string, string) key in entries.SelectMany(entry => entry.Text.Plural is { } plural && plural != entry.Text.Text ? new[] { entry, entry with { Text = entry.Text with { Text = plural } } } : [entry])
            .SelectMany(entry => entry.Text.References, resultSelector: (entry, reference) => (entry.Text.Text, reference)))
        {
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }

        Assert.Empty(counts.Where(count => count.Value != 1).Select(count => count.Key.Reference));
        HashSet<(string Text, string Domain)> rulesTexts = [.. counts.Keys.Select(key => (key.Text, key.Reference.Split('/', count: 2)[0]))];
        int rowsCount = 0;
        List<string> faults = [];
        foreach ((string domain, IReadOnlyList<MldEntry> rows) in dictionaries)
        {
            foreach (MldEntry row in rows.Where(row => GameTexts.IsForTranslator(row.Native)))
            {
                rowsCount++;
                string text = GameTexts.Lines(row.Native);
                string place = row.Form.Length != 0 ? $"{domain}/{row.Form}{(row.Component.Length == 0 ? "" : $"/{row.Component}")}" : domain;
                if (domain == GameTexts.Rules ? !rulesTexts.Contains((text, domain)) : !counts.ContainsKey((text, place)))
                {
                    faults.Add($"{place}, row {row.Index}");
                }
            }
        }

        int namedCount = entries.Count(entry => entry.Text.References.Any(reference => reference.StartsWith("Release/", comparisonType: StringComparison.Ordinal)));
        output.WriteLine($"{rowsCount} rows, {entries.Length} entries, {namedCount} texts of the rules with the name of their thing");
        Assert.Empty(faults);
        Assert.True(rowsCount >= RowsCount, userMessage: $"{rowsCount} rows");
        Assert.True(namedCount >= 650, userMessage: $"{namedCount} texts");
    }

    // A place, a mark, a label of the tool, a code, and an empty translation. Nothing else is in a published export.
    [GeneratedRegex("""^(|#: [!-~ ]+|#, fuzzy|msgctxt "meaning \d+"|msgid(_plural)? "#[0-9a-f]{16}"|msgstr(\[\d\])? "")$""", RegexOptions.CultureInvariant)]
    private static partial Regex PublishedLine { get; }
}
