using Aow.Rtl.Host;

namespace Aow.Rtl.Localize;

public static class LocalizationRuntime
{
    public const string LanguageKey = "\\Software\\Triumph Studios\\Age of Wonders\\General\\Language";
    private static readonly Dictionary<string, MldDictionary> s_dictionaries = [with(HostNameComparer.OrdinalIgnoreCase)];
    public const string LanguageTagKey = "\\Software\\Triumph Studios\\Age of Wonders\\General\\Language Tag";
    private static readonly Lock s_lock = new();
    private static readonly Dictionary<string, TextCatalog> s_catalogs = [with(LocalizationLanguage.TagComparer)];
    private static readonly SortedSet<string> s_folderTags = [with(LocalizationLanguage.TagComparer)];
    private static readonly List<LanguageFileFault> s_faults = [];
    private static (IFileSystem? Files, string Folder) s_loadedFrom = (null, "");
    private static readonly HashSet<string> s_notedLines = [];
    private static IFileSystem? s_notedFiles;
    private static Running? s_running;
    private static ITextSource? s_source;

    /// <summary>
    /// Receives each text and its place before the lookup, in English and with a line feed for each line break. The tool
    /// for language files collects the texts of a game with it, so its places are those of the game.
    /// </summary>
    internal static Action<string, TextPlace>? Recorder { get; set; }

    /// <summary>
    /// Answers each lookup in place of every file and dictionary. A test marks each text that passes a lookup with it, and
    /// so sees the texts on the screen that pass none.
    /// </summary>
    internal static Func<string, string>? Substitute { get; set; }

    // The texts of another source replace the ones that are read.
    internal static void Install(ITextSource source)
    {
        lock (s_lock)
        {
            s_source = source;
            s_catalogs.Clear();
            s_folderTags.Clear();
        }
    }

    /// <summary>The folder with one folder for each language, as the game names it.</summary>
    public static string TextFolder
        => DelphiPaths.Combine(StartupDirectory.Length == 0 ? RtlHost.Files.CurrentDirectory : StartupDirectory, name: "Text");

    /// <summary>
    /// Whether a language folder of the installed game holds text files. Empty means there is no folder. It stays settable
    /// because the host installs the answer once the game files are in place, and a test installs its own. The folder is
    /// not known when this type loads.
    /// </summary>
    internal static Func<string, bool>? TextFolderHasFiles { get; set; }

    /// <summary>The language of the settings. The tag comes first, and a settings file without one still has the number.</summary>
    public static string ReadTag(ISettingsStore? settings)
        => settings?.Read(LanguageTagKey) is string tag && LocalizationLanguage.IsTag(tag)
            ? tag
            : settings?.Read(LanguageKey) is int languageNumber
                ? LocalizationLanguage.Tag(languageNumber)
                : settings is null or { HasNoSavedLanguage: true }
                    ? FirstStartTag()
                    : LocalizationLanguage.Tag(1);

    /// <summary>
    /// The language of a start that saved none. The import screen, the texts shown before the settings are read, and the
    /// game ask this one function, on each system. It is the language of the device when the port ships it, or when a
    /// folder of the installed game stores that name, and English otherwise. A folder name is compared as on a file system
    /// that tells capital letters apart. Before the game files are installed there is no Text folder, so the answer there
    /// can differ only for a language that the port does not ship.
    /// </summary>
    /// <param name="device">The locale of the device. Empty reads <see cref="LocalizationLanguage.DeviceTag"/>.</param>
    internal static string FirstStartTag(string? device = null)
    {
        string? tag = LocalizationLanguage.TagOf(device ?? LocalizationLanguage.DeviceTag());
        for (; tag is not null; tag = LocalizationLanguage.Next(tag))
        {
            if (LocalizationLanguage.IsShipped(tag) || TextFolderHasFiles?.Invoke(tag) == true)
            {
                return tag;
            }
        }

        return LocalizationLanguage.English;
    }

    /// <summary>
    /// The language of the running game. It is the language of the settings until the player picks another one, and
    /// the picked one starts with the next start of the game.
    /// </summary>
    public static string RunningTag
        => (s_running is { IsKept: true } running && ReferenceEquals(running.Settings, RtlHost.Settings) ? running
            : s_running = new(RtlHost.Settings, Tag: ReadTag(RtlHost.Settings), IsKept: false)).Tag;

    // The language until the host installs the settings.
    internal static void UseUntilSettings(string tag) => s_running = new(Settings: null, tag, IsKept: true);

