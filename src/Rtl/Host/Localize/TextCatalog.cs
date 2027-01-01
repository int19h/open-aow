namespace Aow.Rtl.Localize;

/// <summary>One language, with English as the last source after the installed dictionary.</summary>
public sealed class TextCatalog
{
    private readonly Dictionary<string, List<TextEntry>> _entries = [];
    private readonly TextCatalog? _english;

    public TextCatalog(IEnumerable<TextEntry> entries, TextCatalog? english = null)
    {
        _english = english;
        foreach (TextEntry entry in entries)
        {
            if (entry.Plural is not null || entry.Translation.Length == 0 || entry.Flags.Contains("fuzzy"))
            {
                continue;
            }

            if (!_entries.TryGetValue(entry.Text, out List<TextEntry>? matches))
            {
                matches = [];
                _entries.Add(entry.Text, value: matches);
            }

            matches.Add(entry);
        }
    }

    public string Translate(string text, TextPlace place, MldDictionary? dictionary = null)
    {
        if (text.Length == 0)
        {
            return text;
        }

        string key = text.Replace("<eol>", newValue: "\n");
        return Lookup(key, place: place) ?? dictionary?.Lookup(text, place: place) ?? _english?.Lookup(key, place: place) ?? text;
    }

    private string? Lookup(string key, TextPlace place)
    {
        if (!_entries.TryGetValue(key, out List<TextEntry>? matches))
        {
            return null;
        }

        // Later entries win within a level. An earlier exact place still beats a later domain.
        string exact = place.Reference;
        string prefix = place.Domain + "/";
        string? domain = null;
        for (int index = matches.Count - 1; index >= 0; index--)
        {
            TextEntry entry = matches[index];
            if (entry.References.IsEmpty)
            {
                domain ??= entry.Translation;
            }

            foreach (string reference in entry.References)
            {
                if (reference == exact)
                {
                    return entry.Translation;
                }

                if (reference == place.Domain || reference.AsSpan().StartsWith(prefix))
                {
                    domain ??= entry.Translation;
                }
            }
        }

        return domain;
    }
}
