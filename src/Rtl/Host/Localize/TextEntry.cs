using System.Collections.Immutable;

namespace Aow.Rtl.Localize;

/// <summary>A text and its translation from a PO file.</summary>
/// <param name="Text">The English text, or its code when <paramref name="IsCode"/> says so.</param>
/// <param name="Line">The line of the English text in the file.</param>
/// <param name="Plural">The English text for several things, or its code. An entry with one has a form for each kind of number, and it serves only a text with a number.</param>
/// <param name="PluralTranslations">The forms in the order of the rule.</param>
/// <param name="IsCode">Whether the file is for passing on and has the code of the English text (<see cref="TextCode"/>).</param>
/// <param name="PluralRule">The rule in the header of the file, or null when the file has no usable one.</param>
public readonly record struct TextEntry(string Text, string Translation, ImmutableArray<string> References,
    ImmutableArray<string> Flags, string? Label = null, string? Plural = null, ImmutableArray<string> PluralTranslations = default, int Line = 0, bool IsCode = false, PluralRule? PluralRule = null)
{
    /// <summary>Whether the game uses the entry. One without a translation or with the flag <c>fuzzy</c> is not finished.</summary>
    public bool IsUsed => !Flags.Contains("fuzzy") && (Plural is null ? HasText(Translation) : !PluralTranslations.IsDefault && PluralTranslations.Any(HasText));

    /// <summary>The translation, or the form for a number when the entry has forms. A form that is not there or empty gives null.</summary>
    /// <param name="rule">The rule for an entry whose file has none.</param>
    internal string? Answer(long? count, PluralRule rule)
        => Plural is null ? Translation
            : (PluralRule ?? rule).FormOf(count) is var form && form < PluralTranslations.Length && HasText(PluralTranslations[form]) ? PluralTranslations[form] : null;

    private static bool HasText(string text) => text.AsSpan().Trim(" \n\t").Length != 0;
}
