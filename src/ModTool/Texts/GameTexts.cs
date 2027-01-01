using System.Collections.Immutable;
using Aow.Formats.Texts;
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
    private const int NamedMapsCount = 3;

    /// <summary>The dictionaries of the original, in the order of the files that the export writes.</summary>
    public static ImmutableArray<string> Domains { get; } = [Screens, Messages, Rules, Campaign, CampaignMaps, OtherMaps];

    /// <param name="dictionaries">The rows of the dictionary of each domain. A game without one has no such entry.</param>
    /// <param name="asked">Each text that the running game looked up, with its place.</param>
    /// <param name="codeNames">The names of the texts in the code, as places (<see cref="CodeTexts"/>).</param>
    /// <param name="codeTexts">Each text that stands in the code.</param>
    /// <param name="includesAddedMaps">Whether the texts of the maps that the player added to the game belong to the result.</param>
    public static IReadOnlyList<PlacedText> Collect(IReadOnlyDictionary<string, IReadOnlyList<MldEntry>> dictionaries, IReadOnlyCollection<AskedText> asked, ILookup<string, string> codeNames, IReadOnlySet<string> codeTexts,
        bool includesAddedMaps = false)
    {
        ILookup<(string Domain, string Text), string> places = asked.Where(text => text.Place.Domain == Rules)
            .Select(text => (Key: (text.Place.Domain, text.Text), text.Place.Reference)).Distinct().ToLookup(pair => pair.Key, elementSelector: pair => pair.Reference);
        HashSet<(string Domain, string Text)> askedTexts = [.. asked.Select(text => (text.Place.Domain, text.Text))];
        HashSet<(string Reference, string Text)> askedPlaces = [.. asked.Select(text => (text.Place.Reference, text.Text))];
        List<PlacedText> texts = [];
        HashSet<(string Domain, string Text)> rows = [];
        foreach (string domain in Domains)
        {
            if (!dictionaries.TryGetValue(domain, out IReadOnlyList<MldEntry>? dictionary))
            {
                continue;
            }

            foreach (MldEntry row in dictionary.Where(row => IsForTranslator(row.Native)))
            {
                string text = Lines(row.Native);
                _ = rows.Add((domain, text));
                ImmutableArray<string> references = References(domain, row, text);
                bool isReached = row.Form.Length != 0 ? askedPlaces.Contains((references[0], text))
                    : askedTexts.Contains((domain, text)) || (domain == Messages && (codeTexts.Contains(text) || codeNames.Contains(text)));
                texts.Add(new(text, References: references, Official: Official(row), IsReached: isReached));
            }
        }

        // A text that the game asks for and that no dictionary has is English in every language of the original.
        HashSet<string> addedMaps = AddedMaps(asked, rows);
        foreach (IGrouping<(string Domain, string Text), AskedText> place in asked.Where(text => IsForTranslator(text.Text))
            .GroupBy(text => (text.Place.Domain, text.Text)).Where(place => Domains.Contains(place.Key.Domain) && !rows.Contains(place.Key)))
        {
            bool isAdded = place.All(text => text.Map is { } map && addedMaps.Contains(map));
            if (!isAdded || includesAddedMaps)
            {
                string[] maps = [.. place.Select(text => text.Map).OfType<string>().Distinct()];
                texts.Add(new(place.Key.Text, References: [.. place.Select(text => text.Place.Reference).Distinct()], Official: [],
                    Notes: maps.Length == 0 ? [] : [$"map: {string.Join(separator: ", ", values: maps.Take(NamedMapsCount))}{(maps.Length > NamedMapsCount ? $" and {maps.Length - NamedMapsCount} more" : "")}"],
                    IsOfAddedMap: isAdded));
            }
        }

        PlacedText[] portTexts = [.. PortTexts()];

        // The text of a form that the port added is asked for too. Its entry has the translations of the port.
        HashSet<(string Text, string Reference)> ofPort = [.. portTexts.SelectMany(text => text.References, resultSelector: (text, reference) => (text.Text, reference))];
        _ = texts.RemoveAll(text => text.Official.IsEmpty && text.References.All(reference => ofPort.Contains((text.Text, reference))));
        texts.AddRange(portTexts);
        return texts;

        ImmutableArray<string> References(string domain, MldEntry row, string text)
            => row.Form.Length != 0
                ? [new TextPlace(domain, Form: row.Form, Component: row.Component).Reference]
                : domain == Messages ? [domain, .. codeNames[text]]
                : domain == Rules && places[(domain, text)].Order(StringComparer.Ordinal).ToImmutableArray() is { IsEmpty: false } exact ? exact
                : [domain];
    }

    // The dictionary of the other maps has nearly every text of a map that came with the game, and few texts of any other
    // map. In one installed game the shares are 100 percent and at most 43 percent. Every map of the campaign came with it.
    private static HashSet<string> AddedMaps(IReadOnlyCollection<AskedText> asked, HashSet<(string Domain, string Text)> rows)
        => [.. asked.Where(text => text.Map is { } map && !IsOfCampaign(map) && IsForTranslator(text.Text)).GroupBy(text => text.Map!)
            .Where(map => map.Count(text => rows.Contains((text.Place.Domain, text.Text))) * 4 < map.Count() * 3).Select(map => map.Key)];

    private static bool IsOfCampaign(string map) => Path.GetExtension(map).ToLowerInvariant() is ".cam" or ".csm";

    /// <summary>
    /// Whether the text has a letter and no zero character. Two damaged rows of the original, parts of the names of two
    /// continents, have zero characters. No program for translations reads a file with one.
    /// </summary>
    public static bool IsForTranslator(string text) => text.Any(char.IsLetter) && !text.Contains('\0');

    /// <summary>A dictionary marks a line break with a word. A language file and the lookup have a line feed.</summary>
    public static string Lines(string text) => text.Replace("<eol>", newValue: "\n");

    private static ImmutableArray<string> Official(MldEntry row)
        => [.. Enumerable.Range(EnglishColumn, count: OfficialCount).Select(column => column < row.Translations.Count && !row.Translations[column].Contains('\0') ? Lines(row.Translations[column]) : "")];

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
