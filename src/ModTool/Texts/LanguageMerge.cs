using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Aow.Formats.Texts;
using Aow.Rtl.Localize;

namespace Aow.ModTool.Texts;

/// <summary>What a merge did with the entries of the translator.</summary>
internal readonly record struct MergeCounts(int KeptCount, int ToCheckCount, int OldCount, int UntranslatedCount);

/// <summary>
/// Carries the work of a translator into a new export of the texts. Both are only read. The order of the entries and the
/// files is the one of the export, and a merge of its own result changes nothing (texts.md section 11).
/// </summary>
internal sealed partial class LanguageMerge
{
    private const string Fuzzy = "fuzzy";

    // "The list has %d lines." and "The list has %0:d lines." are above it, and two names of four letters are below it.
    private const double SameTextLikeness = 0.75;

    // Measured with the texts of one installed game. Of 201 pairs of lines that stand in one menu, 12 reach it. Of 9,283 pairs
    // of texts in one form, 302 do. A line of the main menu that the port worded anew reaches it with 0.52.
    private const double SamePlaceLikeness = 0.5;

    private readonly List<OldEntry> _oldEntries = [];
    private readonly Dictionary<string, List<OldEntry>> _oldByCode = [];
    private readonly Dictionary<string, string> _textsByCode = [];
    private readonly LanguageFolder _old;
    private readonly LanguageFolder _export;
    private readonly PluralRule _pluralRule;
    private readonly bool _hasKnownRule;

    private LanguageMerge(LanguageFolder old, LanguageFolder export)
    {
        _old = old;
        _export = export;
        PluralRule? rule = Fields(LanguageHeader.PluralForms).Select(PluralRule.Read).FirstOrDefault(rule => rule is not null)
            ?? Fields(LanguageHeader.Language).Select(PluralRule.Of).FirstOrDefault(rule => rule is not null);
        _hasKnownRule = rule is not null;
        _pluralRule = rule ?? PluralRule.OneAndMany;
        foreach (LanguageFile file in old.Files)
        {
            foreach (PoEntry entry in file.Document.Entries)
            {
                OldEntry oldEntry = new(entry, code: PublicForm.Code(entry.Text.Text), fileName: file.Name, index: _oldEntries.Count);
                _oldEntries.Add(oldEntry);
                if (!_oldByCode.TryGetValue(oldEntry.Code, out List<OldEntry>? sameText))
                {
                    _oldByCode.Add(oldEntry.Code, value: sameText = []);
                }

                sameText.Add(oldEntry);
            }
        }

        foreach (PoEntry entry in export.Files.SelectMany(file => file.Document.Entries))
        {
            _ = _textsByCode.TryAdd(PublicForm.Code(entry.Text.Text), value: entry.Text.Text);
            if (entry.Text.Plural is { } plural)
            {
                _ = _textsByCode.TryAdd(PublicForm.Code(plural), value: plural);
            }
        }
    }

    public static (LanguageFolder Folder, MergeCounts Counts) Merge(LanguageFolder old, LanguageFolder export) => new LanguageMerge(old, export).Run();

