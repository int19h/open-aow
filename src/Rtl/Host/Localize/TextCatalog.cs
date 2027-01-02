using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Aow.Rtl.Host;
using Microsoft.Extensions.Logging;

namespace Aow.Rtl.Localize;

/// <summary>
/// The texts of one language. A text that it does not have is asked of the next language of its chain, which ends
/// with English (docs/specs/texts.md).
/// </summary>
public sealed class TextCatalog
{
    // A language can use thousands of characters that the fonts do not have. The log names this many.
    private const int LoggedCharactersCount = 40;

    private const string PortPrefix = TextPlace.PortDomain + "/";

    // The entries by their English text, and those of the files that are passed on by the code of it. The rank is the place
    // in the order of all files.
    private readonly Dictionary<string, List<(int Rank, TextEntry Entry)>> _entries = [];
    private readonly Dictionary<string, List<(int Rank, TextEntry Entry)>> _codeEntries = [];
    private readonly ConcurrentDictionary<string, List<(int Rank, TextEntry Entry)>> _found = new();
    private readonly HashSet<(string Text, string Reference)> _missing = [];
    private readonly TextCatalog? _next;
    private readonly string _tag;
    private readonly int _column;
    private readonly PluralRule _pluralRule;

    // The rule for a text with a number that two single translations serve: the one of the strongest file, as for the entries of a file.
    private readonly PluralRule _singleTextsRule;

    /// <param name="entries">The entries, the strongest last.</param>
    /// <param name="next">The language that answers when this one does not.</param>
    /// <param name="tag">The language. Its dictionary of the original answers after the entries of the same place.</param>
    public TextCatalog(IEnumerable<TextEntry> entries, TextCatalog? next = null, string tag = LocalizationLanguage.English)
    {
        _next = next;
        _tag = tag;
        _column = LocalizationLanguage.OwnColumn(tag);
        _pluralRule = PluralRule.Of(tag) ?? PluralRule.OneAndMany;
        SortedSet<int> unknown = [];
        PluralRule? fileRule = null;
        int rank = 0;
        foreach (TextEntry entry in entries)
        {
            rank++;
            fileRule = entry.PluralRule ?? fileRule;
            if (!entry.IsUsed)
            {
                continue;
            }

            Dictionary<string, List<(int Rank, TextEntry Entry)>> target = entry.IsCode ? _codeEntries : _entries;
            if (!target.TryGetValue(entry.Text, out List<(int Rank, TextEntry Entry)>? matches))
            {
                matches = [];
                target.Add(entry.Text, value: matches);
            }

            matches.Add((rank, NarrowTranslation(entry, unknown)));
        }

        _singleTextsRule = fileRule ?? _pluralRule;
        if (unknown.Count != 0)
        {
            HostLog.Warning(RtlHost.Logger, text: UnknownCharacters(tag, unknown));
        }
    }

    public string Translate(string text, TextPlace place, MldDictionary? dictionary = null)
    {
        if (text.Length == 0)
        {
            return text;
        }

        string key = text.Replace("<eol>", newValue: "\n");
        LocalizationRuntime.Recorder?.Invoke(key, place);
        if (LocalizationRuntime.Substitute is { } substitute)
        {
            return substitute(key);
        }

        for (TextCatalog? catalog = this; catalog is not null; catalog = catalog._next)
        {
            (string? near, string? far) = catalog.Find(key, place: place);
            string? original = near is null && dictionary is not null && dictionary.Language == catalog._column ? dictionary.Lookup(text, place: place) : null;
            if ((near ?? original ?? far) is { } translation)
            {
                return translation;
            }

            if (catalog == this && _next is not null)
            {
                NoteMissing(key, place: place);
            }
        }

        return text;
    }

    /// <summary>
    /// The form of a text for a number. An entry of this language with forms comes first. Without one the two texts are
    /// looked up as single ones, so the dictionaries of the original serve such a text too. The rule of the language that
    /// answers chooses between them.
    /// </summary>
    /// <param name="count">The number in the text, or null when the game does not know it.</param>
    public string Plural(string singular, string plural, long? count, TextPlace place, MldDictionary? dictionary = null)
    {
        string english = new PluralText(singular, Plural: plural).English(count);
        string singularKey = singular.Replace("<eol>", newValue: "\n");
        string pluralKey = plural.Replace("<eol>", newValue: "\n");
        if (LocalizationRuntime.Recorder is { } recorder)
        {
            recorder(singularKey, place);
            recorder(pluralKey, place);
        }

        if (LocalizationRuntime.Substitute is { } substitute)
        {
            return substitute(count == 1 ? singularKey : pluralKey);
        }

        for (TextCatalog? catalog = this; catalog is not null; catalog = catalog._next)
        {
            bool isSingular = catalog.TakesSingular(singular, plural, count);
            string key = isSingular ? singularKey : pluralKey;
            (string? nearForm, string? farForm) = catalog.Find(singularKey, place: place, isPlural: true, count: count);
            (string? near, string? far) = nearForm is not null ? (null, null) : catalog.Find(key, place: place);
            string? original = (nearForm ?? near) is null && dictionary is not null && dictionary.Language == catalog._column ? dictionary.Lookup(isSingular ? singular : plural, place: place) : null;
            if ((nearForm ?? near ?? original ?? farForm ?? far) is { } translation)
            {
                return translation;
            }

            if (catalog == this && _next is not null)
            {
                NoteMissing(key, place: place);
            }
        }

        return english;
    }

    // The counts that have the form of 1 take the text for 1, such as 0 in French. A text that says "1" in words has one value
    // less than the other, and it is right for no other count. A count that the game does not know takes the text for several.
    private bool TakesSingular(string singular, string plural, long? count)
        => count == 1 || (count is not null && _singleTextsRule.FormOf(count) == _singleTextsRule.FormOf(1) && singular.Count('%') == plural.Count('%'));

