// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Tree;

using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;

using Aow.Game.Saves;
using Aow.Game.Text;

using Aow.Rtl;
using Aow.Rtl.Localize;
using static Aow.Rtl.DelphiPaths;
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.Units;

// system library, libraries
public sealed class ItemLibraryManager : EngineObject
{
    // Army.PAS:4967
    public ItemLibraryManager(CustomNode? owner) : base(owner)
    {
        SystemLibrary = new ItemLibrary(null) { Holder = CreationHolder() };
        Libraries = new OwningNode(null) { Holder = CreationHolder() };
    }

    public ItemLibrary SystemLibrary { get; }
    public OwningNode Libraries { get; }

    private readonly List<ItemLibrary> _writeRefusals = [];

    // Army.PAS:4974
    public override void Dispose()
    {
        Libraries.Dispose();
        SystemLibrary.Dispose();
        base.Dispose();
    }

    // Army.PAS:4981
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        // Under the text-only mode of the translate stream the original visits the system library
        // in place and touches no file.
        if (persister.Translating())
        {
            persister.Object("SystemLibrary", persistable: SystemLibrary);
            return;
        }

        string directory = ExtractFilePath(Engine.HssFileName);
        if (persister.Loading)
        {
            ReadUserLibraries();
            if (persister.Has("SystemLibrary"))
            {
                persister.Object("SystemLibrary", persistable: SystemLibrary);
            }
            else
            {
                Engine.ReadFromFile($"{directory}ITEMS.PFS", engineObject: SystemLibrary, progress: null);
            }
        }
        else
        {
            if (!Engine.WriteToFile($"{directory}ITEMS.PFS", engineObject: SystemLibrary, progress: null))
            {
                persister.Object("SystemLibrary", persistable: SystemLibrary);
            }

            WriteUserLibraries();
        }
    }

    // Army.PAS:5002
    public ItemLibrary this[int index] => Libraries.GetChild<ItemLibrary>(index);

    // Army.PAS:5007
    public int Count => Libraries.Count;

    // Army.PAS:5012
    public void ReadUserLibraries()
    {
        Libraries.Clear();
        _writeRefusals.Clear();
        _ = Libraries.AddChild(SystemLibrary);
        // Both extensions list, and a list present in both forms loads its own document once
        // (own-formats.md 4.2).
        foreach (string listed in FileBoundary.FindDocuments($"{Engine.StartupDirectory}User\\", kind: DocumentKind.ItemList))
        {
            ItemLibrary itemLibrary = new(null) { Holder = CreationHolder() };
            string fileName = $"{Engine.StartupDirectory}User\\{listed}";
            try
            {
                List<DroppedObject> dropped = [];
                itemLibrary.LoadFromFile(fileName, dropped);
                if (dropped.Count != 0)
                {
                    _writeRefusals.Add(itemLibrary);
                    // The player sees this sentence in the language of the game. The log line is English.
                    HostLog.Warning(RtlHost.Logger, text: PortMessage.FormatEnglish(PortText.ItemListIncomplete, arguments: [listed, dropped.Count]));
                    Engine.DeferUserMessage(PortMessage.Format(PortText.ItemListIncomplete, arguments: [listed, dropped.Count]));
                }

                itemLibrary.SetOwner(Libraries);
            }
            catch (GameFileErrorException error)
            {
                HostLog.Error(RtlHost.Logger, text: error.Record.ToString());
                string sentence = error.Record.Report.Error?.PlayerSentence() is { Length: > 0 } text ? text : PortMessage.Translate(PortText.ListNotRead);
                Engine.DeferUserMessage(PortMessage.Format(PortText.ItemListNotLoaded, arguments: [listed, sentence]));
                itemLibrary.Dispose();
            }
            catch
            {
                itemLibrary.Dispose();
            }
        }
    }

    // Army.PAS:5033
    public void WriteUserLibraries()
    {
        for (int i = 1, last = Libraries.Count - 1; i <= last; i++)
        {
            ItemLibrary itemLibrary = this[i];
            string name = itemLibrary.GetName();
            string extension = FileBoundary.WriteExtension(DocumentKind.ItemList);
            string fileName = $"{name}{extension}";
            if (_writeRefusals.Contains(itemLibrary))
            {
                InvalidDataException error = new(PortMessage.FormatEnglish(PortText.ItemListNotWritten, arguments: [fileName]));
                // The player sees this sentence in the language of the game. The record is the English log line.
                _ = FileBoundary.RecordRefusedWrite(fileName, profile: GameProfile.ItemList, error);
                LegacyApplication.ShowMessage(PortMessage.Format(PortText.ItemListNotWritten, arguments: [fileName]));
                continue;
            }

            itemLibrary.SaveToFile($"{Engine.StartupDirectory}User\\{fileName}");
        }
    }

    // Army.PAS:5043
    public int IndexOfLibraryName(string name)
    {
        int result = Libraries.Count;
        while (result != 0)
        {
            result -= 1;
            if (CompareText(name, Libraries.GetChild<ItemLibrary>(result).Name) == 0)
            {
                return result;
            }
        }

        return -1;
    }

    // Army.PAS:5054
    public int IndexOfLibrary(ItemLibrary itemLibrary) => Libraries.IndexOfChild(itemLibrary);

    // Army.PAS:5059. The original address selects a library case-insensitively, then its library id.
    public Item? FindItem(string libraryName, LibraryId? libraryId)
    {
        int index = IndexOfLibraryName(libraryName);
        return index != -1 ? Libraries.GetChild<ItemLibrary>(index).FindLibraryId(libraryId) : null;
    }

    // A catalog name selects the item kind. Original library names and ids stay at the format boundary.
    public Item? FindItem(CatalogKey kindKey)
    {
        for (int libraryIndex = 0; libraryIndex < Libraries.Count; libraryIndex++)
        {
            ItemLibrary library = Libraries.GetChild<ItemLibrary>(libraryIndex);
            for (int itemIndex = 0; itemIndex < library.Items.Count; itemIndex++)
            {
                Item item = library.Items[itemIndex];
                if (item.KindKey.Equals(kindKey))
                {
                    return item;
                }
            }
        }

        return null;
    }

    // Army.PAS:5068
    public ItemLibrary? CreateLibrary(string name)
    {
        string libraryName = name;
        // The original keeps the period of the extension (deviations.md section 340).
        if (Pos(".", haystack: libraryName) != 0)
        {
            libraryName = DelphiStrings.Copy(libraryName, index: 1, count: Pos(".", haystack: libraryName) - 1);
        }

        ItemLibrary result;
        if (!IsEmpty(libraryName) && IndexOfLibraryName(libraryName) == -1)
        {
            result = new ItemLibrary(Libraries)
            {
                Name = libraryName
            };
            // The original creates and deletes the file in Release, where no load looks for it. The port keeps the libraries of the player in User.
            result.SaveToFile($"{Engine.StartupDirectory}User\\{libraryName}{FileBoundary.WriteExtension(DocumentKind.ItemList)}");
        }
        else
        {
            return null;
        }

        return result;
    }

    // Army.PAS:5084
    public void DeleteLibrary(int index)
    {
        if (index < Libraries.Count && index > 0)
        {
            string name = this[index].GetName();
            // The list goes in both forms, so an original of the same name does not return.
            _ = RtlHost.Files.DeleteFile($"{Engine.StartupDirectory}User\\{name}{DocumentKind.ItemList.OriginalExtension}");
            _ = RtlHost.Files.DeleteFile($"{Engine.StartupDirectory}User\\{name}{DocumentKind.ItemList.OwnExtension}");
            this[index].Dispose();
        }
    }
}
