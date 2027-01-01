using System.Collections.Immutable;
using System.Reflection;
using Aow.Formats.Texts;
using Aow.Game.Magic.Abilities;
using Aow.Game.Text;
using Aow.Rtl.Localize;

namespace Aow.ModTool.Texts;

/// <summary>
/// The texts of one installed game: the rows of its dictionaries, the places that the running game asked for, and the
/// texts that the port added.
/// </summary>
internal static class GameTexts
{
    public const string Screens = "AoW";
    public const string Messages = "ResStr";
    public const string Rules = "Release";
    public const string Campaign = "Campaign";
    public const string CampaignMaps = "CampMaps";
    public const string OtherMaps = "CustMaps";

    private const int EnglishColumn = 1;
    private const int OfficialCount = 4;

    /// <summary>The dictionaries of the original, in the order of the files that the export writes.</summary>
    public static ImmutableArray<string> Domains { get; } = [Screens, Messages, Rules, Campaign, CampaignMaps, OtherMaps];

    /// <param name="dictionaries">The dictionary of each domain. A game without one has no such entry.</param>
    /// <param name="asked">Each text that the running game looked up, with its place.</param>
    public static IReadOnlyList<PlacedText> Collect(IReadOnlyDictionary<string, MldDictionary> dictionaries, IReadOnlyCollection<(string Text, TextPlace Place)> asked)
    {
        ILookup<string, string> codeNames = CodeNames();
        ILookup<(string Domain, string Text), string> places = asked.Where(text => text.Place.Domain != TextPlace.PortDomain)
            .Select(text => (Key: (text.Place.Domain, text.Text), text.Place.Reference)).Distinct().ToLookup(pair => pair.Key, elementSelector: pair => pair.Reference);
        List<PlacedText> texts = [];
        HashSet<(string Domain, string Text)> rows = [];
        foreach (string domain in Domains)
        {
            if (!dictionaries.TryGetValue(domain, out MldDictionary? dictionary))
            {
                continue;
            }

            foreach (MldEntry row in dictionary.Entries.Where(row => row.Native.Any(char.IsLetter)))
            {
                string text = Lines(row.Native);
                _ = rows.Add((domain, text));
                texts.Add(new(text, References: References(domain, row, text), Official: Official(row)));
            }
        }

        // A text that the game asks for and that no dictionary has is English in every language of the original.
        texts.AddRange(places.Where(place => place.Key.Text.Any(char.IsLetter) && Domains.Contains(place.Key.Domain) && !rows.Contains(place.Key))
            .Select(place => new PlacedText(place.Key.Text, References: [.. place], Official: [])));
        PlacedText[] portTexts = [.. PortTexts()];

        // The text of a form that the port added is asked for too. Its entry has the translations of the port.
        HashSet<(string Text, string Reference)> ofPort = [.. portTexts.SelectMany(text => text.References, resultSelector: (text, reference) => (text.Text, reference))];
        _ = texts.RemoveAll(text => text.Official.IsEmpty && text.References.All(reference => ofPort.Contains((text.Text, reference))));
        texts.AddRange(portTexts);
        return texts;

        ImmutableArray<string> References(string domain, MldEntry row, string text)
            => domain == Screens && row.Form.Length != 0
                ? [new TextPlace(domain, Form: row.Form, Component: row.Component).Reference]
                : domain == Messages ? [domain, .. codeNames[text]]
                : places[(domain, text)].Order(StringComparer.Ordinal).ToImmutableArray() is { IsEmpty: false } exact ? exact
                : [domain];
    }

    /// <summary>A dictionary marks a line break with a word. A language file and the lookup have a line feed.</summary>
    public static string Lines(string text) => text.Replace("<eol>", newValue: "\n");

    private static ImmutableArray<string> Official(MldEntry row)
        => [.. Enumerable.Range(EnglishColumn, count: OfficialCount).Select(column => column < row.Translations.Count ? Lines(row.Translations[column]) : "")];

    // A text of the code keeps its name when its wording changes, so a merge can follow it.
    private static ILookup<string, string> CodeNames()
        => typeof(GameText).GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(field => field is { IsLiteral: true } && field.FieldType == typeof(string))
            .OrderBy(field => field.Name, comparer: StringComparer.Ordinal)
            .ToLookup(field => Lines((string)field.GetRawConstantValue()!), elementSelector: field => $"{Messages}/{nameof(GameText)}.{field.Name}");

    // The files of the port are its list of texts. They name each place.
    private static IEnumerable<PlacedText> PortTexts()
    {
        PoFile[] languages = [.. new[] { "de", "fr", "it", "es" }.Select(EmbeddedTexts.Read)];
        foreach (TextEntry entry in languages[0].Entries)
        {
            yield return new(entry.Text, References: entry.References,
                Official: [.. languages.Select(language => language.Entries.FirstOrDefault(other => other.Text == entry.Text && other.References.SequenceEqual(entry.References)).Translation ?? "")]);
        }
    }
}
