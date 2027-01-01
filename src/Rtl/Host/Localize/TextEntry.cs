using System.Collections.Immutable;

namespace Aow.Rtl.Localize;

/// <summary>A text and its translation from a PO file.</summary>
/// <param name="Line">The line of the English text in the file.</param>
public readonly record struct TextEntry(string Text, string Translation, ImmutableArray<string> References,
    ImmutableArray<string> Flags, string? Label = null, string? Plural = null, ImmutableArray<string> PluralTranslations = default, int Line = 0)
{
    /// <summary>Whether the game uses the entry. One without a translation or with the flag <c>fuzzy</c> is not finished.</summary>
    public bool IsUsed => Plural is null && Translation.Trim(' ', '\n', '\t').Length != 0 && !Flags.Contains("fuzzy");
}
