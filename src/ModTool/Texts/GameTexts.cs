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

    // The languages of the columns behind the English one.
    private static readonly ImmutableArray<string> s_portLanguages = ["de", "fr", "it", "es"];

    private const int EnglishColumn = 1;
    private const int OfficialCount = 4;
    private const int NamedMapsCount = 3;

    /// <summary>The dictionaries of the original, in the order of the files that the export writes.</summary>
    public static ImmutableArray<string> Domains { get; } = [Screens, Messages, Rules, Campaign, CampaignMaps, OtherMaps];

    /// <param name="dictionaries">The rows of the dictionary of each domain. A game without one has no such entry.</param>
    /// <param name="asked">Each text that the running game looked up, with its place.</param>
    /// <param name="codeNames">The names of the texts in the code, as places (<see cref="CodeTexts"/>).</param>
    /// <param name="codeTexts">Each text that stands in the code.</param>
    /// <param name="plurals">The texts of the code with a form for each kind of number (<see cref="CodeTexts.Plurals"/>).</param>
    /// <param name="includesAddedMaps">Whether the texts of the maps that the player added to the game belong to the result.</param>
    public static IReadOnlyList<PlacedText> Collect(IReadOnlyDictionary<string, IReadOnlyList<MldEntry>> dictionaries, IReadOnlyCollection<AskedText> asked, ILookup<string, string> codeNames, IReadOnlySet<string> codeTexts,
        bool includesAddedMaps = false, IReadOnlyList<PluralText>? plurals = null)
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
                texts.Add(new(text, References: references, Official: Repaired(domain, text, official: Official(row)), IsReached: isReached));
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

        foreach (PluralText plural in plurals ?? [])
        {
            JoinForms(texts, plural);
        }

        List<PlacedText> portTexts = [.. PortTexts()];
        FoldPlaceRepairs(texts, portTexts);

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

    // The two rows of a text with a number are one text with forms. The first one keeps its place in the list.
    private static void JoinForms(List<PlacedText> texts, PluralText plural)
    {
        int one = texts.FindIndex(text => text.Domain == Messages && text.Plural is null && text.Text == plural.Singular);
        int many = texts.FindIndex(text => text.Domain == Messages && text.Plural is null && text.Text == plural.Plural);
        if (one < 0 || many < 0)
        {
            return;
        }

        (PlacedText singular, PlacedText several) = (texts[one], texts[many]);
        // A dictionary can have one of the two rows alone. Both lists then have a place for each language, and the one without a
        // row has empty texts.
        int officialCount = Math.Max(singular.Official.Length, several.Official.Length);
        TextEntry[] repairs = [.. s_portLanguages.Select(tag => Repair(tag, domain: Messages, text: plural.Singular, isPlural: true))];
        texts[one] = singular with
        {
            References = [.. singular.References.Union(several.References)],
            Official = [.. Padded(singular.Official).Select((text, index) => repairs[index] is { Plural: not null } repair ? repair.PluralTranslations[0] : text)],
            OfficialPlural = [.. Padded(several.Official).Select((text, index) => repairs[index] is { Plural: not null } repair ? repair.PluralTranslations[^1] : text)],
            Plural = plural.Plural,
            IsReached = singular.IsReached || several.IsReached,
        };
        if (one != many)
        {
            texts.RemoveAt(many);
        }

        IEnumerable<string> Padded(ImmutableArray<string> official) => official.Concat(Enumerable.Repeat("", count: officialCount - official.Length));
    }

    // A repair of one control names the same English text as the dictionary row of that control. The export keeps the
    // row and shows the repair. A second entry names the place twice. A plural row is another text, so the entry of the
    // port stays until a row that is not plural takes it.
    internal static void FoldPlaceRepairs(List<PlacedText> texts, List<PlacedText> portTexts)
    {
        HashSet<(string Text, string Reference)> places = [.. texts.SelectMany(text => text.References, (text, reference) => (text.Text, reference))];
        for (int portIndex = portTexts.Count - 1; portIndex >= 0; portIndex--)
        {
            PlacedText port = portTexts[portIndex];
            if (port.Plural is not null || port.References.IsEmpty || port.Official.Any(string.IsNullOrEmpty)
                || !port.References.All(reference => places.Contains((port.Text, reference))))
            {
                continue;
            }

            bool taken = false;
            for (int rowIndex = 0; rowIndex < texts.Count; rowIndex++)
            {
                PlacedText row = texts[rowIndex];
                if (row.Text != port.Text || row.Plural is not null || !row.References.Any(port.References.Contains))
                {
                    continue;
                }

                taken = true;
                if (row.References.All(port.References.Contains))
                {
                    texts[rowIndex] = row with { Official = port.Official };
                    continue;
                }

                texts[rowIndex] = row with { References = [.. row.References.Where(reference => !port.References.Contains(reference))] };
                texts.Add(row with { References = [.. row.References.Where(port.References.Contains)], Official = port.Official });
            }

            if (taken)
            {
                portTexts.RemoveAt(portIndex);
            }
        }
    }

    // The port repairs single translations of the original. The game shows its text, so the translator sees that one.
    private static ImmutableArray<string> Repaired(string domain, string text, ImmutableArray<string> official)
        => [.. official.Select((translation, index) => Repair(s_portLanguages[index], domain: domain, text: text, isPlural: false).Translation ?? translation)];

    private static TextEntry Repair(string tag, string domain, string text, bool isPlural)
        => domain != Messages ? default : EmbeddedTexts.Entries(tag).FirstOrDefault(entry => IsRepair(entry) && entry.Text == text && (entry.Plural is not null) == isPlural);

    /// <summary>Whether an entry of the port gives another translation for a text of the original. It can stand in one language alone.</summary>
    internal static bool IsRepair(TextEntry entry) => entry.References is [Messages];

    // The files of the port are its list of texts. They name each place.
    private static IEnumerable<PlacedText> PortTexts()
    {
        PoFile[] languages = [.. s_portLanguages.Select(EmbeddedTexts.Read)];
        foreach (TextEntry entry in languages[0].Entries.Where(entry => !IsRepair(entry)))
        {
            TextEntry[] translations = [.. languages.Select(language => language.Entries.FirstOrDefault(other => other.Text == entry.Text && other.References.SequenceEqual(entry.References)))];
            yield return entry.Plural is null
                ? new(entry.Text, References: entry.References, Official: [.. translations.Select(translation => translation.Translation ?? "")])
                : new(entry.Text, References: entry.References, Official: [.. translations.Select(translation => Form(translation, index: 0))],
                    Plural: entry.Plural, OfficialPlural: [.. translations.Select(translation => Form(translation, index: ^1))]);
        }

        static string Form(TextEntry entry, Index index) => entry.PluralTranslations.IsDefaultOrEmpty ? "" : entry.PluralTranslations[index];
    }
}
