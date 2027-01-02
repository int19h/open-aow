using System.Collections.Immutable;

namespace Aow.Rtl.Host;

/// <summary>Letters without their accents, for a font that has few of them: Ł is L, and ế is e.</summary>
public static class PlainLetters
{
    // The Latin letters whose mark is a part of the letter, so that Unicode does not take it off.
    private static readonly ImmutableArray<(string Letters, string Plain)> s_letters =
    [
        ("ĐƉ", "D"), ("đð", "d"), ("Ħ", "H"), ("ħ", "h"), ("ıƗɨ", "i"), ("ĸ", "k"), ("ŁȽ", "L"), ("łƚ", "l"), ("Ŋ", "N"), ("ŋŉ", "n"),
        ("Œ", "OE"), ("œ", "oe"), ("Ŧ", "T"), ("ŧ", "t"), ("ſ", "s"), ("ẞ", "SS"), ("Ə", "E"), ("ə", "e"), ("Ɓ", "B"), ("ɓ", "b"),
        ("Ɗ", "D"), ("ɗ", "d"), ("Ƙ", "K"), ("ƙ", "k"), ("Ƶ", "Z"), ("ƶ", "z"),
    ];

    /// <summary>The text without the marks of its letters. A letter of another script stays as it is.</summary>
    public static string Of(string text)
    {
        foreach ((string letters, string plain) in s_letters)
        {
            foreach (char letter in letters)
            {
                text = text.Replace(letter.ToString(), newValue: plain);
            }
        }

        return UnicodeFormC.WithoutMarks(text);
    }
}
