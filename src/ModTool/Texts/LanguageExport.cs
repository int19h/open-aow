using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Aow.Formats.Texts;
using Aow.Rtl.Localize;

namespace Aow.ModTool.Texts;

/// <summary>Writes the texts of a game as a language folder without translations (texts.md section 11).</summary>
internal static partial class LanguageExport
{
    /// <summary>The file for the maps that did not come with the game. It is only in an export that asks for them.</summary>
    public const string AddedMapsFile = "8-added-maps.po";

    private static readonly ImmutableArray<(string Name, string Title)> s_files =
    [
        ("1-screens.po", "Age of Wonders: Screens, buttons, menus and hints"),
        ("2-messages.po", "Age of Wonders: Messages and the names that the program knows"),
        ("3-rules.po", "Age of Wonders: Abilities, spells, items, diplomacy, units, races"),
        ("4-story.po", "Age of Wonders: The story of the campaign"),
        ("5-map-texts.po", "Age of Wonders: Texts on the maps"),
        ("6-names.po", "Age of Wonders: Names of heroes and places"),
        ("7-untranslated-so-far.po", "Age of Wonders: Texts that the original does not translate, and texts of the port"),
        (AddedMapsFile, "Age of Wonders: Texts of the maps that were added to this installed game"),
    ];

    /// <summary>The note of a text that no window of the port seems to show.</summary>
    public const string UnreachedNote = " The tool found no place where the game shows this text. Translate it last.";

    private static readonly ImmutableArray<string> s_officialTags = ["de", "fr", "it", "es"];

    /// <param name="tag">The language of the new folder, or an empty text.</param>
    public static LanguageFolder From(IReadOnlyList<PlacedText> texts, string tag)
    {
        List<PoEntry>[] entries = [.. s_files.Select(_ => new List<PoEntry>())];
        foreach (Group group in Groups(texts))
        {
            entries[FileOf(group)].Add(Entry(group));
        }

        List<LanguageFile> files = [];
        for (int i = 0; i < s_files.Length; i++)
        {
            if (s_files[i].Name == AddedMapsFile && entries[i].Count == 0)
            {
                continue;
            }

            PoDocument document = new();
            document.HeaderNotes.AddRange(
            [
                $" {s_files[i].Title}",
                " Write the translation between the quotes of msgstr. An empty one shows the English text.",
                " The lines \"#:\" say where the game uses the text. Keep them with the entry.",
                " Keep the values such as %s, %d and %0:s. A number before the colon is the position of the value, so %1:s can stand before %0:s.",
                " \\n is a line break. An & stands before the letter of the keyboard shortcut.",
            ]);
            foreach ((string name, string value) in (ReadOnlySpan<(string, string)>)
            [
                ("Project-Id-Version", "OpenAoW"), (LanguageHeader.Language, tag), ("MIME-Version", "1.0"),
                ("Content-Type", "text/plain; charset=UTF-8"), ("Content-Transfer-Encoding", "8bit"),
            ])
            {
                LanguageHeader.SetField(document, name: name, value: value);
            }

            if (PluralRule.Of(tag) is { } rule)
            {
                LanguageHeader.SetField(document, name: LanguageHeader.PluralForms, value: rule.Text);
            }

            int formsCount = (PluralRule.Of(tag) ?? PluralRule.OneAndMany).FormsCount;
            document.Entries.AddRange(entries[i].Select(entry => entry.Text.Plural is null ? entry : WithEmptyForms(entry, formsCount)));
            LanguageMerge.LabelSameTexts(document.Entries);
            files.Add(new(s_files[i].Name, document));
        }

        return new(files);
    }

    /// <summary>The entry without a translation, with a line for each form of the language.</summary>
    internal static PoEntry WithEmptyForms(PoEntry entry, int formsCount)
        => entry with { Text = entry.Text with { PluralTranslations = [.. Enumerable.Repeat("", count: formsCount)] } };

