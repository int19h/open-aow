using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;

namespace Aow.Game.Text;

/// <summary>The languages that the settings offer.</summary>
internal static class LanguageList
{
    private static readonly string[] s_originalTags = ["de", "fr", "it", "es"];

    /// <summary>
    /// English, the languages whose dictionary is installed, and every language with a file in the language folders.
    /// A language without a name for itself shows its tag.
    /// </summary>
    internal static IReadOnlyList<LanguageChoice> Read()
    {
        string folder = LocalizationRuntime.TextFolder;
        SortedSet<string> found = [with(LocalizationLanguage.TagComparer)];
        foreach (RtlFileEntry entry in Folders(folder))
        {
            if (LocalizationLanguage.IsTag(entry.Name) && LanguageFiles.Paths(entry.Name, folder).Count != 0)
            {
                _ = found.Add(entry.Name);
            }
        }

        List<string> tags = [LocalizationLanguage.English];
        string dictionary = DelphiPaths.Combine(DelphiPaths.Combine(DelphiPaths.ExtractFileDir(folder), name: "Dict"), name: "ResStr.mld");
        if (RtlHost.Files.FileExists(dictionary))
        {
            tags.AddRange(s_originalTags);
        }

        tags.AddRange(found.Where(tag => !tags.Contains(tag, comparer: LocalizationLanguage.TagComparer)));
        return [.. tags.Select(tag => new LanguageChoice(tag, Name: Name(tag, folder)))];
    }

    private static IEnumerable<RtlFileEntry> Folders(string folder)
    {
        try
        {
            return RtlHost.Files.FindEntries(DelphiPaths.Combine(folder, name: "*.*"), attributes: DelphiFiles.FileAttributeDirectory)
                .Where(entry => (entry.Attribute & DelphiFiles.FileAttributeDirectory) != 0);
        }
        catch (Exception error) when (LanguageFiles.IsFileFailure(error))
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            return [];
        }
    }

    // The list needs one text of each language. A file without the word in it is not read as a whole.
    private static string Name(string tag, string folder)
    {
        List<TextEntry> entries = [.. EmbeddedTexts.Entries(tag)];
        foreach (string path in LanguageFiles.Paths(tag, folder))
        {
            try
            {
                if (HoldsName(path))
                {
                    entries.AddRange(LanguageFiles.ReadFile(path, file: path).Entries);
                }
            }
            catch (Exception error) when (LanguageFiles.IsFileFailure(error))
            {
                // The game names the broken files of its own language when it starts.
                HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            }
        }

        return new TextCatalog(entries.Where(entry => entry.Text == PortText.LanguageName), tag: tag).OwnPortText(PortText.LanguageName)
            ?? (LocalizationLanguage.TagComparer.Equals(tag, LocalizationLanguage.English) ? PortText.LanguageName : tag);
    }

    private static bool HoldsName(string path)
    {
        using Stream stream = RtlHost.Files.Open(path, mode: FileOpenMode.Read);
        using MemoryStream copy = new();
        stream.CopyTo(copy);
        return copy.GetBuffer().AsSpan(0, length: (int)copy.Length).IndexOf("\"English\""u8) >= 0;
    }
}
