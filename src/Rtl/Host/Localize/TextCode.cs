using System.Security.Cryptography;
using System.Text;
using Aow.Rtl.Host;

namespace Aow.Rtl.Localize;

/// <summary>
/// The code that stands for an English text in a language file that is passed on. Such a file holds no text of the
/// original game (docs/specs/texts.md section 11).
/// </summary>
public static class TextCode
{
    private const int BytesCount = 8;

    /// <summary>The code of a text as a language file has it, with a line feed for each line break.</summary>
    public static string Of(string text)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        _ = SHA256.HashData(Encoding.UTF8.GetBytes(UnicodeFormC.Fold(text)), destination: hash);
        return $"#{Convert.ToHexStringLower(hash[..BytesCount])}";
    }

    /// <summary>Whether the text has the shape of a code.</summary>
    public static bool IsCode(string text)
        => text.Length == 1 + (2 * BytesCount) && text[0] == '#' && !text.AsSpan(1).ContainsAnyExcept("0123456789abcdef");
}