    // One text is one entry for all its places, unless the original translates it in different ways. The name of the
    // language stands at a place of the port, and that entry serves no other place.
    private static List<Group> Groups(IReadOnlyList<PlacedText> texts)
    {
        List<Group> groups = [];
        Dictionary<(string Text, string? Plural, bool IsOfPort, bool IsOfAddedMap, string Official), Group> byTranslation = [];
        foreach (PlacedText text in texts)
        {
            (string, string?, bool, bool, string) key = (text.Text, text.Plural, text.Domain == TextPlace.PortDomain, text.IsOfAddedMap, string.Join('\0', values: text.Official.Concat(text.OfficialPlural.IsDefault ? [] : text.OfficialPlural)));
            if (!byTranslation.TryGetValue(key, out Group? group))
            {
                group = new(text);
                byTranslation.Add(key, value: group);
                groups.Add(group);
            }

            group.IsReached |= text.IsReached;
            group.References.AddRange(text.References.Except(group.References));
            group.Notes.AddRange((text.Notes.IsDefault ? [] : text.Notes).Except(group.Notes));
        }

        return groups;
    }

    private static PoEntry Entry(Group group)
    {
        string official = string.Join(separator: " | ", values: group.Official
            .Select((text, index) => (Tag: s_officialTags[index], Text: text))
            .Select((translation, index) => (translation.Tag, translation.Text, Plural: group.OfficialPlural.IsDefault ? translation.Text : group.OfficialPlural[index]))
            .Where(translation => (!string.IsNullOrWhiteSpace(translation.Text) && translation.Text != group.Text) || (!string.IsNullOrWhiteSpace(translation.Plural) && translation.Plural != (group.Plural ?? group.Text)))
            .Select(translation => translation.Plural == translation.Text ? $"{translation.Tag}: {OneLine(translation.Text)}" : $"{translation.Tag}: {OneLine(translation.Text)} / {OneLine(translation.Plural)}"));
        return new(new(group.Text, Translation: "", References: [.. group.References], Flags: Value.IsMatch(group.Text) || Value.IsMatch(group.Plural ?? "") ? ["object-pascal-format"] : [], Plural: group.Plural),
            Notes: [], TextNotes: [.. group.Notes.Select(note => $" {note}"), .. group.IsReached ? [] : new[] { UnreachedNote }, .. official.Length == 0 ? [] : new[] { $" {official}" }]);
    }

    private static string OneLine(string text) => text.Replace("\r", newValue: "").Replace("\n", newValue: "\\n").TrimEnd();

    private static int FileOf(Group group)
    {
        string domain = Domain(group.References[0]);
        return group.IsOfAddedMap ? 7 : group.Official.IsEmpty || domain == TextPlace.PortDomain ? 6
            : group.References.All(IsPlaceOfNames) && IsName(group.Text) ? 5
            : domain switch
            {
                GameTexts.Screens => 0,
                GameTexts.Messages => 1,
                GameTexts.Rules => 2,
                GameTexts.Campaign => 3,
                _ => 4,
            };
    }

    private static string Domain(string reference) => reference.Split('/', count: 2)[0];

    private static bool IsPlaceOfNames(string reference)
        => Domain(reference) is GameTexts.CampaignMaps or GameTexts.OtherMaps || reference.StartsWith($"{GameTexts.Rules}/heroes.", comparisonType: StringComparison.Ordinal);

    // A map has names and sentences at one kind of place. A name is short and has no mark at its end.
    private static bool IsName(string text)
        => text.Length <= 40 && !text.Contains('\n') && text.TrimEnd() is { Length: > 0 } name && name[^1] is not ('.' or '!' or '?' or ':' or '"');

    [GeneratedRegex(@"%(\d+:)?-?\d*(\.\d+)?[a-zA-Z]", RegexOptions.CultureInvariant)]
    private static partial Regex Value { get; }

    private sealed class Group(PlacedText text)
    {
        public string Text { get; } = text.Text;
        public string? Plural { get; } = text.Plural;
        public ImmutableArray<string> Official { get; } = text.Official;
        public ImmutableArray<string> OfficialPlural { get; } = text.OfficialPlural;
        public bool IsOfAddedMap { get; } = text.IsOfAddedMap;
        public bool IsReached { get; set; }
        public List<string> References { get; } = [];
        public List<string> Notes { get; } = [];
    }
}
