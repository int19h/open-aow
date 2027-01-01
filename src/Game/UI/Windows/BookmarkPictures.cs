using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Graphics;
using Aow.Rtl;

namespace Aow.Game.UI.Windows;

/// <summary>
/// The bookmarks of a book turned to its sides, for a small image (issue 778). They hang down from the lower edge
/// of the book in the pictures of the game. The libraries here hold the same pictures under the same numbers, turned by a
/// quarter so that the dark end is at the pages.
/// </summary>
internal sealed class BookmarkPictures(InterfaceImageLibrary upright)
{
    private const int First = 7;
    private const int Last = 24;

    // The check mark and the man read wrong when they lie on their side. The other symbols look the same.
    private static bool KeepsSymbolUpright(int index) => index is (>= 10 and <= 12) or (>= 22 and <= 24);

    // The circle around the symbol, in the picture of the game. It fades out in the last pixels, and it ends at the
    // seams of the ribbon.
    private const int SymbolX = 21;
    private const int SymbolY = 42;
    private const int SymbolRadius = 13;
    private const int SymbolFade = 3;
    private const int SeamDistance = 10;

    // No bookmark has a pixel of this color, so it marks the pixels beside the ribbon.
    private static readonly Color s_transparent = new(255, 0, 255);

    /// <summary>The bookmarks for the left side of the book.</summary>
    public InterfaceImageLibrary Left => field ??= Turn(isToLeft: true);

    /// <summary>The bookmarks for the right side of the book.</summary>
    public InterfaceImageLibrary Right => field ??= Turn(isToLeft: false);

    private InterfaceImageLibrary Turn(bool isToLeft)
    {
        InterfaceImageLibrary turned = new(owner: null);
        for (int index = First; index <= Last; index++)
        {
            if (ImageDraw.Optional(upright, index: index) is { } picture)
            {
                turned.SetImage(index, image: Turn(picture, isToLeft: isToLeft, keepsSymbolUpright: KeepsSymbolUpright(index)));
            }
        }

        return turned;
    }

    private static Sprite16 Turn(LibraryImage picture, bool isToLeft, bool keepsSymbolUpright)
    {
        int width = picture.Height;
        int height = picture.Width;
        int transparent = PixelFormats.Color2PixelInfo(s_transparent, pixelFormatId: PixelFormat.Rgb565, palette: null);
        DataSurface source = new(picture.Width, picture.Height, pixelFormatId: PixelFormat.Rgb565, palette: null);
        DataSurface target = new(width, height, pixelFormatId: PixelFormat.Rgb565, palette: null);
        _ = source.Clear(s_transparent);
        LockedSurface sourceSurface = source.Lock().SurfaceOrDefault;
        LockedSurface targetSurface = target.Lock().SurfaceOrDefault;
        try
        {
            picture.Show(0, 0, lockedSurface: sourceSurface);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int pixel = isToLeft ? Pixel(sourceSurface, y, width - 1 - x) : Pixel(sourceSurface, height - 1 - y, x);
                    if (keepsSymbolUpright && pixel != transparent)
                    {
                        // The middle of the symbol moves with the ribbon. The pixels around it keep their places to it.
                        int right = x - (isToLeft ? width - 1 - SymbolY : SymbolY);
                        int down = y - (isToLeft ? SymbolX : height - 1 - SymbolX);
                        pixel = Mix(pixel, symbol: SymbolPixel(sourceSurface, right, down, transparent), share: SymbolShare(right, down));
                    }

                    targetSurface.View().UInt16((y * targetSurface.Pitch) + (x * 2), value: pixel);
                }
            }

            Sprite16 sprite = new(owner: null);
            _ = sprite.GrabImage(targetSurface, rectangle: new Rect(0, 0, width, height), grabInfo: new GrabInfo { TransparentPixel = transparent });
            return sprite;
        }
        finally
        {
            _ = target.Unlock();
            _ = source.Unlock();
        }
    }

    private static int Pixel(in LockedSurface surface, int x, int y) => surface.View().UInt16((y * surface.Pitch) + (x * 2));

    // Nothing where the ribbon of the original ends inside the circle.
    private static int? SymbolPixel(in LockedSurface surface, int right, int down, int transparent)
    {
        int x = SymbolX + right;
        int y = SymbolY + down;
        return x >= 0 && x < surface.Width && y >= 0 && y < surface.Height && Pixel(surface, x, y) is var pixel && pixel != transparent
            ? pixel
            : null;
    }

    // How much of the upright picture shows, from 0 beside the circle to 1 inside it.
    private static double SymbolShare(int right, int down)
        => Math.Abs(right) > SeamDistance ? 0 : Math.Clamp((SymbolRadius + 0.5 - Math.Sqrt((right * right) + (down * down))) / SymbolFade, 0, 1);

    private static int Mix(int ribbon, int? symbol, double share)
    {
        return symbol is { } pixel ? (Channel(11, mask: 0b1_1111) << 11) | (Channel(5, mask: 0b11_1111) << 5) | Channel(0, mask: 0b1_1111) : ribbon;

        int Channel(int shift, int mask)
            => (int)Math.Round((((pixel >> shift) & mask) * share) + (((ribbon >> shift) & mask) * (1 - share)));
    }
}
