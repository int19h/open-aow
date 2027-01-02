namespace Aow.Game.Host;

/// <summary>The player's video choice. The host fits the scale to the current output without changing this preference.</summary>
public readonly record struct VideoSettings(int Scale, bool Fullscreen);

/// <summary>One scale and the image and window sizes it gives on the current output.</summary>
public readonly record struct VideoScaleChoice(int Scale, int Width, int Height, int WindowWidth, int WindowHeight);

public static class VideoScale
{
    public const int MobileMinimumWidth = 640;
    public const int MobileMinimumHeight = 320;

    public static IReadOnlyList<VideoScaleChoice> Choices(int outputWidth, int outputHeight, int desktopWidth, int desktopHeight, int minimumWidth, int minimumHeight, bool fullscreen)
    {
        int largest = fullscreen
            ? LargestFit(outputWidth, outputHeight, minimumWidth, minimumHeight)
            : LargestFit(desktopWidth, desktopHeight, minimumWidth, minimumHeight);
        List<VideoScaleChoice> choices = [];
        for (int scale = 1; scale <= largest; scale++)
        {
            int windowWidth = fullscreen ? outputWidth : Math.Max(outputWidth, minimumWidth * scale);
            int windowHeight = fullscreen ? outputHeight : Math.Max(outputHeight, minimumHeight * scale);
            choices.Add(new VideoScaleChoice(scale, windowWidth / scale, windowHeight / scale, windowWidth, windowHeight));
        }

        return choices;
    }

    public static (int Width, int Height) NormalizeLegacySize(int? width, int? height, int minimumWidth, int minimumHeight, bool fullscreen)
    {
        (int normalizedWidth, int normalizedHeight) = width is int validWidth && height is int validHeight && validWidth > 0 && validHeight > 0
            ? (validWidth, validHeight)
            : (640, 480);
        return fullscreen
            ? (normalizedWidth, normalizedHeight)
            : (Math.Max(minimumWidth, normalizedWidth), Math.Max(minimumHeight, normalizedHeight));
    }

    public static VideoSettings FromLegacySize(int? width, int? height, int desktopWidth, int desktopHeight, int minimumWidth, int minimumHeight, bool fullscreen)
    {
        (int normalizedWidth, int normalizedHeight) = NormalizeLegacySize(width, height, minimumWidth, minimumHeight, fullscreen);
        if (!fullscreen)
        {
            return new VideoSettings(Scale: 1, Fullscreen: false);
        }

        IReadOnlyList<VideoScaleChoice> choices = Choices(desktopWidth, desktopHeight, desktopWidth, desktopHeight, minimumWidth, minimumHeight, fullscreen: true);
        VideoScaleChoice nearest = choices[0];
        long nearestDistance = Distance(normalizedWidth, normalizedHeight, choice: nearest);
        foreach (VideoScaleChoice choice in choices.Skip(1))
        {
            long distance = Distance(normalizedWidth, normalizedHeight, choice);
            if (distance < nearestDistance)
            {
                nearest = choice;
                nearestDistance = distance;
            }
        }

        return new VideoSettings(nearest.Scale, fullscreen);
    }

    public static int Fit(int preferredScale, int outputWidth, int outputHeight, int minimumWidth, int minimumHeight)
        => Math.Clamp(LargestFit(outputWidth, outputHeight, minimumWidth, minimumHeight), 1, preferredScale);

    private static int LargestFit(int outputWidth, int outputHeight, int minimumWidth, int minimumHeight)
        => Math.Max(1, Math.Min(outputWidth / minimumWidth, outputHeight / minimumHeight));

    private static long Distance(int width, int height, VideoScaleChoice choice)
    {
        long widthDistance = (long)width - choice.Width;
        long heightDistance = (long)height - choice.Height;
        return (widthDistance * widthDistance) + (heightDistance * heightDistance);
    }
}
