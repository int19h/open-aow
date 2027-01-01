namespace Aow.ModTool.Texts;

/// <summary>
/// The values that the game puts into a text, such as <c>%s</c> and <c>%0:d</c>. It reads them as the format routine of the
/// game does, which counts on from the last position (<see cref="Rtl.DelphiFormat"/>).
/// </summary>
/// <param name="Values">The position and the letter of each value, and how often it stands in the text.</param>
/// <param name="HasBroken">Whether a percent sign stands before something that is no value.</param>
internal readonly record struct TextValues(IReadOnlyDictionary<(int Position, char Letter), int> Values, bool HasBroken)
{
    private const string Letters = "DUXSPEFGNM";

    public static TextValues Of(string text)
    {
        Dictionary<(int, char), int> values = [];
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
                (int, char) value = (next++, char.ToUpperInvariant(text[i]));
                values[value] = values.GetValueOrDefault(value) + 1;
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
            : english.Values.Count == translated.Values.Count && english.Values.Keys.All(translated.Values.ContainsKey) && (english.HasBroken || !translated.HasBroken);
    }

    /// <summary>Whether a value stands in the translation less often than in the English text. A good translation can do that.</summary>
    public static bool HasFewer(string text, string translation)
    {
        IReadOnlyDictionary<(int, char), int> translated = Of(translation).Values;
        return Of(text).Values.Any(value => translated.GetValueOrDefault(value.Key) < value.Value);
    }

    // The hash of the dictionary is its identity hash, and two equal texts then have two hashes (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("TextValues does not support identity hashing (issue 417).");
}
