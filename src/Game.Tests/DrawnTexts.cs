using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Dialogs;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>
/// Collects the texts that the game draws and that no lookup answered. While it lives, each lookup answers with the
/// letters of the text replaced: A to Z by \u00C0 and its followers. A word with a plain letter on the screen passed no lookup,
/// also inside a joined sentence or in the second row of a long text.
/// </summary>
internal sealed partial class DrawnTexts : IDisposable
{
    // The sign for times stands among the letters of the code page and is none, so X has another mark.
    private const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    private const string Marks = "\u00C0\u00C1\u00C2\u00C3\u00C4\u00C5\u00C6\u00C7\u00C8\u00C9\u00CA\u00CB\u00CC\u00CD\u00CE\u00CF\u00D0\u00D1\u00D2\u00D3\u00D4\u00D5\u00D6\u00DE\u00D8\u00D9\u00E0\u00E1\u00E2\u00E3\u00E4\u00E5\u00E6\u00E7\u00E8\u00E9\u00EA\u00EB\u00EC\u00ED\u00EE\u00EF\u00F0\u00F1\u00F2\u00F3\u00F4\u00F5\u00F6\u00FE\u00F8\u00F9";

    private readonly SortedDictionary<string, string> _plain = [with(StringComparer.Ordinal)];

    public DrawnTexts() => LocalizationRuntime.Substitute = Marked;

    /// <summary>Each drawn text with a plain letter, and where the code drew it first.</summary>
    public IReadOnlyDictionary<string, string> Plain => _plain;

    public int Count { get; private set; }

    public void Watch(UIContext ui)
    {
        foreach (ImageLibraryFont font in typeof(UIFonts).GetProperties().Select(property => property.GetValue(ui.Fonts)).OfType<ImageLibraryFont>())
        {
            font.Drawn = Add;
        }
    }

    public void Dispose() => LocalizationRuntime.Substitute = null;

    public void Add(string text)
    {
        Count++;
        if (text.Any(char.IsAsciiLetter) && !_plain.ContainsKey(text))
        {
            _plain.Add(text, value: string.Join(" < ", values: new StackTrace().GetFrames().Select(static frame => frame.GetMethod()).Where(static method => method?.DeclaringType is not null)
                .Select(static method => $"{method!.DeclaringType!.Name}.{method.Name}").Where(static name => !name.StartsWith("ImageLibraryFont", comparisonType: StringComparison.Ordinal) && !name.StartsWith("DrawnTexts", comparisonType: StringComparison.Ordinal)).Take(7)));
        }
    }

    /// <summary>The text with its plain letters back.</summary>
    public static string Unmarked(string text)
        => string.Concat(text.Select(static character => Marks.IndexOf(character) is >= 0 and var index ? Letters[index] : character));

    public static string Marked(string text)
    {
        StringBuilder result = new(text.Length);
        int next = 0;
        foreach (Match value in Value.Matches(text))
        {
            _ = Append(text.AsSpan(next, length: value.Index - next)).Append(value.Value);
            next = value.Index + value.Length;
        }

        return Append(text.AsSpan(next)).ToString();

        StringBuilder Append(ReadOnlySpan<char> part)
        {
            foreach (char character in part)
            {
                int index = Letters.IndexOf(character);
                _ = result.Append(index < 0 ? character : Marks[index]);
            }

            return result;
        }
    }

    [GeneratedRegex(@"%(\d+:)?-?\d*(\.\d+)?[a-zA-Z%]")]
    private static partial Regex Value { get; }
}
