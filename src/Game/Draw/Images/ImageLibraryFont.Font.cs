using System.Globalization;
using Aow.Graphics;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.Draw.Images;

public sealed partial class ImageLibraryFont
{
    private HashSet<int>? _missingGlyphs;

    // A glyph the font does not hold still takes this width. ImageLib.pas lines 6332, 6363 and 6454.
    private const int MissingGlyphWidth = 5;

    // The warning quotes this many characters, and the mark takes the last three.
    private const int SampleLength = 40;

    // Bytes 145 and 146 are the apostrophe, 147 and 148 the quote, 150 and 151 the hyphen.
    // Byte 133 is the period three times. A byte the font holds keeps its own glyph.
    // While GateSwitches.EmulateOriginalBugs is on, a missing glyph has no plain form.
    private const int EllipsisCode = 133;

    // Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
    private readonly record struct GlyphChoice(LibraryImage? Image, int Repeat)
    {
        public bool Equals(GlyphChoice other)
            => throw new NotSupportedException("GlyphChoice does not support value equality or identity hashing (issue 417).");

        public override int GetHashCode()
            => throw new NotSupportedException("GlyphChoice does not support identity hashing on the game thread (issue 417).");
    }

    // ImageLib.pas:6308 and 6337 store a reference index in an image variable.
    // ChooseGlyph is the one lookup. TextWidth, ShowText, GetTextHeight and SetText with a show
    // info call it. A present glyph is one GetSafe. A missing typographic byte looks up its plain
    // form while the emulation switch is off. Neither path allocates.
    internal int TextWidth(string text)
    {
        int width = 0;
        // IsEmpty reads the null switch as Encode did (strings.md 2.4).
        if (DelphiStrings.IsEmpty(text))
        {
            return width;
        }

        foreach (char character in text)
        {
            int code = Cp1252.Byte(character);
            GlyphChoice choice = ChooseGlyph(code);
            if (choice.Image is null)
            {
                NoteGlyph(code, text: text);
            }

            width += GlyphSpan(choice);
        }
        return width;
    }

    /// <summary>The characters of the text that the font draws as a gap. The space is no such character.</summary>
    internal IEnumerable<char> CharactersWithoutGlyph(string text)
    {
        string casedText = CharCase switch
        {
            EditCharCase.LowerCase => DelphiTextCompare.LowerCase(text),
            EditCharCase.UpperCase => DelphiTextCompare.UpperCase(text),
            EditCharCase.Normal or _ => text,
        };
        return casedText.Where(character => character is not (' ' or '\n' or '\r') && ChooseGlyph(Cp1252.Byte(character)).Image is null).Distinct();
    }

    /// <summary>Receives each text that the font draws. A test looks there for texts without a translation.</summary>
    internal Action<string>? Drawn { get; set; }

    internal void ShowText(int x, int y, string text, in LockedSurface lockedSurface)
    {
        Drawn?.Invoke(text);
        if (DelphiStrings.IsEmpty(text))
        {
            return;
        }

        foreach (char character in text)
        {
            int code = Cp1252.Byte(character);
            GlyphChoice choice = ChooseGlyph(code);
            if (choice.Image is null)
            {
                NoteGlyph(code, text: text);
            }

            x = PlaceGlyph(choice, x, y, lockedSurface);
        }
    }

    private GlyphChoice ChooseGlyph(int code)
    {
        if (GetSafe(code) is { } own)
        {
            return new(own, Repeat: 1);
        }

        int plain = GateSwitches.EmulateOriginalBugs ? 0 : code switch
        {
            145 or 146 => 39,
            147 or 148 => 34,
            150 or 151 => 45,
            EllipsisCode => 46,
            _ => 0,
        };
        LibraryImage? image = plain == 0 ? null : GetSafe(plain);
        return new(image, Repeat: image is not null && code == EllipsisCode ? 3 : 1);
    }

    private int GlyphSpan(GlyphChoice choice)
        => ((choice.Image?.Width ?? MissingGlyphWidth) + CharacterDistance) * choice.Repeat;

    private int GlyphStep(GlyphChoice choice)
        => (choice.Image?.Width ?? MissingGlyphWidth) + CharacterDistance;

    private int PlaceGlyph(GlyphChoice choice, int x, int y, in LockedSurface lockedSurface)
    {
        if (choice.Image is not { } image)
        {
            return x + GlyphStep(choice);
        }

        int step = GlyphStep(choice);
        for (int i = 0; i < choice.Repeat; i++)
        {
            image.Show(x, y, lockedSurface);
            x += step;
        }

        return x;
    }

    private int PlaceGlyph(GlyphChoice choice, int x, int y, in LockedSurface lockedSurface, in ShowInfo showInfo)
    {
        if (choice.Image is not { } image)
        {
            return x + GlyphStep(choice);
        }

        int step = GlyphStep(choice);
        for (int i = 0; i < choice.Repeat; i++)
        {
            image.Show(x, y, lockedSurface, showInfo);
            x += step;
        }

        return x;
    }

    internal void SetColor(Color value)
    {
        if (FontColorPaletteIndex >= 0 && PaletteManager.Palettes.Count != 0)
        {
            LibraryImagePalette palette = PaletteManager.Palettes[0];
            palette.Palette[FontColorPaletteIndex] =
                new((uint)PixelFormats.Color2PixelInfo(value, palette.Palette.PixelFormatId, palette: null));
            palette.RemapPaletteValue?[FontColorPaletteIndex] =
                    new((uint)PixelFormats.Color2PixelInfo(value, palette.RemapPaletteValue.PixelFormatId, palette: null));
        }
        _color = value;
    }

    // A missing space is the 5 pixel gap and is not a miss. The sample keeps accents and replaces a control.
    private void NoteGlyph(int code, string text)
    {
        if (code == ' ' || !(_missingGlyphs ??= []).Add(code))
        {
            return;
        }

        char glyph = Cp1252.Char((byte)code);
        int point = glyph;
        string mark = glyph is >= ' ' and <= '~' and not '\'' and not '"' ? $" '{glyph}'" : "";
        string label = FileName.Length == 0 ? nameof(ImageLibraryFont) : DelphiPaths.ExtractFileName(FileName);
        HostLog.Warning(RtlHost.Logger, text: string.Create(CultureInfo.InvariantCulture, handler: $"{label} has no glyph for U+{point:X4}{mark} (code {code}) in \"{Sample(text)}\"."));
    }

    private static string Sample(string text)
    {
        int keep = text.Length > SampleLength ? SampleLength - "...".Length : text.Length;
        if (keep < text.Length && text[keep - 1] is >= '\uD800' and <= '\uDBFF')
        {
            keep -= 1;
        }

        string cut = keep == text.Length ? text : string.Concat(text.AsSpan(0, length: keep), "...");
        return string.Concat(cut.Select(static character => character is <= '\u001F' or (>= '\u007F' and <= '\u009F') ? '?' : character));
    }
}