    /// <summary>The dictionary column of the running language.</summary>
    public static int RunningColumn => LocalizationLanguage.Column(LocalizationLanguage.FromTag(RunningTag));

    /// <summary>Keeps the running language, so that a new language in the settings waits for the next start.</summary>
    public static void KeepRunningLanguage() => s_running = new(RtlHost.Settings, Tag: RunningTag, IsKept: true);

    /// <summary>Whether the running language, or one that answers for it, has a file in a language folder.</summary>
    public static bool HasLanguageFolder
    {
        get
        {
            lock (s_lock)
            {
                _ = Catalog(RunningTag);
                for (string? tag = RunningTag; tag is not null; tag = LocalizationLanguage.Next(tag))
                {
                    if (s_folderTags.Contains(tag))
                    {
                        return true;
                    }
                }

                return false;
            }
        }
    }

    /// <summary>
    /// Writes a warning about a language file. The settings read the files again each time they open, and a line that
    /// the log has already does not come again.
    /// </summary>
    internal static void NoteOnce(string line)
    {
        lock (s_lock)
        {
            if (!ReferenceEquals(s_notedFiles, RtlHost.Files))
            {
                s_notedFiles = RtlHost.Files;
                s_notedLines.Clear();
            }

            if (!s_notedLines.Add(line))
            {
                return;
            }
        }

        HostLog.Warning(RtlHost.Logger, text: line);
    }

    /// <summary>The sentences about language files that were left out or that name another language. Each one comes once.</summary>
    public static IReadOnlyList<string> TakeFaults()
    {
        lock (s_lock)
        {
            LanguageFileFault[] faults = [.. s_faults];
            s_faults.Clear();
            return [.. faults.Select(static fault => fault.Sentence())];
        }
    }

    // A new language has no column. Its game reads the dictionaries in the column of English. The choice of a
    // dictionary column has read the settings, so a single text does not read them again.
    internal static TextCatalog Catalog(int column)
    {
        string tag = s_running is { } running && ReferenceEquals(running.Settings, RtlHost.Settings) ? running.Tag : RunningTag;
        return Catalog(column <= 0 || column == LocalizationLanguage.Column(LocalizationLanguage.FromTag(tag))
            ? tag
            : LocalizationLanguage.Tag(LocalizationLanguage.Setting(column)));
    }

    internal static TextCatalog Catalog(string tag)
    {
        lock (s_lock)
        {
            string folder = TextFolder;
            if (!ReferenceEquals(s_loadedFrom.Files, RtlHost.Files) || s_loadedFrom.Folder != folder)
            {
                s_catalogs.Clear();
                s_folderTags.Clear();
                s_loadedFrom = (RtlHost.Files, folder);
            }

            if (!s_catalogs.TryGetValue(tag, out TextCatalog? catalog))
            {
                TextFiles files = s_source?.Read(tag, folder) ?? new([], HasFolder: false, Faults: []);
                if (files.HasFolder)
                {
                    _ = s_folderTags.Add(tag);
                }

                s_faults.AddRange(files.Faults);
                catalog = new(files.Entries, next: LocalizationLanguage.Next(tag) is { } next ? Catalog(next) : null, tag);
                s_catalogs.Add(tag, value: catalog);
            }

            return catalog;
        }
    }

    public static string StartupDirectory { get; set; } = "";

    /// <summary>The dictionary column of the language in the settings.</summary>
    public static int ReadLanguage(ISettingsStore? settings)
        => LocalizationLanguage.Column(LocalizationLanguage.FromTag(ReadTag(settings)));

    public static MldDictionary Dictionary(string name, int? language = null)
    {
        string directory = StartupDirectory.Length == 0 ? RtlHost.Files.CurrentDirectory : StartupDirectory;
        string path = DelphiPaths.Combine(directory, name: $"Dict\\{name}.mld");
        string key = RtlHost.Files.ExpandPath(path);
        if (!s_dictionaries.TryGetValue(key, out MldDictionary? dictionary))
        {
            dictionary = new();
            dictionary.SetLanguage(language ?? RunningColumn);
            dictionary.Open(path);
            s_dictionaries.Add(key, dictionary);
        }
        else if (dictionary.Language != (language ?? RunningColumn))
        {
            dictionary.SetLanguage(language ?? RunningColumn);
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

    private sealed record class Running(ISettingsStore? Settings, string Tag, bool IsKept)
    {
        // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
        public override int GetHashCode()
            => throw new NotSupportedException("Running does not support identity hashing on the game thread (issue 417).");
    }
}
