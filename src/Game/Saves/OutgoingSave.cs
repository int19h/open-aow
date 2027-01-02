using Aow.Rtl;
using Aow.Rtl.Host;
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

    /// <summary>Deletes what a run that did not end well left here. No save of this run is there yet.</summary>
    public static void Clear(GameEngine engine)
    {
        string folder = Folder(engine);
        foreach (RtlFileEntry entry in RtlHost.Files.Enumerate(folder).ToArray())
        {
            Remove(folder + entry.Name);
        }
    }

    public static void Remove(string path)
    {
        _ = RtlHost.Files.DeleteFile(path);
        _ = RtlHost.Files.RemoveDirectory(path[..path.LastIndexOfAny(['\\', '/'])]);
    }
}
