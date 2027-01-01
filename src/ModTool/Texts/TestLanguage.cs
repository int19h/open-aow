using System.Text;
using Aow.Formats.Texts;
using Aow.Rtl.Localize;

namespace Aow.ModTool.Texts;

/// <summary>
/// The test language. Each translation is the English text in brackets with one third more letters. A text on the screen
/// without brackets is one that the game does not look up, and one that is cut off has too little room for other languages.
/// </summary>
internal static class TestLanguage
{
    public const string Tag = "x-test";

    private const int WordLength = 6;

    public static void Fill(LanguageFolder export)
    {
        foreach (LanguageFile file in export.Files)
        {
            LanguageHeader.SetField(file.Document, name: LanguageHeader.Language, value: Tag);
            List<PoEntry> entries = file.Document.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                TextEntry text = entries[i].Text;
                entries[i] = entries[i] with
                {
                    Text = text.Plural is not { } plural ? text with { Translation = Translation(text.Text) }
                        : text with { PluralTranslations = [Translation(text.Text), .. Enumerable.Repeat(Translation(plural), count: Math.Max(1, (text.PluralTranslations.IsDefault ? 0 : text.PluralTranslations.Length) - 1))] },
                };
            }

            if (entries.Any(entry => entry.Text.Plural is not null) && LanguageHeader.Field(file.Document, name: LanguageHeader.PluralForms) is null or "")
            {
                LanguageHeader.SetField(file.Document, name: LanguageHeader.PluralForms, value: "nplurals=2; plural=(n != 1);");
            }
        }
    }

    /// <summary>The added letters stand in short words at the end, so a long text still breaks into lines.</summary>
    public static string Translation(string text)
    {
        StringBuilder result = new StringBuilder("[").Append(text);
        for (int count = (text.Count(char.IsLetter) + 2) / 3; count > 0; count -= WordLength)
        {
            _ = result.Append(' ').Append('x', repeatCount: Math.Min(count, WordLength));
        }

        return result.Append(']').ToString();
    }
}
