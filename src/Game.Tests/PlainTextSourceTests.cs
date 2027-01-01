using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 536. Reads the source for a text in quotes that goes straight to a control or a message. It needs no installed game
/// and also sees the code that a run does not reach. A text that comes through a variable is the work of <see cref="DrawnTextTests"/>.
/// </summary>
public sealed partial class PlainTextSourceTests
{
    private static readonly ImmutableArray<string> s_folders = ["Game", "Platform", "Ios", "Android"];

    // What stays English, by file, and why. An empty file name stands for every file.
    private static readonly ImmutableArray<(string File, Regex Text, string Reason)> s_named =
    [
        ("", FaultReports(), "The report of a fault of the program. It names an event of the code, and the log has the same words."),
        ("", DebugWords(), "An answer to a debug key."),
        ("", Identifiers(), "The name of a unit or a file, not a text."),
        ("TitleScene.cs", CopyrightNotices(), "A legal notice."),
        ("TitleScene.cs", CreditNames(), "The name of a person or a company."),
        ("ImportActivity.cs", Okay(), "Android shows this word in every language."),
    ];

    [Fact]
    public void ATextInQuotesPassesALookup()
    {
        string root = TestData.RepositoryRoot ?? throw new DirectoryNotFoundException(TestData.MissingRootMessage);
        List<string> faults = [];
        int fileCount = 0;
        foreach (string folder in s_folders)
        {
            foreach (string path in Directory.EnumerateFiles(Path.Combine(root, "src", folder), searchPattern: "*.cs", searchOption: SearchOption.AllDirectories))
            {
                string shown = Path.GetRelativePath(root, path).Replace('\\', newChar: '/');
                // The texts of a form pass the translator of the forms (LanguageRunTests). The window for a model at play has its own list.
                if (shown.Contains("/obj/", comparisonType: StringComparison.Ordinal) || shown.Contains("/bin/", comparisonType: StringComparison.Ordinal)
                    || shown.EndsWith(".Layout.cs", comparisonType: StringComparison.Ordinal) || shown.Contains("/Seats/", comparisonType: StringComparison.Ordinal))
                {
                    continue;
                }

                fileCount++;
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (PlainText(lines[i]) is { } text && !s_named.Any(named => (named.File.Length == 0 || named.File == Path.GetFileName(path)) && named.Text.IsMatch(lines[i])))
                    {
                        faults.Add($"{shown}:{i + 1}: {text}");
                    }
                }
            }
        }

        Assert.True(fileCount > 500, userMessage: $"Only {fileCount} files were read.");
        Assert.True(faults.Count == 0, userMessage: $"These texts reach the player without a lookup. Add each to PortText, translate it with PortMessage and add its entries to src/Game/Text. A text that stays English belongs to s_named with its reason.\n{string.Join("\n", values: faults)}");
    }

    [Theory]
    [InlineData("""dialog.TitleLabel.Text = "Receiving File";""", "Receiving File")]
    [InlineData("""label.Text = $"{count}k of {total.ToString("N")}k";""", "k of k")]
    [InlineData("""map.ShowMessage($"Exception in {name}");""", "Exception in ")]
    [InlineData("""_ = list.Items.Add("Please Wait");""", "Please Wait")]
    [InlineData("""Button close = new(this) { Text = "Close" };""", "Close")]
    [InlineData("""label.Text = PortMessage.Translate(PortText.PleaseWait);""", null)]
    [InlineData("""label.Text = $"{hits.ToString("N")}/{total}";""", null)]
    [InlineData("""label.Text = Engine.TranslateResourceString("Close");""", null)]
    [InlineData("""// label.Text = "Close";""", null)]
    public void TheScanSeesATextInQuotes(string line, string? expected) => Assert.Equal(expected, PlainText(line));

    // The letters in quotes of a line that shows a text, without the values in braces.
    private static string? PlainText(string line)
    {
        if (line.TrimStart().StartsWith("//", comparisonType: StringComparison.Ordinal) || Lookup().IsMatch(line) || Sink().Match(line) is not { Success: true } sink)
        {
            return null;
        }

        string rest = line[(sink.Index + sink.Length)..];
        for (string before = ""; before != rest;)
        {
            before = rest;
            rest = Hole().Replace(rest, replacement: "");
        }

        return Quoted().Matches(rest).Select(static match => match.Groups[1].Value).FirstOrDefault(static text => Word().IsMatch(text));
    }

    [GeneratedRegex(@"ShowMessage\w*\(|MessageDlg\w*\(|(?<!string )\b(Text|Title|Hint) = |(Items|ToolTipText|lines|messages)\.(Add|AddObject|Insert)\(|SetText\w*\(|new GameImportException\(")]
    private static partial Regex Sink();

    [GeneratedRegex(@"Translate|PortMessage|TranslatorProperties|persister\.")]
    private static partial Regex Lookup();

    [GeneratedRegex(@"\{[^{}]*\}")]
    private static partial Regex Hole();

    [GeneratedRegex("\"([^\"]*)\"")]
    private static partial Regex Quoted();

    [GeneratedRegex("[A-Za-z]{2,}|[A-Za-z] [A-Za-z]")]
    private static partial Regex Word();

    [GeneratedRegex("\"(Exception (occurr?ed )?during |Error during |AI ERROR|MoveExecute\\.OnDone failed|Used unit missing|Invalid AoWHSMap\\.Random use)")]
    private static partial Regex FaultReports();

    [GeneratedRegex("\"(Fog|Exploration) (Enabled|Disabled)\"|\"AI Prio:|\"Allocated Memory: ")]
    private static partial Regex DebugWords();

    [GeneratedRegex(@"GetUnitReference\(|\.(it|s3m|hsm|wav)""", RegexOptions.IgnoreCase)]
    private static partial Regex Identifiers();

    [GeneratedRegex(@"""Copyright \(C\) ")]
    private static partial Regex CopyrightNotices();

    [GeneratedRegex("""
        "(Tarantula\ Studios\ testing\ suite|Argo\ Software\ Design|[A-Z][a-z]+\ (van\ |van\ den\ |van\ der\ )?
        (Sas|Wingerden|Farley|Cardin|Postma|Gibson|Bingham|Bos|Eweg|Vogelsang|Benjamin|Calderon|Stephenson|Jordan|Nash
        |Lloyd|Byers|Thompson|Brown|Turner|Cree|Johnson|Wilbur|Rein|Snoek|Tan|Brussee|Cook))"
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex CreditNames();

    [GeneratedRegex("\"OK\"")]
    private static partial Regex Okay();
}
