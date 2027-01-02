using System.Globalization;
using System.Runtime.InteropServices;

namespace Aow.Rtl.Localize;

public static class LocalizationLanguage
{
    public const string English = "en";

    /// <summary>A tag is the same in capital and small letters, also as the name of a folder.</summary>
    public static StringComparer TagComparer { get; } = StringComparer.OrdinalIgnoreCase;

    // A saved language is 0 automatic, 1 English, 2 German, 3 French, 4 Spanish, 5 Italian.
    // A dictionary column is 1 English, 2 German, 3 French, 4 Italian, 5 Spanish. Automatic is -1.
    public static int Column(int setting) => setting switch
    {
        0 => -1,
        1 => 1,
        2 => 2,
        3 => 3,
        4 => 5,
        5 => 4,
        _ => 1
    };

    // Spanish and Italian trade places, so the same step leads back.
    internal static int Setting(int column) => column == -1 ? 0 : Column(column);

    // The tag names a saved language. Callers that need a dictionary column pass the result through Column.
    public static int FromTag(string tag) => tag.Split('-', '_')[0].ToLowerInvariant() switch
    {
        "de" => 2,
        "fr" => 3,
        "es" => 4,
        "it" => 5,
        _ => 1
    };

    /// <summary>The tag of a saved language number. Automatic and an unknown number are English.</summary>
    public static string Tag(int setting) => setting switch
    {
        2 => "de",
        3 => "fr",
        4 => "es",
        5 => "it",
        _ => English
    };

    /// <summary>The dictionary column that holds this language itself, or 0. A variant such as <c>de-AT</c> has none.</summary>
    internal static int OwnColumn(string tag)
    {
        int setting = FromTag(tag);
        return TagComparer.Equals(tag, Tag(setting)) ? Column(setting) : 0;
    }

    /// <summary>
    /// The language that answers for a missing text: <c>pt-BR</c> asks <c>pt</c>, and every language asks English.
    /// English asks nobody.
    /// </summary>
    internal static string? Next(string tag)
    {
        int end = tag.LastIndexOfAny(['-', '_']);
        return end > 0 ? tag[..end] : TagComparer.Equals(tag, English) ? null : English;
    }

    /// <summary>
    /// Whether the header of a file names another language than its folder. <c>pt_BR</c> is <c>pt-BR</c>, and a language
    /// and its variant are no contradiction. A header can have a script behind an at sign, such as <c>sr@latin</c>.
    /// </summary>
    internal static bool IsAnother(string? header, string tag)
        => header is { Length: > 0 } && header.Split('@')[0].Split('-', '_').Zip(tag.Split('-', '_')).Any(part => !TagComparer.Equals(part.First, part.Second));

    /// <summary>Whether the text names a language. The name is also the name of a folder.</summary>
    public static bool IsTag(string tag)
        => tag.Length is > 0 and <= 35 && char.IsAsciiLetter(tag[0]) && char.IsAsciiLetterOrDigit(tag[^1])
            && tag.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    /// <summary>The language a test uses as the language of the device. Empty reads the system.</summary>
    internal static string? DeviceTagForTests { get; set; }

    private static readonly string[] s_shipped = ["en", "de", "fr", "es", "it"];

    /// <summary>Whether the port ships this language itself. A region such as <c>de-DE</c> is not one of them.</summary>
    internal static bool IsShipped(string tag) => s_shipped.Contains(tag, comparer: TagComparer);

    /// <summary>The language of the device, as a tag. A test that set <see cref="DeviceTagForTests"/> wins.</summary>
    internal static string DeviceTag()
    {
        if (DeviceTagForTests is { Length: > 0 } forced)
        {
            return forced;
        }

        if (OperatingSystem.IsWindows())
        {
            return (GetUserDefaultUILanguage() & 0b11_1111_1111) switch
            {
                7 => "de",
                12 => "fr",
                10 => "es",
                16 => "it",
                _ => CultureInfo.CurrentUICulture.Name,
            };
        }

        string? tag = Environment.GetEnvironmentVariable("LC_ALL");
        if (string.IsNullOrEmpty(tag))
        {
            tag = Environment.GetEnvironmentVariable("LC_MESSAGES");
        }

        if (string.IsNullOrEmpty(tag))
        {
            tag = Environment.GetEnvironmentVariable("LANG");
        }

        return tag ?? CultureInfo.CurrentUICulture.Name;
    }

    public static int Automatic()
    {
        // A test names the device. The game itself reads the system.
        if (DeviceTagForTests is { Length: > 0 } forced)
        {
            return Column(FromTag(forced));
        }

        int setting;
        if (OperatingSystem.IsWindows())
        {
            setting = (GetUserDefaultUILanguage() & 0b11_1111_1111) switch
            {
                7 => 2,
                12 => 3,
                10 => 4,
                16 => 5,
                _ => 1
            };
        }
        else
        {
            string? tag = Environment.GetEnvironmentVariable("LC_ALL");
            if (string.IsNullOrEmpty(tag))
            {
                tag = Environment.GetEnvironmentVariable("LC_MESSAGES");
            }

            if (string.IsNullOrEmpty(tag))
            {
                tag = Environment.GetEnvironmentVariable("LANG");
            }

            setting = FromTag(tag ?? CultureInfo.CurrentUICulture.Name);
        }

        return Column(setting);
    }

    [DllImport("kernel32.dll")]
    private static extern ushort GetUserDefaultUILanguage();
}
