using System.Text;
using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;

namespace Aow.Game.Text;

/// <summary>The languages that the settings offer.</summary>
internal static class LanguageList
{
    private static readonly string[] s_originalTags = ["de", "fr", "it", "es"];

    // A file that is passed on has the code in place of the word.
    private static readonly string s_nameCode = TextCode.Of(PortText.LanguageName);

    /// <summary>
    /// English, the languages whose dictionary is installed, and every language with a file in the language folders.
    /// A language whose files do not name it has the name of <see cref="LanguageNames"/> or else its tag.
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
            LanguageFiles.NoteUnreadFolder(folder, error);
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
                    entries.AddRange(LanguageFiles.ReadFile(path, file: LanguageFiles.ShownPath(path)).Entries);
                }
            }
            catch (Exception error) when (LanguageFiles.IsFileFailure(error))
            {
                // The player sees the broken files of the running language when the game starts.
                LanguageFiles.NoteUnusedFile(LanguageFiles.ShownPath(path), error);
            }
        }

        return new TextCatalog(entries.Where(entry => entry.Text == (entry.IsCode ? s_nameCode : PortText.LanguageName)), tag: tag).OwnPortText(PortText.LanguageName)
            ?? LanguageNames.Of(tag);
    }

    private static bool HoldsName(string path)
    {
        using Stream stream = RtlHost.Files.Open(path, mode: FileOpenMode.Read);
        using MemoryStream copy = new();
        stream.CopyTo(copy);
        ReadOnlySpan<byte> content = copy.GetBuffer().AsSpan(0, length: (int)copy.Length);
        return HoldsText(content, text: "English"u8) || HoldsText(content, text: Encoding.ASCII.GetBytes(s_nameCode));
    }

    // Translation programs break a long text into parts on lines of their own, and a part can end inside the word.
    private static bool HoldsText(ReadOnlySpan<byte> content, ReadOnlySpan<byte> text)
    {
        const byte Quote = 0x22;
        for (int start = 0; start < content.Length; start++)
        {
            if (content[start] != Quote)
            {
                continue;
            }

            int position = start + 1;
            int matchedCount = 0;
            while (position < content.Length)
            {
                if (matchedCount < text.Length && content[position] == text[matchedCount])
                {
                    matchedCount++;
                    position++;
                }
                else if (content[position] != Quote)
                {
                    break;
                }
                else if (matchedCount == text.Length)
                {
                    return true;
                }
                else
                {
                    // The part ends here. The word goes on only behind the quote that opens the next part.
                    int gapLength = content[(position + 1)..].IndexOfAnyExcept(" \t\r\n"u8);
                    if (gapLength < 0 || content[position + 1 + gapLength] != Quote)
                    {
                        break;
                    }

                    position += gapLength + 2;
                }
            }
        }

        return false;
    }
}
