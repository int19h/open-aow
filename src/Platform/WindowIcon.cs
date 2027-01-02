using Aow.AppIcon;
using SDL;
using static SDL.SDL3;

namespace Aow.Platform;

/// <summary>The OpenAoW window icon embedded in the platform assembly.</summary>
internal static class WindowIcon
{
    public const string ResourceName = "Aow.Platform.WindowIcon.png";

    public static byte[] PngBytes(bool parchment)
    {
        string resourceName = parchment ? "Aow.Platform.MacWindowIcon.png" : ResourceName;
        using Stream stream = typeof(WindowIcon).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"The build did not embed {resourceName}.");
        using MemoryStream copy = new();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    public static IconBitmap Load(bool parchment = false)
    {
        IconBitmap bitmap = PngImage.Decode(PngBytes(parchment));
        return bitmap.Width == ApplicationIdentity.WindowIconEdge && bitmap.Height == ApplicationIdentity.WindowIconEdge
            ? bitmap
            : throw new InvalidOperationException($"The window icon is {bitmap.Width} by {bitmap.Height}, not {ApplicationIdentity.WindowIconEdge}.");
    }
}

/// <summary>An SDL surface of the window icon. Disposing it frees the surface.</summary>
internal sealed unsafe class IconSurface : IDisposable
{
    /// <summary>
    /// SDL stores bytes R, G, B, A under the name ABGR8888. The RGBA32 alias is that format on a
    /// little-endian machine, and this binding leaves the alias out of the enum.
    /// </summary>
    private const SDL_PixelFormat IconFormat = SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888;

    public SDL_Surface* Surface { get; private set; }

    private IconSurface(SDL_Surface* surface)
    {
        if (surface is null)
        {
            throw new ArgumentNullException(nameof(surface));
        }

        Surface = surface;
    }

    public static IconSurface Create()
    {
        IconBitmap bitmap = WindowIcon.Load(parchment: OperatingSystem.IsMacOS());
        SDL_Surface* surface = SDL_CreateSurface(bitmap.Width, bitmap.Height, format: IconFormat);
        if (surface is null)
        {
            throw new InvalidOperationException($"SDL: {SDL_GetError()}");
        }

        try
        {
            Copy(bitmap, surface);
            return new IconSurface(surface);
        }
        catch
        {
            SDL_DestroySurface(surface);
            throw;
        }
    }

    public void Dispose()
    {
        SDL_Surface* surface = Surface;
        Surface = null;
        if (surface is not null)
        {
            SDL_DestroySurface(surface);
        }
    }

    private static void Copy(IconBitmap bitmap, SDL_Surface* surface)
    {
        if (surface->format != IconFormat || surface->pixels == IntPtr.Zero)
        {
            throw new InvalidOperationException("SDL built an icon surface in an unexpected format.");
        }

        ReadOnlySpan<byte> source = bitmap.Rgba.Span;
        int rowBytes = checked(bitmap.Width * 4);
        if (surface->pitch < rowBytes)
        {
            throw new InvalidOperationException("SDL built an icon surface with a short row.");
        }

        for (int y = 0; y < bitmap.Height; y++)
        {
            int offset = checked(y * surface->pitch);
            source.Slice(y * rowBytes, length: rowBytes).CopyTo(new Span<byte>((byte*)surface->pixels + offset, length: rowBytes));
        }
    }
}
