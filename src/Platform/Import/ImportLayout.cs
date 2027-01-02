using System.Collections.Immutable;
using System.Text;
using Aow.Rtl.Host;

namespace Aow.Platform.Import;

/// <summary>A rectangle of the screen in points. A letter of the font of SDL is 8 points wide and high.</summary>
internal readonly record struct ImportArea(int X, int Y, int Width, int Height)
{
    public bool Contains(float x, float y) => x >= X && y >= Y && x < X + Width && y < Y + Height;
}

/// <summary>What a row of text is, which gives its color.</summary>
internal enum ImportRowKind
{
    Title,
    Text,
    Message,
}

/// <summary>One row of text. The letters of the title have twice the size.</summary>
internal readonly record struct ImportRow(ImportRowKind Kind, int X, int Y, string Text);

/// <summary>A button with its text and the whole area that takes a click.</summary>
internal readonly record struct ImportButton(ImportAction Action, string Text, ImportArea Area);

/// <summary>
/// The places of everything on the screen that asks for the game files. The game files have the fonts of the game, so this
/// screen uses the small font of SDL (<see cref="SmallFont"/>). It has the letters of Western Europe, which the languages of the port need.
/// </summary>
internal sealed class ImportLayout
{
    public const int LetterSize = 8;

    // The longest row of text, and the width of a window that holds it.
    private const int MaximumColumns = 60;
    private const int Margin = 24;
    public const int PreferredWidth = (MaximumColumns * LetterSize) + (2 * Margin);

    private const int RowHeight = 12;
    private const int Gap = 12;
    private const int ButtonHeight = 24;
    private const int ButtonPadding = 12;
    private const int ProgressHeight = 12;
    private const string Bullet = "·  ";

    private readonly List<ImportRow> _rows = [];
    private readonly List<ImportButton> _buttons = [];

    public ImportLayout(DesktopImportModel model, int width)
    {
        int columns = Math.Clamp((width - (2 * Margin)) / LetterSize, min: 16, max: MaximumColumns);
        int left = Math.Max(0, (width - (columns * LetterSize)) / 2);
        int y = Margin;
        y = AddText(model.Title, kind: ImportRowKind.Title, left, y, columns: columns / 2, letterScale: 2) + Gap;
        y = AddText(model.Explanation, kind: ImportRowKind.Text, left, y, columns) + Gap;
        if (model.Message is { } message)
        {
            y = AddText(message, kind: ImportRowKind.Message, left, y, columns) + Gap;
        }

        if (model.Progress is not null)
        {
            Progress = new(left, y, Width: columns * LetterSize, Height: ProgressHeight);
            y += ProgressHeight + Gap;
        }

        Height = AddButtons(model.Actions, left, y, right: left + (columns * LetterSize)) + Margin;
    }

    public IReadOnlyList<ImportRow> Rows => _rows;

    public IReadOnlyList<ImportButton> Buttons => _buttons;

    public ImportArea? Progress { get; }

    public int Height { get; }

    /// <summary>The text with the letters that the font has: a letter without its accent, or a question mark for another script.</summary>
    internal static string Shown(string text)
    {
        StringBuilder shown = new();
        foreach (Rune letter in PhysicalFileSystem.FormC(text.Replace("•  ", Bullet).Replace("…", "...").Replace('’', newChar: '\'').Replace('\u202F', newChar: ' ')).EnumerateRunes())
        {
            string plain = letter.ToString();
            if (!IsShown(plain))
            {
                plain = PlainLetters.Of(plain);
            }

            _ = shown.Append(IsShown(plain) ? plain : "?");
        }

        return shown.ToString();
    }

    /// <summary>Whether the font has every letter of a path as it is.</summary>
    internal static bool IsShown(string text) => text.All(static letter => letter == '\n' || SmallFont.HasLetter(letter));

    /// <summary>The rows of a text. A word that is longer than a row, such as a path, is cut.</summary>
    internal static List<string> Wrap(string text, int columns)
    {
        List<string> rows = [];
        foreach (string paragraph in text.Split('\n'))
        {
            string lead = paragraph.StartsWith(Bullet, comparisonType: StringComparison.Ordinal) ? Bullet : "";
            string indent = new(' ', count: lead.Length);
            List<string> parts = WrapWords(paragraph[lead.Length..], columns: columns - lead.Length);
            rows.AddRange(parts.Select((part, index) => (index == 0 ? lead : indent) + part));
        }

        return rows;
    }

    private static List<string> WrapWords(string text, int columns)
    {
        List<string> rows = [];
        string row = "";
        foreach (string word in text.Split(' '))
        {
            if (row.Length != 0 && row.Length + 1 + word.Length <= columns)
            {
                row += " " + word;
                continue;
            }

            if (row.Length != 0)
            {
                rows.Add(row);
            }

            row = word;
            while (row.Length > columns)
            {
                rows.Add(row[..columns]);
                row = row[columns..];
            }
        }

        rows.Add(row);
        return rows;
    }

    private int AddText(string text, ImportRowKind kind, int x, int y, int columns, int letterScale = 1)
    {
        foreach (string row in Wrap(Shown(text), columns))
        {
            _rows.Add(new(kind, x, y, Text: row));
            y += RowHeight * letterScale;
        }

        return y;
    }

    private int AddButtons(ImmutableArray<ImportAction> actions, int left, int y, int right)
    {
        int x = left;
        foreach (ImportAction action in actions)
        {
            string text = Shown(action switch
            {
                ImportAction.TryAgain => ImportScreenText.TryAgain,
                ImportAction.ChooseFolder => ImportScreenText.ChooseFolder,
                ImportAction.ChooseFile => ImportScreenText.Choose,
                ImportAction.Cancel or _ => ImportScreenText.Cancel,
            });
            int width = (text.Length * LetterSize) + (2 * ButtonPadding);
            if (x > left && x + width > right)
            {
                x = left;
                y += ButtonHeight + Gap;
            }

            _buttons.Add(new(action, Text: text, Area: new(x, y, width, ButtonHeight)));
            x += width + Gap;
        }

        return y + ButtonHeight;
    }
}
