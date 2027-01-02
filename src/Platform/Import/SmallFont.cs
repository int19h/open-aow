using System.Collections.Immutable;
using SDL;
using static SDL.SDL3;

namespace Aow.Platform.Import;

/// <summary>
/// The font of 8 by 8 points inside SDL. It is there before any file of the game is. SDL 3.5.0 has the letters of Latin-1 in
/// its font and shows a box for those from <see cref="FirstOwnLetter"/> on, because it compares the letter with the number
/// of its pictures. Those letters are here, from the same font, which is in the public domain.
/// </summary>
internal static unsafe class SmallFont
{
    private const char FirstOwnLetter = '\u00BE';

    // One byte for each row from the top. The lowest bit is the left point.
    private static readonly ImmutableArray<ulong> s_letters =
    [
        0x03C4_63B4_DBAC_E680, 0x0C00_0C06_0333_1E00, 0x0700_1C36_637F_6300, 0x7000_1C36_637F_6300,
        0x1C36_003E_637F_6300, 0x6E3B_003E_637F_6300, 0x631C_3663_7F63_6300, 0x0C0C_001E_333F_3300,
        0x7C36_337F_3333_7300, 0x1E33_0333_1E18_301E, 0x0700_3F06_1E06_3F00, 0x3800_3F06_1E06_3F00,
        0x0C12_3F06_1E06_3F00, 0x3600_3F06_1E06_3F00, 0x0700_1E0C_0C0C_1E00, 0x3800_1E0C_0C0C_1E00,
        0x0C12_001E_0C0C_1E00, 0x3300_1E0C_0C0C_1E00, 0x3F66_6F6F_6666_3F00, 0x3F00_3337_3F3B_3300,
        0x0E00_183C_663C_1800, 0x7000_183C_663C_1800, 0x3C66_183C_663C_1800, 0x6E3B_003E_6363_3E00,
        0xC318_3C66_663C_1800, 0x0036_1C08_1C36_0000, 0x5C36_737B_6F36_1D00, 0x0E00_6666_6666_3C00,
        0x7000_6666_6666_3C00, 0x3C66_0066_6666_3C00, 0x3300_3333_3333_1E00, 0x7000_6666_3C18_1800,
        0x0F06_3E66_663E_060F, 0x001E_331F_331F_0303, 0x0700_1E30_3E33_7E00, 0x3800_1E30_3E33_7E00,
        0x7EC3_3C60_7C66_FC00, 0x6E3B_1E30_3E33_7E00, 0x3300_1E30_3E33_7E00, 0x0C0C_1E30_3E33_7E00,
        0x0000_FE30_FE33_FE00, 0x0000_1E03_031E_301C, 0x0700_1E33_3F03_1E00, 0x3800_1E33_3F03_1E00,
        0x7EC3_3C66_7E06_3C00, 0x3300_1E33_3F03_1E00, 0x0700_0E0C_0C0C_1E00, 0x1C00_0E0C_0C0C_1E00,
        0x3E63_1C18_1818_3C00, 0x3300_0E0C_0C0C_1E00, 0x1B0E_1B30_3E33_1E00, 0x001F_001F_3333_3300,
        0x0007_001E_3333_1E00, 0x0038_001E_3333_1E00, 0x1E33_001E_3333_1E00, 0x6E3B_001E_3333_1E00,
        0x0033_001E_3333_1E00, 0x1818_007E_0018_1800, 0x0060_3C76_7E6E_3C06, 0x0007_0033_3333_7E00,
        0x0038_0033_3333_7E00, 0x1E33_0033_3333_7E00, 0x0033_0033_3333_7E00, 0x0038_0033_333E_301F,
        0x0000_063E_663E_0600, 0x0033_0033_333E_301F,
    ];

    /// <summary>Whether the font has the letter. Another one shows as a box, and the soft hyphen as nothing.</summary>
    public static bool HasLetter(char letter) => letter is (>= ' ' and <= '~') or (>= '\u00A0' and <= '\u00FF' and not '\u00AD');

    /// <summary>Draws one row in the color and the scale of the renderer.</summary>
    public static void Draw(SDL_Renderer* renderer, string text, float x, float y)
    {
        _ = SDL_RenderDebugText(renderer, x, y, str: string.Concat(text.Select(static letter => IsOwn(letter) ? ' ' : letter)));
        for (int i = 0; i < text.Length; i++)
        {
            if (IsOwn(text[i]))
            {
                DrawOwn(renderer, letter: s_letters[text[i] - FirstOwnLetter], x + (i * ImportLayout.LetterSize), y);
            }
        }
    }

    private static bool IsOwn(char letter) => letter is >= FirstOwnLetter and <= '\u00FF';

    private static void DrawOwn(SDL_Renderer* renderer, ulong letter, float x, float y)
    {
        for (int i = 0; i < 64; i++)
        {
            if (((letter >> (((7 - (i / 8)) * 8) + (i % 8))) & 1) != 0)
            {
                SDL_FRect point = new() { x = x + (i % 8), y = y + (i / 8), w = 1, h = 1 };
                _ = SDL_RenderFillRect(renderer, rect: &point);
            }
        }
    }
}