    /// <summary>The answer of this language alone for a text that the port added, or null.</summary>
    internal string? OwnPortText(string text)
    {
        // A text of the port that only another domain has is no answer.
        (string? near, string? far) = Find(text, place: new(TextPlace.PortDomain), ownDomainOnly: true);
        return near ?? far;
    }

    /// <summary>Whether this language alone has an answer for a text at a place, as the files name it.</summary>
    /// <param name="plural">The text for several things when the text has forms. Two single translations answer for it too.</param>
    internal bool Answers(string text, string reference, string? plural = null)
    {
        string[] parts = reference.Split('/', count: 2);
        TextPlace place = new(parts[0], Form: parts.Length == 1 ? null : parts[1]);
        return (plural is not null && HasAnswer(Find(text, place: place, isPlural: true, count: null)))
            || (HasAnswer(Find(text, place: place)) && (plural is null || HasAnswer(Find(plural, place: place))));

        static bool HasAnswer((string? Near, string? Far) answer) => (answer.Near ?? answer.Far) is not null;
    }

    // Near is an entry of the same place, or else one for the whole domain. An entry without a place serves every domain.
    // Far is an entry of another place of the domain, or else of another domain. The dictionary of the original comes
    // before it, because such an entry is written for that other place. An entry of a port text does not serve another
    // domain: the name of the language stands at the word "English", and that is no translation of the word on a map.
    private (string? Near, string? Far) Find(string key, TextPlace place, bool ownDomainOnly = false, bool isPlural = false, long? count = null)
    {
        if (Matches(key) is not { } matches)
        {
            return (null, null);
        }

        // A later entry wins within a level. An earlier exact place still beats a later domain.
        string exact = place.Reference;
        string prefix = place.Domain + "/";
        string? domain = null;
        string? neighbor = null;
        string? elsewhere = null;
        for (int index = matches.Count - 1; index >= 0; index--)
        {
            TextEntry entry = matches[index].Entry;
            if ((entry.Plural is not null) != isPlural || entry.Answer(count, rule: _pluralRule) is not { } answer)
            {
                continue;
            }

            if (entry.References.IsEmpty)
            {
                domain ??= answer;
                continue;
            }

            bool servesElsewhere = true;
            foreach (string reference in entry.References)
            {
                if (reference == exact)
                {
                    return (answer, null);
                }

                if (reference == place.Domain)
                {
                    domain ??= answer;
                }
                else if (reference.AsSpan().StartsWith(prefix))
                {
                    neighbor ??= answer;
                }

                servesElsewhere &= reference != TextPlace.PortDomain && !reference.AsSpan().StartsWith(PortPrefix);
            }

            if (servesElsewhere)
            {
                elsewhere ??= answer;
            }
        }

        return (domain, neighbor ?? (ownDomainOnly ? null : elsewhere));
    }

    // A file with codes answers like one with texts. The code of a text is computed once, and only for a language that has
    // such a file.
    private List<(int Rank, TextEntry Entry)>? Matches(string key)
    {
        return _codeEntries.Count == 0 ? _entries.GetValueOrDefault(key) : _found.GetOrAdd(key, valueFactory: Merge);

        List<(int Rank, TextEntry Entry)> Merge(string text)
            => [.. _entries.GetValueOrDefault(text, defaultValue: []).Concat(_codeEntries.GetValueOrDefault(TextCode.Of(text), defaultValue: [])).OrderBy(match => match.Rank)];
    }

    // The list of what a translator still has to do. Each text comes once for each place. Many labels of the forms hold
    // only number signs or a number until the game fills them.
    private void NoteMissing(string key, TextPlace place)
    {
        if (!RtlHost.Logger.IsEnabled(LogLevel.Debug) || !key.Any(char.IsLetter))
        {
            return;
        }

        string reference = place.Reference;
        lock (_missing)
        {
            if (!_missing.Add((key, reference)))
            {
                return;
            }
        }

        HostLog.MissingText(RtlHost.Logger, tag: _tag, reference: reference, text: key.Replace("\n", newValue: "\\n"));
    }

    private static TextEntry NarrowTranslation(TextEntry entry, SortedSet<int> unknown)
        => entry.Plural is not null ? entry with { PluralTranslations = [.. entry.PluralTranslations.Select(form => Ascii.IsValid(form) ? form : Narrow(form, unknown))] }
            : Ascii.IsValid(entry.Translation) ? entry : entry with { Translation = Narrow(entry.Translation, unknown) };

    // The fonts have the characters of Windows code page 1252. Any other character shows as a question mark.
    private static string Narrow(string translation, SortedSet<int> unknown)
    {
        StringBuilder narrowed = new(translation.Length);
        foreach (Rune rune in UnicodeFormC.Fold(translation).EnumerateRunes())
        {
            string character = rune.ToString();
            if (character.Length == 1 && Cp1252.IsMapped(character[0]))
            {
                _ = narrowed.Append(character);
            }
            else
            {
                _ = narrowed.Append('?');
                _ = unknown.Add(rune.Value);
            }
        }

        return narrowed.ToString();
    }

    private static string UnknownCharacters(string tag, SortedSet<int> unknown)
    {
        string list = string.Join(separator: ", ", values: unknown.Take(LoggedCharactersCount)
            .Select(code => string.Create(CultureInfo.InvariantCulture, handler: $"{char.ConvertFromUtf32(code)} (U+{code:X4})")));
        string rest = unknown.Count > LoggedCharactersCount ? $" and {unknown.Count - LoggedCharactersCount} more" : "";
        return $"The fonts of the game do not have these characters of the language {tag}, and the game shows each one as a question mark: {list}{rest}.";
    }
}
