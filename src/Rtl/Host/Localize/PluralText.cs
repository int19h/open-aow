namespace Aow.Rtl.Localize;

/// <summary>An English text with a number in it. A language has one form of it for each kind of number (docs/specs/texts.md section 2).</summary>
/// <param name="Singular">The text for 1. It is the name of the entry in a language file.</param>
/// <param name="Plural">The text for every other number. It is the same text when the English one does not change with the number.</param>
public readonly record struct PluralText(string Singular, string Plural)
{
    /// <summary>A text that is one for every number in English and that changes with it in other languages.</summary>
    public PluralText(string text) : this(Singular: text, Plural: text)
    {
    }

    /// <summary>The English text for a number. A null is a number that the game does not know.</summary>
    public string English(long? count) => count == 1 ? Singular : Plural;
}
