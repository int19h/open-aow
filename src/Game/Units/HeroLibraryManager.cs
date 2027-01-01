// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Tree;

using Aow.Game.Magic.Abilities;

using Aow.Game.Saves;
using Aow.Game.Text;

using Aow.Rtl;
using Aow.Rtl.Localize;
using static Aow.Rtl.DelphiPaths;
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.DelphiTextCompare;

namespace Aow.Game.Units;

// SystemLibrary. Libraries
public sealed class HeroLibraryManager : EngineObject
{
    // Hero.PAS:2646
    public HeroLibraryManager(CustomNode? owner) : base(owner)
    {
        SystemLibrary = new HeroLibrary(null) { Holder = CreationHolder() };
        _libraries = new OwningNode(null) { Holder = CreationHolder() };
    }

    public HeroLibrary SystemLibrary { get; }

    private readonly OwningNode _libraries;
    private readonly List<HeroLibrary> _writeRefusals = [];

    // Hero.PAS:2653
    public override void Dispose()
    {
        _libraries.Dispose();
        SystemLibrary.Dispose();
        base.Dispose();
    }

    // Hero.PAS:2656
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
                Engine.ReadFromFile($"{directory}Heroes.PFS", engineObject: SystemLibrary, progress: null);
            }
        }
        else
        {
            if (!Engine.WriteToFile($"{directory}Heroes.PFS", engineObject: SystemLibrary, progress: null))
            {
                persister.Object("SystemLibrary", persistable: SystemLibrary);
            }

            WriteUserLibraries();
        }
    }

    // Hero.PAS:2677
    public HeroLibrary this[int index] => _libraries.GetChild<HeroLibrary>(index);

    // Hero.PAS:2680
    public int Count => _libraries.Count;

    // Hero.PAS:2683
    public void ReadUserLibraries()
    {
        _libraries.Clear();
        _writeRefusals.Clear();
        _ = _libraries.AddChild(SystemLibrary);
        // Both extensions list, and a list present in both forms loads its own document once
        // (own-formats.md 4.2).
        foreach (string listed in FileBoundary.FindDocuments($"{Engine.StartupDirectory}User\\", kind: DocumentKind.HeroList))
        {
            HeroLibrary library = new(null) { Holder = CreationHolder() };
            string fileName = $"{Engine.StartupDirectory}User\\{listed}";
            try
            {
                List<DroppedObject> dropped = [];
                library.LoadFromFile(fileName, dropped);
                if (dropped.Count != 0)
                {
                    _writeRefusals.Add(library);
                    // The player sees this sentence in the language of the game. The log line is English.
                    HostLog.Warning(RtlHost.Logger, text: PortMessage.FormatEnglish(PortText.HeroListIncomplete, arguments: [listed, dropped.Count]));
                    Engine.DeferUserMessage(PortMessage.Format(PortText.HeroListIncomplete, arguments: [listed, dropped.Count]));
                }

                library.SetOwner(_libraries);
            }
            catch (GameFileErrorException error)
            {
                HostLog.Error(RtlHost.Logger, text: error.Record.ToString());
                string sentence = error.Record.Report.Error?.PlayerSentence() is { Length: > 0 } text ? text : PortMessage.Translate(PortText.ListNotRead);
                Engine.DeferUserMessage(PortMessage.Format(PortText.HeroListNotLoaded, arguments: [listed, sentence]));
                library.Dispose();
            }
            catch
            {
                library.Dispose();
            }
        }
    }

    // Hero.PAS:2703
    public void WriteUserLibraries()
    {
        for (int i = 1, last = _libraries.Count - 1; i <= last; i++)
        {
            HeroLibrary library = this[i];
            string name = library.GetName();
            string extension = FileBoundary.WriteExtension(DocumentKind.HeroList);
            string fileName = $"{name}{extension}";
            if (_writeRefusals.Contains(library))
            {
                InvalidDataException error = new(PortMessage.FormatEnglish(PortText.HeroListNotWritten, arguments: [fileName]));
                // The player sees this sentence in the language of the game. The record is the English log line.
                _ = FileBoundary.RecordRefusedWrite(fileName, profile: GameProfile.HeroList, error);
                LegacyApplication.ShowMessage(PortMessage.Format(PortText.HeroListNotWritten, arguments: [fileName]));
                continue;
            }

            library.SaveToFile($"{Engine.StartupDirectory}User\\{fileName}");
        }
    }

    // Hero.PAS:2713
    public int IndexOfLibraryName(string name)
    {
        int result = _libraries.Count;
        while (result != 0)
        {
            result -= 1;
            if (CompareText(name, _libraries.GetChild<HeroLibrary>(result).LibraryName) == 0)
            {
                return result;
            }
        }

        return -1;
    }

    // Hero.PAS:2724
    public int IndexOfLibrary(HeroLibrary library) => _libraries.IndexOfChild(library);

    // Hero.PAS:2727
    public Hero? FindHero(string libraryName, LibraryId? libraryId)
    {
        int index = IndexOfLibraryName(libraryName);
        return index != -1 ? _libraries.GetChild<HeroLibrary>(index).FindLibraryId(libraryId) : null;
    }

    // Hero.PAS:2735
    public HeroLibrary? CreateLibrary(string name)
    {
        string libraryName = name;
        // The original keeps the period of the extension (deviations.md section 340).
        if (Pos(".", haystack: libraryName) != 0)
        {
            libraryName = DelphiStrings.Copy(libraryName, index: 1, count: Pos(".", haystack: libraryName) - 1);
        }

        HeroLibrary result;
        if (!IsEmpty(libraryName) && IndexOfLibraryName(libraryName) == -1)
        {
            result = new HeroLibrary(_libraries)
            {
                LibraryName = libraryName
            };
            // The original creates the file in Release, where no load looks for it.
            result.SaveToFile($"{Engine.StartupDirectory}User\\{libraryName}{FileBoundary.WriteExtension(DocumentKind.HeroList)}");
        }
        else
        {
            return null;
        }

        return result;
    }
}
