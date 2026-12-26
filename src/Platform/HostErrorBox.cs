using SDL;
using static SDL.SDL3;

namespace Aow.Platform;

/// <summary>The error box used when the host window is gone. The box has no window of its own.</summary>
public static class HostErrorBox
{
    public static unsafe void Show(string text)
        => _ = SDL_ShowSimpleMessageBox(SDL_MessageBoxFlags.SDL_MESSAGEBOX_ERROR, title: "OpenAoW", message: text, window: null);
}
