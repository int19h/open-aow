using Aow.AppIcon;
using SkiaSharp;

namespace Aow.IconTool;

/// <summary>Draws the icon of a save and of a map: a sheet of paper with a folded corner and the icon of the game on it.</summary>
internal static class DocumentIcons
{
    public static void Write(SKBitmap source, string outputDirectory)
    {
        string directory = Path.Combine(outputDirectory, ApplicationIdentity.DocumentIconDirectory);
        _ = Directory.CreateDirectory(directory);
        using SKImage game = SKImage.FromBitmap(source);
        foreach (int edge in ApplicationIdentity.IconEdges)
        {
            SKImageInfo info = new(edge, edge, colorType: SKColorType.Rgba8888, alphaType: SKAlphaType.Premul);
            using SKSurface surface = SKSurface.Create(info) ?? throw new InvalidDataException("The document icon surface failed.");
            surface.Canvas.Clear(SKColors.Transparent);
            surface.Canvas.Scale(edge / 1_024f);
            Draw(surface.Canvas, game);
            using SKImage image = surface.Snapshot();
            using SKData data = image.Encode(SKEncodedImageFormat.Png, quality: 100)
                ?? throw new InvalidDataException($"The document icon encode at {edge} failed.");
            File.WriteAllBytes(Path.Combine(directory, $"{edge}.png"), bytes: data.ToArray());
        }
    }

    // The sizes are those of a picture with 1024 rows.
    private static void Draw(SKCanvas canvas, SKImage game)
    {
        const float Left = 152, Top = 48, Right = 872, Bottom = 976, Fold = 216;
        using SKPath sheet = new();
        sheet.MoveTo(Left, Top);
        sheet.LineTo(Right - Fold, Top);
        sheet.LineTo(Right, Top + Fold);
        sheet.LineTo(Right, Bottom);
        sheet.LineTo(Left, Bottom);
        sheet.Close();
        using SKPath corner = new();
        corner.MoveTo(Right - Fold, Top);
        corner.LineTo(Right, Top + Fold);
        corner.LineTo(Right - Fold, Top + Fold);
        corner.Close();
        using SKPaint paper = new() { Color = new SKColor(0xFF_FD_FB_F5), IsAntialias = true };
        using SKPaint back = new() { Color = new SKColor(0xFF_D9_D1_BD), IsAntialias = true };
        using SKPaint line = new() { Color = new SKColor(0xFF_8C_82_6B), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 16, StrokeJoin = SKStrokeJoin.Round };
        canvas.DrawPath(sheet, paint: paper);
        canvas.DrawPath(corner, paint: back);
        canvas.DrawPath(sheet, paint: line);
        canvas.DrawPath(corner, paint: line);
        canvas.DrawImage(game, dest: new SKRect(232, 336, 792, 896), sampling: new SKSamplingOptions(SKFilterMode.Linear, mipmap: SKMipmapMode.Linear));
    }
}
