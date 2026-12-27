// Translated from ImageLib.pas.
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiTextCompare;
using static Aow.Rtl.RtlHost;

namespace Aow.Game.Draw.Images;

// the libraries a program shares, linked by file name. FSearchPath (upper case, ends with a
// backslash), _diskList, _ownedList
public sealed class ImageLibraryManager : Component
{

    /// <summary>The engine of the pack that owns the manager, which each library it creates takes.</summary>
    internal GameEngine? GameEngine { get; init; }

    // ImageLib.pas:8260
    public ImageLibraryManager(Component? owner) : base(owner)
    {
        DiskList = new ImageLibraryManagerList(this);
        OwnedList = new ImageLibraryManagerList(this);
    }

    // ImageLib.pas:8267
    public override void Dispose()
    {
        Clear();
        DiskList.Dispose();
        OwnedList.Dispose();
        base.Dispose();
    }

    // ImageLib.pas:8275
    public void Clear()
    {
        DiskList.Clear();
        OwnedList.Clear();
    }

    // ImageLib.pas:8281
    public void UnloadImageLibrary(ImageLibraryManagerCategories category)
    {
        if (category.Contains(ImageLibraryManagerCategories.Disk))
        {
            DiskList.UnloadImageLibrary();
        }

        if (category.Contains(ImageLibraryManagerCategories.Owned))
        {
            OwnedList.UnloadImageLibrary();
        }
    }

    // ImageLib.pas:8288
    // { Lists the .ILB files of the search path and of its subdirectories in FDiskList }
    public void ExecutePathSearch(string path)
    {
        void SearchDirectory(string subDirectory)
        {
            foreach (RtlFileEntry entry in Files.FindEntries($"{SearchPath}{subDirectory}*.ilb", attributes: DelphiFiles.FileAttributeAnyFile - DelphiFiles.FileAttributeDirectory))
            {
                _ = DiskList.AddImageLibraryFile(subDirectory + UpperCase(entry.Name));
            }

            DelphiStringList list = [];
            foreach (RtlFileEntry entry in Files.FindEntries($"{subDirectory}*.*", attributes: DelphiFiles.FileAttributeDirectory))
            {
                if ((entry.Attribute & DelphiFiles.FileAttributeDirectory) != 0 && entry.Name != "." && entry.Name != "..")
                {
                    _ = list.Add($"{subDirectory}{UpperCase(entry.Name)}\\");
                }
            }

            for (int i = 0, last = list.Count - 1; i <= last; i++)
            {
                SearchDirectory(list[i]);
            }
        }

        string directory = Files.CurrentDirectory;
        if (!Files.SetCurrentDirectory(path))
        {
            return;
        }

        DiskList.Clear();
        SearchPath = UpperCase(path);
        if (SearchPath[^1] != 92)
        {
            SearchPath += "\\";
        }

        SearchDirectory("");
        if (!Files.SetCurrentDirectory(directory))
        {
            SearchPath = UpperCase(Files.CurrentDirectory);
        }
    }

    // ImageLib.pas:8331
    // A missing owned library is created empty and added. A missing disk library is noted and logged once, and the link returns null.
    public CustomImageLibrary? LinkToImageLibrary(ImageLibraryManagerCategories category, string fileName)
    {
        CustomImageLibrary? result = null;
        if (category.Contains(ImageLibraryManagerCategories.Disk))
        {
            result = DiskList.LinkToImageLibrary(fileName);
        }

        if (category.Contains(ImageLibraryManagerCategories.Owned) && result is null)
        {
            result = OwnedList.LinkToImageLibrary(fileName);
            if (result is null)
            {
                result = new ImageLibrary(null) { GameEngine = GameEngine };
                _ = OwnedList.AddImageLibraryManagerObject(fileName, imageLibrary: result);
            }
        }

        if (result is null)
        {
            // Many resources name the same file, and the note logs a game file once.
            string fullName = SearchPath + UpperCase(fileName);
            if (GameReadFailures.IsPlayerFile(fullName))
            {
                HostLog.Warning(Logger, text: $"Missing IL Resource: {fileName}");
            }
            else
            {
                GameReadFailures.NoteGameFile(fullName, reason: "The file is missing.");
            }

            return null;
        }

        return result;
    }

    // ImageLib.pas:8352
    public void ReleaseImageLibrary(ImageLibraryManagerCategories category, string fileName)
    {
        bool released = false;
        if (category.Contains(ImageLibraryManagerCategories.Disk))
        {
            released = DiskList.ReleaseImageLibrary(fileName);
        }

        if (category.Contains(ImageLibraryManagerCategories.Owned) && !released)
        {
            _ = OwnedList.ReleaseImageLibrary(fileName);
        }
    }

    public ImageLibraryManagerList DiskList { get; }
    public ImageLibraryManagerList OwnedList { get; }

    [Published]
    public string SearchPath { get; private set; } = "";

}
