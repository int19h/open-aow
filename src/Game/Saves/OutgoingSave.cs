using Aow.Rtl;
using static Aow.Rtl.DelphiPaths;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.Saves;

/// <summary>
/// The folder of the saves that leave the game. A file is there from the moment that the game wrote it until the system took
/// it to the place that the player picked. The game does not take its name from such a file.
/// </summary>
internal static class OutgoingSave
{
    private static string Folder(GameEngine engine) => $"{engine.StartupDirectory}Outgoing\\";

    public static string PathFor(GameEngine engine, string name)
    {
        string folder = Folder(engine);
        if (!RtlHost.Files.DirectoryExists(folder))
        {
            _ = RtlHost.Files.CreateDirectory(folder);
        }

        return folder + name;
    }

    public static bool Is(GameEngine engine, string path)
        => CompareText(ExtractFilePath(path), ExpandFileName(Folder(engine)).TrimEnd('\\') + "\\") == 0;

    public static void Remove(string path)
    {
        _ = RtlHost.Files.DeleteFile(path);
        _ = RtlHost.Files.RemoveDirectory(path[..path.LastIndexOfAny(['\\', '/'])]);
    }
}
