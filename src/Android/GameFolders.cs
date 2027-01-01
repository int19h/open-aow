using Android.Content;
using Aow.Rtl;

namespace Aow.Mobile;

internal static class GameFolders
{
    /// <summary>The application's own folder on shared storage. A computer reaches it over USB, and it needs no permission.</summary>
    public static string Root(Context context)
        => context.GetExternalFilesDir(null)?.AbsolutePath
            ?? context.FilesDir?.AbsolutePath
            ?? throw new InvalidOperationException("Android gave the application no folder.");

    /// <summary>
    /// Whether the player can reach <see cref="Root"/>. A device without shared storage has the closed storage of the
    /// application there, and then no message names a full path. Each activity calls this before its first message.
    /// </summary>
    public static void ChooseWhatThePlayerSees(Context context)
    {
        if (context.GetExternalFilesDir(null) is null)
        {
            RtlHost.ChoosePlayerSeesFiles(sees: false, Root(context));
        }
        else
        {
            RtlHost.ChoosePlayerSeesFiles(sees: true);
        }
    }

    public static string Game(string root) => Path.Combine(root, "game");
}
