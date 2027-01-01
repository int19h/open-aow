namespace Aow.ModTool.Texts;

/// <summary>
/// Finds the English texts of the game in what a person wrote. Only the words count, so a quote with other line breaks,
/// signs or letter cases is found too.
/// </summary>
internal sealed class QuotedTexts
{
    // A shorter text inside a longer one, such as the word Hero in a note, stands there by chance.
    private const int LongTextLength = 16;

    private readonly HashSet<string> _texts = [];
    private readonly Dictionary<(string, string), List<string[]>> _longTexts = [];

    public QuotedTexts(IEnumerable<string> texts)
    {
        foreach (string text in texts)
        {
            string[] words = Words(text);
            if (words.Length != 0 && _texts.Add(Joined(words)) && text.Length >= LongTextLength && words.Length > 1)
            {
                if (!_longTexts.TryGetValue((words[0], words[1]), out List<string[]>? sameStart))
                {
                    _longTexts.Add((words[0], words[1]), value: sameStart = []);
                }

                sameStart.Add(words);
            }
        }
    }

    /// <summary>Whether a text of the game is all that is written, or a long one is a part of it.</summary>
    public bool Holds(string? written) => written is not null && (_texts.Contains(Joined(Words(written))) || HoldsLong(written));

    /// <summary>Like <see cref="Holds"/> for the lines of a note, where a text can go over several lines.</summary>
    public bool HoldsOneOf(IReadOnlyCollection<string> lines) => lines.Any(Holds) || HoldsLong(string.Join(separator: ' ', values: lines));

    /// <summary>Whether a long text of the game is a part of what is written.</summary>
    public bool HoldsLong(string written)
    {
        string[] words = Words(written);
        for (int i = 0; i + 1 < words.Length; i++)
        {
            if (_longTexts.TryGetValue((words[i], words[i + 1]), out List<string[]>? sameStart) && sameStart.Any(text => words.AsSpan(i).StartsWith(text)))
            {
                return true;
            }
        }

        return false;
    }

    private static string Joined(string[] words) => string.Join(separator: ' ', values: words);

    private static string[] Words(string text)
        => new string([.. text.Where(character => character != '&').Select(character => char.IsLetterOrDigit(character) ? char.ToLowerInvariant(character) : ' ')])
            .Split(' ', options: StringSplitOptions.RemoveEmptyEntries);
}
