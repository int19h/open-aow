using System.Reflection;
using Aow.AppIcon;
using static SDL.SDL3;

namespace Aow.Platform;

/// <summary>
/// The SDL application id. It matches the macOS bundle identifier and the Linux desktop file name.
/// </summary>
internal static class SdlApplication
{
    public static Version? Version => Assembly.GetEntryAssembly()?.GetName().Version ?? typeof(SdlApplication).Assembly.GetName().Version;

    public static void Apply()
    {
        _ = SDL_SetAppMetadata(ApplicationIdentity.Name, appversion: ApplicationIdentity.VersionText(Version), appidentifier: ApplicationIdentity.Id);
        _ = SDL_SetHint("SDL_APP_ID", value: ApplicationIdentity.Id);
    }
}