    private (LanguageFolder Folder, MergeCounts Counts) Run()
    {
        List<(LanguageFile File, List<NewEntry> Entries)> files = [.. _export.Files.Select((file, index)
            => (file, file.Document.Entries.SelectMany(entry => SameText(entry, fileIndex: index)).ToList()))];
        FollowChangedTexts([.. files.SelectMany(file => file.Entries)]);

        // A file that the export does not have gives its header, its notes and its old entries to the file that took most of
        // its entries.
        Dictionary<string, int> targets = _oldEntries.Where(old => old.IsTaken).GroupBy(old => old.FileName)
            .ToDictionary(file => file.Key, elementSelector: file => file.GroupBy(old => old.FileIndex).OrderByDescending(group => group.Count()).ThenBy(group => group.Key).First().Key);
        for (int i = 0; i < files.Count; i++)
        {
            targets[files[i].File.Name] = i;
        }

        List<LanguageFile> results = [];
        for (int i = 0; i < files.Count; i++)
        {
            (LanguageFile file, List<NewEntry> entries) = files[i];
            PoDocument document = new();
            AddHeader(document, file, guests: [.. _old.Files.Where(old => old.Name != file.Name && targets.GetValueOrDefault(old.Name) == i)]);
            document.Entries.AddRange(entries.Select(entry => entry.Entry));
            document.Entries.AddRange(OldEntriesOf(i, targets));
            LabelSameTexts(document.Entries);
            results.Add(new(file.Name, document));
        }

        PoEntry[] merged = [.. results.SelectMany(file => file.Document.Entries)];
        MergeCounts counts = new(
            KeptCount: merged.Count(entry => !entry.IsOld && !entry.IsFuzzy && entry.HasTranslation),
            ToCheckCount: merged.Count(entry => !entry.IsOld && entry.IsFuzzy),
            OldCount: merged.Count(entry => entry.IsOld),
            UntranslatedCount: merged.Count(entry => !entry.IsOld && !entry.HasTranslation));
        return (new(results), counts);
    }

    private IEnumerable<string> Fields(string name) => _old.Files.Concat(_export.Files).Select(file => LanguageHeader.Field(file.Document, name)).OfType<string>().Where(value => value.Length != 0);

    // The translations that an earlier folder has for the two texts as single entries. They are the form for 1 and the
    // others. A language with more than two forms needs a look at them, except when one text served every number.
    private PoEntry? FormsOfSingleEntries(PoEntry entry, int fileIndex)
    {
        OldEntry? one = Single(entry.Text.Text);
        OldEntry? many = Single(entry.Text.Plural!);
        if ((one ?? many) is not { } any)
        {
            return null;
        }

        string first = (one ?? any).Entry.Text.Translation;
        string rest = (many ?? any).Entry.Text.Translation;
        OldEntry[] olds = one is null || many is null || one == many ? [any] : [one, many];
        foreach (OldEntry old in olds)
        {
            old.FileIndex = fileIndex;
        }

        bool isToCheck = first != rest && _pluralRule.FormsCount > 2;
        bool isFuzzy = isToCheck || one is null || many is null || olds.Any(old => old.Entry.IsFuzzy);

        // An entry that is not finished keeps the English text that it was written for, as in Carry.
        (string? previousText, string? previousPlural) = (EarlierText(one), EarlierText(many));
        bool hasPrevious = (previousText ?? previousPlural) is not null;
        int singularForm = _pluralRule.FormOf(1);
        return entry with
        {
            Text = entry.Text with
            {
                PluralTranslations = [.. Enumerable.Range(0, count: _pluralRule.FormsCount).Select(form => form == singularForm && _pluralRule.FormsCount != 1 ? first : rest)],
                Label = olds.Select(old => old.Entry).Where(HasOwnLabel).Select(old => old.Text.Label).FirstOrDefault() ?? entry.Text.Label,
                Flags = [.. isFuzzy ? [Fuzzy] : Array.Empty<string>(), .. entry.Text.Flags.Union(olds.SelectMany(old => OwnFlags(old.Entry)))],
            },
            Notes = [.. olds.SelectMany(old => old.Entry.Notes).Distinct()],
            PreviousText = hasPrevious ? previousText ?? entry.Text.Text : null,
            PreviousLabel = olds.Where(old => EarlierText(old) is not null).Select(old => old.Entry.PreviousLabel).FirstOrDefault(label => label is not null),
            PreviousPlural = hasPrevious ? previousPlural ?? entry.Text.Plural : null,
        };

        string? EarlierText(OldEntry? old) => old is { Entry: { IsFuzzy: true, PreviousText: { } text } } ? WithText(text) : null;

        OldEntry? Single(string text)
            => _oldByCode.GetValueOrDefault(PublicForm.Code(text), defaultValue: []).Where(old => old.Entry.Text.Plural is null && old.Entry.HasTranslation && ShareDomain(old.Entry, entry))
                .OrderBy(old => !old.Entry.IsOld).ThenBy(old => old.Entry.Text.IsUsed).ThenBy(old => old.Index).LastOrDefault();
    }

