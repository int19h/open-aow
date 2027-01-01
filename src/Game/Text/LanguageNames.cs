using System.Collections.Frozen;
using Aow.Rtl.Localize;

namespace Aow.Game.Text;

/// <summary>
/// The name of a language in the language itself, for a folder whose files do not have it. The game runs without the
/// culture data of .NET on every system (docs/specs/strings.md), so <c>CultureInfo</c> knows no name. The list has the
/// languages whose letters the fonts of the game have, or nearly.
/// </summary>
internal static class LanguageNames
{
    private static readonly FrozenDictionary<string, string> s_names = new Dictionary<string, string>
    {
        ["af"] = "Afrikaans",
        ["br"] = "Brezhoneg",
        ["ca"] = "Català",
        ["co"] = "Corsu",
        ["cy"] = "Cymraeg",
        ["da"] = "Dansk",
        ["de"] = "Deutsch",
        ["en"] = "English",
        ["eo"] = "Esperanto",
        ["es"] = "Español",
        ["et"] = "Eesti",
        ["eu"] = "Euskara",
        ["fi"] = "Suomi",
        ["fo"] = "Føroyskt",
        ["fr"] = "Français",
        ["fy"] = "Frysk",
        ["ga"] = "Gaeilge",
        ["gd"] = "Gàidhlig",
        ["gl"] = "Galego",
        ["hu"] = "Magyar",
        ["ia"] = "Interlingua",
        ["id"] = "Indonesia",
        ["is"] = "Íslenska",
        ["it"] = "Italiano",
        ["jbo"] = "jbobau",
        ["lb"] = "Lëtzebuergesch",
        ["ms"] = "Melayu",
        ["nb"] = "Norsk bokmål",
        ["nl"] = "Nederlands",
        ["nn"] = "Norsk nynorsk",
        ["no"] = "Norsk",
        ["oc"] = "Occitan",
        ["pl"] = "Polski",
        ["pt"] = "Português",
        ["rm"] = "Rumantsch",
        ["sq"] = "Shqip",
        ["sv"] = "Svenska",
        ["sw"] = "Kiswahili",
        ["vo"] = "Volapük",
    }.ToFrozenDictionary(LocalizationLanguage.TagComparer);

    /// <summary>The name, or else the tag. A variant has the name of its language and its own tag: <c>Português (pt-BR)</c>.</summary>
    internal static string Of(string tag)
    {
        int end = tag.IndexOfAny(['-', '_']);
        return s_names.GetValueOrDefault(end < 0 ? tag : tag[..end]) is not { } name ? tag : end < 0 ? name : $"{name} ({tag})";
    }
}
