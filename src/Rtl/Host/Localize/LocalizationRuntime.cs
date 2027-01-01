using Aow.Rtl.Host;

namespace Aow.Rtl.Localize;

public static class LocalizationRuntime
{
    public const string LanguageKey = "\\Software\\Triumph Studios\\Age of Wonders\\General\\Language";
    private static readonly Dictionary<string, MldDictionary> s_dictionaries = [with(HostNameComparer.OrdinalIgnoreCase)];
    private static readonly Dictionary<int, Lazy<TextCatalog>> s_catalogs = [];
    private static readonly TextCatalog s_empty = new([]);

    internal static void Install(string tag, Func<IEnumerable<TextEntry>> load)
    {
        int column = LocalizationLanguage.Column(LocalizationLanguage.FromTag(tag));
        s_catalogs[column] = new(() => new TextCatalog(load(), english: column == 1 ? null : Catalog(1)));
    }

    internal static TextCatalog Catalog(int column)
        => s_catalogs.GetValueOrDefault(column == 0 ? 1 : column)?.Value ?? s_empty;

    public static string TranslatePortText(string text)
        => Catalog(ReadLanguage(RtlHost.Settings)).Translate(text, place: new("OpenAoW"));

    public static string StartupDirectory { get; set; } = "";

    public static int ReadLanguage(ISettingsStore? settings)
        => settings?.Read(LanguageKey) is int value && value is >= 2 and <= 5 ? LocalizationLanguage.Column(value) : 1;

    public static MldDictionary Dictionary(string name, int? language = null)
    {
        string directory = StartupDirectory.Length == 0 ? RtlHost.Files.CurrentDirectory : StartupDirectory;
        string path = DelphiPaths.Combine(directory, name: $"Dict\\{name}.mld");
        string key = RtlHost.Files.ExpandPath(path);
        if (!s_dictionaries.TryGetValue(key, out MldDictionary? dictionary))
        {
            dictionary = new();
            dictionary.SetLanguage(language ?? ReadLanguage(RtlHost.Settings));
            dictionary.Open(path);
            s_dictionaries.Add(key, dictionary);
        }
        else if (dictionary.Language != (language ?? ReadLanguage(RtlHost.Settings)))
        {
            dictionary.SetLanguage(language ?? ReadLanguage(RtlHost.Settings));
        }

        return dictionary;
    }

    public static void ClearDictionaries()
    {
        foreach (MldDictionary dictionary in s_dictionaries.Values)
        {
            dictionary.Close();
        }

        s_dictionaries.Clear();
    }
}
