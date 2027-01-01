// Translated from ImageLib.pas.
using Aow.Graphics;
using Aow.Rtl;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.Draw.Images;

// an image library whose image N is the character with code N. FCharacterDistance (pixels
// between two characters), FHeight (the largest image height, set by LoadFromStream),
// FCharCase, FColor, FFontColorPaletteIndex (the entry of the first palette that SetColor sets
// to Color, -1 for none). A character without an image is 5 pixels wide
public sealed partial class ImageLibraryFont(Component? owner) : CustomImageLibrary(owner)
{
    private Color _color;
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Direct readers and writers keep the original stored field.")]
    private int _fontColorPaletteIndex = -1;

    // ImageLib.pas:6291
    public override void LoadFromStream(Stream stream)
    {
        base.LoadFromStream(stream);
        Height = 0;
        int i = 0;
        while (i < Count)
        {
            if (this[i] is { } glyph)
            {
                if (glyph.Height > Height)
                {
                    Height = glyph.Height;
                }
            }

            i += 1;
        }
    }

    // ImageLib.pas:6367
    public int GetTextWidth(string text)
    {
        return CharCase switch
        {
            EditCharCase.Normal => TextWidth(text),
            EditCharCase.LowerCase => TextWidth(LowerCase(text)),
            EditCharCase.UpperCase => TextWidth(UpperCase(text)),
            _ => 0,
        };
    }

    // ImageLib.pas:6378
    public int GetTextHeight(string text)
    {
        string casedText = CharCase switch
        {
            EditCharCase.LowerCase => LowerCase(text),
            EditCharCase.UpperCase => UpperCase(text),
            EditCharCase.Normal or _ => text,
        };
        int height = 0;
        for (int i = 1; i <= casedText.Length; i++)
        {
            int character = Cp1252.Byte(casedText[i - 1]);
            GlyphChoice choice = ChooseGlyph(character);
            if (choice.Image is { } glyph)
            {
                if (glyph.Height > height)
                {
                    height = glyph.Height;
                }
            }
            else
            {
                NoteGlyph(character, text: casedText);
            }
        }

        return height;
    }

    // ImageLib.pas:6399
    public void SetText(int x, int y, string text, in LockedSurface lockedSurface)
    {
        switch (CharCase)
        {
            case EditCharCase.Normal:
                ShowText(x, y, text, lockedSurface);
                break;
            case EditCharCase.LowerCase:
                ShowText(x, y, text: LowerCase(text), lockedSurface);
                break;
            case EditCharCase.UpperCase:
                ShowText(x, y, text: UpperCase(text), lockedSurface);
                break;
            default:
                break;
        }
    }

    // ImageLib.pas:6408
    public void SetTextCentered(int x, int y, string text, in LockedSurface lockedSurface)
    {
        string casedText;
        switch (CharCase)
        {
            case EditCharCase.Normal:
                x -= TextWidth(text) >>> 1;
                ShowText(x, y, text, lockedSurface);
                break;
            case EditCharCase.LowerCase:
                casedText = LowerCase(text);
                x -= TextWidth(casedText) >>> 1;
                ShowText(x, y, text: casedText, lockedSurface);
                break;
            case EditCharCase.UpperCase:
                casedText = UpperCase(text);
                x -= TextWidth(casedText) >>> 1;
                ShowText(x, y, text: casedText, lockedSurface);
                break;
            default:
                break;
        }
    }

    // ImageLib.pas:6433
    public void SetText(int x, int y, string text, in LockedSurface lockedSurface, SetTextModes mode, in ShowInfo showInfo)
    {
        Drawn?.Invoke(text);
        string casedText = CharCase switch
        {
            EditCharCase.LowerCase => LowerCase(text),
            EditCharCase.UpperCase => UpperCase(text),
            EditCharCase.Normal or _ => text,
        };
        if (mode.Contains(SetTextModes.Center))
        {
            x -= TextWidth(casedText) >>> 1;
        }

        for (int i = 1; i <= casedText.Length; i++)
        {
            int character = Cp1252.Byte(casedText[i - 1]);
            GlyphChoice choice = ChooseGlyph(character);
            if (choice.Image is null)
            {
                NoteGlyph(character, text: casedText);
            }

            x = PlaceGlyph(choice, x, y, lockedSurface, showInfo);
        }
    }

    public int Height { get; private set; }

    [Published]
    public int CharacterDistance { get; set; } = 2;

    [Published]
    public EditCharCase CharCase { get; set; } = EditCharCase.Normal;

    [Published]
    public Color Color { get => _color; set => SetColor(value); }

    [Published]
    public int FontColorPaletteIndex
    {
        get => _fontColorPaletteIndex;
        set
        {
            if (value > 255)
            {
                value = 255;
            }

            if (value < 0)
            {
                value = -1;
            }

            _fontColorPaletteIndex = value;
        }
    }
}
