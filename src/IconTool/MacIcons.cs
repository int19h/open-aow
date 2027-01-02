using Aow.AppIcon;
using SkiaSharp;

namespace Aow.IconTool;

/// <summary>Rounds the shared parchment picture for macOS versions that display the icon as supplied.</summary>
internal static class MacIcons
{
    public static void Write(string outputDirectory)
    {
        string directory = Path.Combine(outputDirectory, ApplicationIdentity.MacIconDirectory);
        _ = Directory.CreateDirectory(directory);
        using SKImage parchment = SKImage.FromEncodedData(Path.Combine(outputDirectory, "ios.png"))
            ?? throw new InvalidDataException("The parchment icon was not generated.");

        foreach (int edge in AppleIcon.Edges)
        {
            SKImageInfo info = new(edge, edge, colorType: SKColorType.Rgba8888, alphaType: SKAlphaType.Premul);
            using SKSurface surface = SKSurface.Create(info) ?? throw new InvalidDataException("The Mac icon surface failed.");
            float inset = edge * (100f / 1_024);
            float radius = edge * (184f / 1_024);
            SKRect bounds = new(inset, inset, edge - inset, edge - inset);
            using SKRoundRect shape = new(bounds, xRadius: radius, yRadius: radius);
            surface.Canvas.Clear(SKColors.Transparent);
            surface.Canvas.ClipRoundRect(shape, antialias: true);
            surface.Canvas.DrawImage(parchment, dest: bounds,
                sampling: new SKSamplingOptions(SKFilterMode.Linear, mipmap: SKMipmapMode.Linear));
            using SKImage image = surface.Snapshot();
            using SKData data = image.Encode(SKEncodedImageFormat.Png, quality: 100)
                ?? throw new InvalidDataException($"The Mac icon encode at {edge} failed.");
            File.WriteAllBytes(Path.Combine(directory, $"{edge}.png"), bytes: data.ToArray());
        }
    }
}
