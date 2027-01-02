using SDL;
using static SDL.SDL3;

namespace Aow.Platform;

/// <summary>The error box used when the host window is gone. The box has no window of its own.</summary>
public static class HostErrorBox
{
    public static void Show(string text) => _ = TryShow(text);

    /// <summary>Shows the box and waits for the player. The result is false when the system has no place for it.</summary>
    internal static unsafe bool TryShow(string text)
        => SDL_ShowSimpleMessageBox(SDL_MessageBoxFlags.SDL_MESSAGEBOX_ERROR, title: "OpenAoW", message: text, window: null);
}
