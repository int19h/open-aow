using System.Collections.Immutable;
using Aow.Rtl.Localize;

namespace Aow.Formats.Texts;

/// <summary>An entry of a PO file with all that stands beside its text.</summary>
/// <param name="Text">What the game reads.</param>
/// <param name="Notes">The notes of the translator, each without its number sign.</param>
/// <param name="TextNotes">The notes that a tool wrote about the English text (<c>#.</c>).</param>
/// <param name="PreviousText">The English text that the translation belongs to, when the text changed since (<c>#|</c>).</param>
/// <param name="PreviousLabel">The label that the entry had then.</param>
/// <param name="PreviousPlural">The English text for several things that the entry had then.</param>
/// <param name="IsOld">Whether the game no longer has the text (<c>#~</c>).</param>
public readonly record struct PoEntry(TextEntry Text, ImmutableArray<string> Notes, ImmutableArray<string> TextNotes,
    string? PreviousText = null, string? PreviousLabel = null, bool IsOld = false, string? PreviousPlural = null)
{
    public bool IsFuzzy => Text.Flags.Contains("fuzzy");

    public bool HasTranslation => Text.Translation.Length != 0 || (!Text.PluralTranslations.IsDefaultOrEmpty && Text.PluralTranslations.Any(text => text.Length != 0));

    /// <summary>The translation, or each form of it when the text is for several numbers.</summary>
    public ImmutableArray<string> Translations => Text.Plural is null ? [Text.Translation] : Text.PluralTranslations.IsDefault ? [] : Text.PluralTranslations;
}
