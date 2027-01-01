namespace Aow.ModTool.Texts;

/// <summary>
/// The values that the game puts into a text, such as <c>%s</c> and <c>%0:d</c>. It reads them as the format routine of the
/// game does, which counts on from the last position (<see cref="Rtl.DelphiFormat"/>).
/// </summary>
/// <param name="Values">The position and the letter of each value. A value that stands twice in the text is here once.</param>
/// <param name="HasBroken">Whether a percent sign stands before something that is no value.</param>
internal readonly record struct TextValues(IReadOnlySet<(int Position, char Letter)> Values, bool HasBroken)
{
    private const string Letters = "DUXSPEFGNM";

    public static TextValues Of(string text)
    {
        HashSet<(int, char)> values = [];
        bool hasBroken = false;
        int next = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] != '%')
            {
                continue;
            }

            if (++i < text.Length && text[i] == '%')
            {
                continue;
            }

            int digits = Skip(ref i);
            if (i < text.Length && text[i] == ':')
            {
                hasBroken |= digits == i || !int.TryParse(text.AsSpan(digits, length: i - digits), result: out next);
                i++;
            }

            if (i < text.Length && text[i] == '-')
            {
                i++;
            }

            _ = Skip(ref i);
            if (i < text.Length && text[i] == '.')
            {
                i++;
                _ = Skip(ref i);
            }

            if (i < text.Length && Letters.Contains(char.ToUpperInvariant(text[i])))
            {
                _ = values.Add((next++, char.ToUpperInvariant(text[i])));
            }
            else
            {
                hasBroken = true;
            }
        }

        return new(values, hasBroken);

        int Skip(ref int i)
        {
            int start = i;
            while (i < text.Length && char.IsAsciiDigit(text[i]))
            {
                i++;
            }

            return start;
        }
    }

    /// <summary>
    /// Whether the translation takes the same values as the English text. An English text without a value is not filled by the
    /// game, so a percent sign in it is only a sign.
    /// </summary>
    public static bool AreSame(string text, string translation)
    {
        TextValues english = Of(text);
        TextValues translated = Of(translation);
        return english.Values.Count == 0
            ? translated.Values.Count == 0 || translated.HasBroken || english.HasBroken
            : english.Values.SetEquals(translated.Values) && (english.HasBroken || !translated.HasBroken);
    }
}