    // The entries for one text of the export. It becomes several when the translator has different entries for its places.
    private IEnumerable<NewEntry> SameText(PoEntry entry, int fileIndex)
    {
        List<OldEntry> sameText = [.. _oldByCode.GetValueOrDefault(PublicForm.Code(entry.Text.Text), defaultValue: [])
            .Where(old => (old.Entry.Text.Plural is null) == (entry.Text.Plural is null))];
        List<(OldEntry Old, List<string> References)> groups = [];
        HashSet<string> unmatched = [];
        foreach (string reference in entry.Text.References)
        {
            if (Best(sameText, reference) is not { } best)
            {
                _ = unmatched.Add(reference);
            }
            else if (groups.FindIndex(group => group.Old == best) is >= 0 and int index)
            {
                groups[index].References.Add(reference);
            }
            else
            {
                groups.Add((best, [reference]));
            }
        }

        if (entry.Text.References.IsEmpty && Best(sameText, reference: null) is { } any)
        {
            groups.Add((any, []));
        }

        if (entry.Text.Plural is not null)
        {
            entry = LanguageExport.WithEmptyForms(entry, formsCount: _pluralRule.FormsCount);
            if (!groups.Any(group => group.Old.Entry.HasTranslation) && FormsOfSingleEntries(entry, fileIndex) is { } joined)
            {
                return [new(joined, fileIndex, isFilled: true)];
            }
        }

        if (groups.Count != 0)
        {
            // A place that the translator did not know yet joins the first entry. The order of the places stays.
            HashSet<string> first = [.. groups[0].References, .. unmatched];
            groups[0] = (groups[0].Old, [.. entry.Text.References.Where(first.Contains)]);
            return groups.Select(group =>
            {
                group.Old.FileIndex = fileIndex;
                return new NewEntry(Carry(entry with { Text = entry.Text with { References = [.. group.References] } }, old: group.Old.Entry, isToCheck: false), fileIndex, isFilled: true);
            }).ToList();
        }

        // The translator has the text, but only for places elsewhere. The game shows that translation here too until the
        // translator checked it.
        OldEntry? elsewhere = sameText.Where(old => old.Entry.HasTranslation && !old.Entry.IsOld && !IsPortText(old.Entry) && !IsPortText(entry))
            .OrderBy(old => old.Entry.Text.IsUsed).ThenBy(old => old.Index).LastOrDefault();
        if (elsewhere is null)
        {
            return [new(entry, fileIndex, isFilled: false)];
        }

        elsewhere.FileIndex = fileIndex;
        return [new(Carry(entry, old: elsewhere.Entry, isToCheck: true), fileIndex, isFilled: true)];
    }

    // The entry that the game takes for the place. One that holds work comes before an empty one, also when the game does
    // not use it yet, and a text that came back finds its old entry.
    private static OldEntry? Best(List<OldEntry> sameText, string? reference)
        => sameText.Select(old => (Old: old, Nearness: Nearness(old.Entry, reference))).Where(candidate => candidate.Nearness > 0)
            .OrderBy(candidate => HasWork(candidate.Old.Entry)).ThenBy(candidate => !candidate.Old.Entry.IsOld)
            .ThenBy(candidate => candidate.Nearness).ThenBy(candidate => candidate.Old.Entry.Text.IsUsed).ThenBy(candidate => candidate.Old.Index)
            .Select(candidate => candidate.Old).LastOrDefault();

    // 2 is the exact place. 1 is the whole domain on one of the two sides, or an entry without a place.
    private static int Nearness(PoEntry old, string? reference)
    {
        ImmutableArray<string> references = old.Text.References;
        if (references.IsEmpty || reference is null)
        {
            return 1;
        }

        if (references.Contains(reference))
        {
            return 2;
        }

        string domain = Domain(reference);
        return references.Any(other => other == domain || (reference == domain && Domain(other) == domain)) ? 1 : 0;
    }

    private static string Domain(string reference) => reference.Split('/', count: 2)[0];

