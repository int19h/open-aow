using System.Collections.Immutable;
using Aow.Formats.Texts;
using Aow.Rtl.Localize;

namespace Aow.ModTool.Texts;

/// <summary>What a merge did with the entries of the translator.</summary>
internal sealed record MergeCounts
{
    public int KeptCount { get; set; }
    public int ToCheckCount { get; set; }
    public int OldCount { get; set; }
    public int UntranslatedCount { get; set; }

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("MergeCounts does not support identity hashing on the game thread (issue 417).");
}

/// <summary>
/// Carries the work of a translator into a new export of the texts. Both are only read. The order of the entries and the
/// files is the one of the export, and a merge of its own result changes nothing (texts.md section 11).
/// </summary>
internal sealed class LanguageMerge
{
    private const string Fuzzy = "fuzzy";

    // "The list has %d lines." and "The list has %0:d lines." are above it, and two names of four letters are below it.
    private const double SameTextLikeness = 0.75;

    private readonly List<OldEntry> _oldEntries = [];
    private readonly Dictionary<string, List<OldEntry>> _oldByCode = [];
    private readonly Dictionary<string, string> _textsByCode = [];
    private readonly LanguageFolder _old;
    private readonly LanguageFolder _export;

    private LanguageMerge(LanguageFolder old, LanguageFolder export)
    {
        _old = old;
        _export = export;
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
        }
    }

    private MergeCounts Counts { get; } = new();

    public static LanguageFolder Merge(LanguageFolder old, LanguageFolder export, out MergeCounts counts)
    {
        LanguageMerge merge = new(old, export);
        counts = merge.Counts;
        return merge.Run();
    }

    private LanguageFolder Run()
    {
        List<(LanguageFile File, List<NewEntry> Entries)> files = [.. _export.Files.Select(file
            => (file, file.Document.Entries.SelectMany(SameText).ToList()))];
        FollowChangedTexts([.. files.SelectMany(file => file.Entries)]);

        List<LanguageFile> results = [];
        for (int i = 0; i < files.Count; i++)
        {
            (LanguageFile file, List<NewEntry> entries) = files[i];
            PoDocument document = new();
            AddHeader(document, file, isFirst: i == 0);
            document.Entries.AddRange(entries.Select(entry => entry.Entry));
            document.Entries.AddRange(OldEntriesOf(file.Name, isFirst: i == 0));
            LabelSameTexts(document.Entries);
            results.Add(new(file.Name, document));
            Counts.ToCheckCount += document.Entries.Count(entry => !entry.IsOld && entry.IsFuzzy);
            Counts.KeptCount += document.Entries.Count(entry => !entry.IsOld && !entry.IsFuzzy && entry.HasTranslation);
            Counts.UntranslatedCount += document.Entries.Count(entry => !entry.IsOld && !entry.HasTranslation);
            Counts.OldCount += document.Entries.Count(entry => entry.IsOld);
        }

        return new(results);
    }

    // The entries for one text of the export. It becomes several when the translator has different entries for its places.
    private IEnumerable<NewEntry> SameText(PoEntry entry)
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

        if (groups.Count != 0)
        {
            // A place that the translator did not know yet joins the first entry. The order of the places stays.
            HashSet<string> first = [.. groups[0].References, .. unmatched];
            groups[0] = (groups[0].Old, [.. entry.Text.References.Where(first.Contains)]);
            return groups.Select(group =>
            {
                group.Old.IsTaken = true;
                return new NewEntry(Carry(entry with { Text = entry.Text with { References = [.. group.References] } }, old: group.Old.Entry, isToCheck: false), isFilled: true);
            }).ToList();
        }

        // The translator has the text, but only for places elsewhere. The game shows that translation here too until the
        // translator checked it.
        OldEntry? elsewhere = sameText.Where(old => old.Entry.HasTranslation && !old.Entry.IsOld && !IsPortText(old.Entry) && !IsPortText(entry))
            .OrderBy(old => old.Entry.Text.IsUsed).ThenBy(old => old.Index).LastOrDefault();
        if (elsewhere is null)
        {
            return [new(entry, isFilled: false)];
        }

        elsewhere.IsTaken = true;
        return [new(Carry(entry, old: elsewhere.Entry, isToCheck: true), isFilled: true)];
    }

    // The entry that the game takes for the place. One that holds work comes before an empty one, also when the game does
    // not use it yet, and a text that came back finds its old entry.
    private static OldEntry? Best(List<OldEntry> sameText, string? reference)
        => sameText.Select(old => (Old: old, Nearness: Nearness(old.Entry, reference))).Where(candidate => candidate.Nearness > 0)
            .OrderBy(candidate => candidate.Old.Entry.HasWork).ThenBy(candidate => !candidate.Old.Entry.IsOld)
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
        List<OldEntry> goneEntries = [.. _oldEntries.Where(old => !old.IsTaken && old.Entry.HasWork && !_textsByCode.ContainsKey(old.Code))];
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
                .Select(group => (group.First(), i, group.Count(), Likeness(LetterPairs(group.First().Entry.Text.Text), LetterPairs(entry.Text.Text)))));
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
                old.IsTaken = true;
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
        string? previous = !isFuzzy ? null
            : old.PreviousText is { } earlier ? WithText(earlier)
            : isToCheck && text != entry.Text.Text ? text : null;
        string[] ownFlags = [.. old.Text.Flags.Where(flag => flag != Fuzzy && !PublicForm.IsFormat(flag))];
        return entry with
        {
            Text = entry.Text with
            {
                Translation = old.Text.Translation,
                PluralTranslations = old.Text.PluralTranslations,
                Label = old.Text.Label ?? entry.Text.Label,
                Flags = [.. isFuzzy ? [Fuzzy] : Array.Empty<string>(), .. entry.Text.Flags.Union(ownFlags)],
            },
            Notes = old.Notes,
            PreviousText = previous,
            PreviousLabel = previous is null ? null : old.PreviousLabel,
        };
    }

    // What no text of the export took stays at the end of its file. A second entry that says the same as one that was
    // taken holds nothing new.
    private IEnumerable<PoEntry> OldEntriesOf(string fileName, bool isFirst)
        => _oldEntries.Where(old => !old.IsTaken && old.Entry.HasWork && IsFileOf(old.FileName, name: fileName, isFirst))
            .Where(old => !old.Entry.Notes.IsEmpty || old.Entry.IsOld || !_oldByCode[old.Code].Any(other => other.IsTaken && IsSameTranslation(other.Entry.Text, old.Entry.Text)))
            .Select(old => old.Entry with
            {
                Text = old.Entry.Text with { Text = WithText(old.Entry.Text.Text), Plural = old.Entry.Text.Plural is { } plural ? WithText(plural) : null, IsCode = false },
                PreviousText = old.Entry.PreviousText is { } previous ? WithText(previous) : null,
                IsOld = true,
            });

    private static bool IsSameTranslation(TextEntry left, TextEntry right)
        => left.Translation == right.Translation && left.Plural is null && right.Plural is null;

    // A file that the export does not have gives its notes and its old entries to the first one.
    private bool IsFileOf(string oldName, string name, bool isFirst)
        => oldName == name || (isFirst && _export.Files.All(file => file.Name != oldName));

    private string WithText(string text) => TextCode.IsCode(text) ? _textsByCode.GetValueOrDefault(text, defaultValue: text) : text;

    private void AddHeader(PoDocument document, LanguageFile file, bool isFirst)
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

        if (isFirst)
        {
            foreach (PoDocument other in _old.Files.Where(other => _export.Files.All(exportedFile => exportedFile.Name != other.Name)).Select(other => other.Document))
            {
                document.EndNotes.AddRange(other.HeaderNotes.Concat(other.EndNotes).Except(document.EndNotes).Except(document.HeaderNotes));
            }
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

    private sealed class NewEntry(PoEntry entry, bool isFilled)
    {
        public PoEntry Entry { get; private set; } = entry;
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
        public bool IsTaken { get; set; }
    }
}
