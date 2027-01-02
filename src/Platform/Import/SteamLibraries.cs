using System.Text.RegularExpressions;

namespace Aow.Platform.Import;

/// <summary>
/// The folders of an application in the libraries of Steam. <c>steamapps/libraryfolders.vdf</c> names the libraries, and a
/// library that holds the application has <c>steamapps/appmanifest_NUMBER.acf</c> with the name of its folder.
/// </summary>
internal static partial class SteamLibraries
{
    private const string ApplicationsFolder = "steamapps";

    public static IEnumerable<string> GameFolders(string steam, string application)
    {
        foreach (string library in Libraries(steam))
        {
            string applications = Path.Combine(library, ApplicationsFolder);
            foreach ((int depth, string key, string value) in Values(Path.Combine(applications, $"appmanifest_{application}.acf")))
            {
                if (depth == 1 && key.Equals("installdir", comparisonType: StringComparison.OrdinalIgnoreCase))
                {
                    yield return Path.Combine(applications, "common", value);
                }
            }
        }
    }

    // The folder of Steam is a library too. An old list has the path right behind the number of the library.
    private static IEnumerable<string> Libraries(string steam)
        => Values(Path.Combine(steam, ApplicationsFolder, "libraryfolders.vdf"))
            .Where(static entry => entry.Depth == 1 ? entry.Key.All(char.IsAsciiDigit) : entry.Depth == 2 && entry.Key.Equals("path", comparisonType: StringComparison.OrdinalIgnoreCase))
            .Select(static entry => entry.Value)
            .Prepend(steam);

    // A file is a tree of "key" "value" and "key" { ... }. A file that is not there or cannot be read has no values.
    private static IEnumerable<(int Depth, string Key, string Value)> Values(string path)
    {
        string text;
        try
        {
            text = File.Exists(path) ? File.ReadAllText(path) : "";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        int depth = 0;
        string? key = null;
        foreach (Match token in Token().Matches(text))
        {
            if (token.Value is "{" or "}")
            {
                depth += token.Value == "{" ? 1 : -1;
                key = null;
                continue;
            }

            string word = Escape().Replace(token.Groups[1].Value, replacement: "$1");
            if (key is null)
            {
                key = word;
                continue;
            }

            yield return (depth, key, word);
            key = null;
        }
    }

    [GeneratedRegex("""
        "((?:[^"\\]|\\.)*)"|[{}]
        """, RegexOptions.IgnorePatternWhitespace | RegexOptions.Singleline)]
    private static partial Regex Token();

    [GeneratedRegex(@"\\(.)", RegexOptions.Singleline)]
    private static partial Regex Escape();
}