    private static bool IsPortText(PoEntry entry) => entry.Text.References.Any(reference => Domain(reference) == TextPlace.PortDomain);

    // A text that the export has no longer is the earlier wording of a new text at the same place. The best pairs come
    // first, because one place can have several texts, such as the lines of a menu.
    private void FollowChangedTexts(List<NewEntry> entries)
    {
        List<OldEntry> goneEntries = [.. _oldEntries.Where(old => !old.IsTaken && HasWork(old.Entry) && !_textsByCode.ContainsKey(old.Code))];
        Dictionary<string, List<OldEntry>> byPlace = [];
        foreach (OldEntry old in goneEntries)
        {
            foreach (string place in old.Entry.Text.References.Where(IsPlace).Distinct())
            {
                if (!byPlace.TryGetValue(place, out List<OldEntry>? samePlace))
                {
                    byPlace.Add(place, value: samePlace = []);
                }

                samePlace.Add(old);
            }
        }

        List<(OldEntry Old, int Entry, int PlacesCount, double Likeness)> pairs = [];
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].IsFilled)
            {
                continue;
            }

            PoEntry entry = entries[i].Entry;
            pairs.AddRange(entry.Text.References.Distinct().SelectMany(place => byPlace.GetValueOrDefault(place, defaultValue: []))
                .GroupBy(old => old.Index)
                .Where(group => (group.First().Entry.Text.Plural is null) == (entry.Text.Plural is null))
                .Select(group => (group.First(), i, group.Count(), Likeness(LetterPairs(group.First().Entry.Text.Text), LetterPairs(entry.Text.Text))))
                .Where(pair => pair.Item4 >= SamePlaceLikeness));
        }

        Assign(entries, pairs);
        pairs.Clear();

        // A text of the code or of a map has no place of its own. Only a small change shows that it is the same text.
        List<(OldEntry Old, HashSet<(char, char)> Letters)> restEntries = [.. goneEntries.Where(old => !old.IsTaken).Select(old => (old, LetterPairs(old.Entry.Text.Text)))];
        for (int i = 0; i < entries.Count && restEntries.Count != 0; i++)
        {
            if (!entries[i].IsFilled)
            {
                PoEntry entry = entries[i].Entry;
                HashSet<(char, char)> letters = LetterPairs(entry.Text.Text);
                pairs.AddRange(restEntries.Where(rest => (rest.Old.Entry.Text.Plural is null) == (entry.Text.Plural is null) && ShareDomain(rest.Old.Entry, entry))
                    .Select(rest => (rest.Old, i, 0, Likeness(rest.Letters, letters))).Where(pair => pair.Item4 >= SameTextLikeness));
            }
        }

        Assign(entries, pairs);
    }

    private void Assign(List<NewEntry> entries, List<(OldEntry Old, int Entry, int PlacesCount, double Likeness)> pairs)
    {
        foreach ((OldEntry old, int index, _, _) in pairs.OrderByDescending(pair => pair.Likeness).ThenByDescending(pair => pair.PlacesCount)
            .ThenBy(pair => pair.Old.Index).ThenBy(pair => pair.Entry))
        {
            if (!old.IsTaken && !entries[index].IsFilled)
            {
                old.FileIndex = entries[index].FileIndex;
                entries[index].Fill(Carry(entries[index].Entry, old: old.Entry, isToCheck: true));
            }
        }
    }

    private static HashSet<(char, char)> LetterPairs(string text) => [.. text.Zip(text.Skip(1))];

    private static bool ShareDomain(PoEntry old, PoEntry entry)
        => old.Text.References.IsEmpty || entry.Text.References.Any(reference => old.Text.References.Any(other => Domain(other) == Domain(reference)));

    private static bool IsPlace(string reference) => reference.Contains('/');

    // The share of the pairs of letters that both texts have.
    private static double Likeness(HashSet<(char, char)> leftPairs, HashSet<(char, char)> rightPairs)
    {
        int pairsCount = leftPairs.Count + rightPairs.Count;
        return pairsCount == 0 ? 0 : 2.0 * leftPairs.Count(rightPairs.Contains) / pairsCount;
    }

    // The export gives the text, its places and the notes about it. The translator gives all else.
    private PoEntry Carry(PoEntry entry, PoEntry old, bool isToCheck)
    {
        bool isFuzzy = old.HasTranslation && (isToCheck || old.IsFuzzy);
        string text = WithText(old.Text.Text);
        string? previous = !old.HasTranslation ? WithText(old.PreviousText)
            : !isFuzzy ? null
            : old.PreviousText is { } earlier ? WithText(earlier)
            : isToCheck && text != entry.Text.Text ? text : null;
        return entry with
        {
            Text = entry.Text with
            {
                Translation = old.Text.Translation,
                PluralTranslations = old.HasTranslation ? old.Text.PluralTranslations : entry.Text.PluralTranslations,
                Label = old.Text.Label ?? entry.Text.Label,
                Flags = [.. isFuzzy ? [Fuzzy] : Array.Empty<string>(), .. entry.Text.Flags.Union(OwnFlags(old))],
            },
            Notes = old.Notes,
            PreviousText = previous,
            PreviousLabel = previous is null ? null : old.PreviousLabel,
            PreviousPlural = previous is null ? null : WithText(old.PreviousText is null ? old.Text.Plural : old.PreviousPlural),
        };
    }

    // What no text of the export took stays at the end of its file. A second entry that says the same as one that was
    // taken holds nothing new.
    private IEnumerable<PoEntry> OldEntriesOf(int fileIndex, Dictionary<string, int> targets)
        => _oldEntries.Where(old => !old.IsTaken && HasWork(old.Entry) && targets.GetValueOrDefault(old.FileName) == fileIndex)
            .Where(old => !old.Entry.Notes.IsEmpty || old.Entry.IsOld || !_oldByCode[old.Code].Any(other => other.IsTaken && IsSameWork(other.Entry, old: old.Entry)))
            .Select(old => old.Entry with
            {
                Text = old.Entry.Text with { Text = WithText(old.Entry.Text.Text), Plural = WithText(old.Entry.Text.Plural), IsCode = false },
                PreviousText = WithText(old.Entry.PreviousText),
                PreviousPlural = WithText(old.Entry.PreviousPlural),
                TextNotes = [],
                IsOld = true,
            });

    private static bool IsSameWork(PoEntry taken, PoEntry old)
        => taken.Text.Translation == old.Text.Translation && (taken.Text.Plural is null) == (old.Text.Plural is null) && taken.Translations.SequenceEqual(old.Translations)
            && (!HasOwnLabel(old) || taken.Text.Label == old.Text.Label) && !OwnFlags(old).Except(OwnFlags(taken)).Any()
            && (old.HasTranslation || (old.PreviousText ?? taken.PreviousText) == taken.PreviousText);

    /// <summary>
    /// Whether a person wrote something into the entry that is not allowed to get lost. A label or a flag that the tool sets
    /// itself is no such thing.
    /// </summary>
    private static bool HasWork(PoEntry entry)
        => entry.HasTranslation || !entry.Notes.IsEmpty || HasOwnLabel(entry) || entry.PreviousText is not null || OwnFlags(entry).Any();

    private static bool HasOwnLabel(PoEntry entry) => entry.Text.Label is { } label && !ToolLabel.IsMatch(label);

    private static IEnumerable<string> OwnFlags(PoEntry entry) => entry.Text.Flags.Where(flag => flag != Fuzzy && !PublicForm.IsFormat(flag));

    [return: NotNullIfNotNull(nameof(text))]
    private string? WithText(string? text) => text is not null && TextCode.IsCode(text) ? _textsByCode.GetValueOrDefault(text, defaultValue: text) : text;

    private void AddHeader(PoDocument document, LanguageFile file, IReadOnlyList<LanguageFile> guests)
    {
        PoDocument exported = file.Document;
        PoDocument? old = _old.Files.FirstOrDefault(other => other.Name == file.Name)?.Document;
        bool hasHeader = old is { Header.Length: > 0 };
        PoDocument source = hasHeader ? old! : exported;
        document.HeaderNotes.AddRange(hasHeader ? old!.HeaderNotes : exported.HeaderNotes);
        document.HeaderTextNotes.AddRange(exported.HeaderTextNotes);
        document.HeaderFlags.AddRange(source.HeaderFlags);
        _ = document.Header.Append(source.Header);
        LanguageHeader.RemoveField(document, name: PoFile.FormHeader);
        document.EndNotes.AddRange(old?.EndNotes ?? []);
        if (!hasHeader)
        {
            foreach (string name in new[] { LanguageHeader.Language, LanguageHeader.PluralForms })
            {
                if (_old.Files.Select(other => LanguageHeader.Field(other.Document, name)).FirstOrDefault(value => value is { Length: > 0 }) is { } value)
                {
                    LanguageHeader.SetField(document, name: name, value: value);
                }
            }
        }

        if (_hasKnownRule && exported.Entries.Any(entry => entry.Text.Plural is not null) && LanguageHeader.Field(document, name: LanguageHeader.PluralForms) is null or "")
        {
            LanguageHeader.SetField(document, name: LanguageHeader.PluralForms, value: _pluralRule.Text);
        }

        // The header of the translator replaces what the export wrote. What has no free line becomes a note.
        HashSet<string> ownFields = [with(StringComparer.OrdinalIgnoreCase), .. hasHeader ? LanguageHeader.Fields(document).Select(field => field.Name) : []];
        foreach (LanguageFile guest in guests)
        {
            foreach ((string name, string value) in LanguageHeader.Fields(guest.Document).Where(field => field.Value.Length != 0 && !LanguageHeader.IsOfFormat(field.Name)))
            {
                string present = LanguageHeader.Field(document, name) ?? "";
                if (present.Length == 0 || ownFields.Add(name))
                {
                    LanguageHeader.SetField(document, name: name, value: value);
                    _ = ownFields.Add(name);
                }
                else if (present != value && $" {guest.Name}: {name}: {value}" is var note && !document.EndNotes.Contains(note))
                {
                    document.EndNotes.Add(note);
                }
            }

            document.EndNotes.AddRange(guest.Document.HeaderNotes.Concat(guest.Document.EndNotes).Except(document.EndNotes).Except(document.HeaderNotes));
        }
    }

    // Translation programs want a label where one file has a text twice.
    internal static void LabelSameTexts(List<PoEntry> entries)
    {
        HashSet<(string Text, string? Label)> labels = [.. entries.Where(entry => !entry.IsOld && entry.Text.Label is not null).Select(entry => (entry.Text.Text, entry.Text.Label))];
        HashSet<(string Text, string? Label)> seen = [];
        for (int i = 0; i < entries.Count; i++)
        {
            PoEntry entry = entries[i];
            if (entry.IsOld || seen.Add((entry.Text.Text, entry.Text.Label)))
            {
                continue;
            }

            int meaning = 2;
            while (!labels.Add((entry.Text.Text, $"meaning {meaning}")))
            {
                meaning++;
            }

            string label = $"meaning {meaning}";
            _ = seen.Add((entry.Text.Text, label));
            entries[i] = entry with { Text = entry.Text with { Label = label } };
        }
    }

    [GeneratedRegex("^meaning [0-9]+$")]
    private static partial Regex ToolLabel { get; }

    private sealed class NewEntry(PoEntry entry, int fileIndex, bool isFilled)
    {
        public PoEntry Entry { get; private set; } = entry;
        public int FileIndex { get; } = fileIndex;
        public bool IsFilled { get; private set; } = isFilled;

        public void Fill(PoEntry entry)
        {
            Entry = entry;
            IsFilled = true;
        }
    }

    private sealed class OldEntry(PoEntry entry, string code, string fileName, int index)
    {
        public PoEntry Entry { get; } = entry;
        public string Code { get; } = code;
        public string FileName { get; } = fileName;
        public int Index { get; } = index;

        /// <summary>The file of the export that took the entry, or -1.</summary>
        public int FileIndex { get; set; } = -1;

        public bool IsTaken => FileIndex >= 0;
    }
}
