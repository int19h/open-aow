using System.Runtime.CompilerServices;
using Aow.Game.Draw.Images;
using Aow.Game.Units;

namespace Aow.Game.Tests;

/// <summary>
/// The first reader of a resource of the game set opens its image library, and the library stays open. Nothing
/// counts the readers (issue 334).
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class NamedImageLibraryTests
{
    private const string FileName = "ITEMS\\NAMED.ILB";

    [Fact]
    public void TheFirstReaderOpensTheLibraryAndItStaysOpen()
    {
        ImageLibraryManager images = new(owner: null);
        ImageLibraryManagerObject entry = Add(images, fileName: FileName);
        using IDisposable packScope = EngineFixture.UsePack(EngineFixture.CreateGamePack(images));
        NamedImageLibrary library = new() { FileName = FileName };
        ItemGraphics resource = new(null) { Holder = EngineFixture.Engine };
        CustomImageLibrary? opened = entry.ImageLibrary;
        Assert.NotNull(opened);
        Assert.Same(opened, library.Open(resource));

        // The entry gets another library, which proves that the second reader does not ask the manager again.
        entry.ImageLibrary = new ImageLibrary(null);
        Assert.Same(opened, library.Open(resource));
    }

    [Fact]
    public void AnotherNameOpensAnotherLibrary()
    {
        ImageLibraryManager images = new(owner: null);
        ImageLibraryManagerObject first = Add(images, fileName: FileName);
        ImageLibraryManagerObject second = Add(images, fileName: "ITEMS\\OTHER.ILB");
        using IDisposable packScope = EngineFixture.UsePack(EngineFixture.CreateGamePack(images));
        NamedImageLibrary library = new() { FileName = FileName };
        ItemGraphics resource = new(null) { Holder = EngineFixture.Engine };

        Assert.Same(first.ImageLibrary, library.Open(resource));
        library.FileName = "ITEMS\\OTHER.ILB";
        Assert.Same(second.ImageLibrary, library.Open(resource));
        library.FileName = "";
        Assert.Null(library.Open(resource));
    }

    // A window draws its pictures in every frame, and the log names the missing file once.
    [Fact]
    public void AMissingLibraryIsLookedUpOnce()
    {
        ImageLibraryManager images = new(owner: null);
        using IDisposable packScope = EngineFixture.UsePack(EngineFixture.CreateGamePack(images));
        NamedImageLibrary library = new() { FileName = FileName };
        ItemGraphics resource = new(null) { Holder = EngineFixture.Engine };

        Assert.Null(library.Open(resource));
        // The file that arrives later proves that the second reader does not look again.
        _ = Add(images, fileName: FileName);
        Assert.Null(library.Open(resource));
    }

    // Many items name the same library file, and the log has one line for the file and not one for each item.
    [Fact]
    public void ManyResourcesThatNameAMissingFileLogItOnce()
    {
        ImageLibraryManager images = new(owner: null);
        using IDisposable packScope = EngineFixture.UsePack(EngineFixture.CreateGamePack(images));
        ItemGraphics resource = new(null) { Holder = EngineFixture.Engine };
        WarningLogger logs = new();
        using IDisposable isolated = logs.Isolate();
        GameReadFailures.Clear();
        try
        {
            foreach (string fileName in (string[])[FileName, "items\\named.ilb", "ITEMS\\OTHER.ILB", FileName])
            {
                NamedImageLibrary library = new() { FileName = fileName };
                Assert.Null(library.Open(resource));
            }

            Assert.Equal(2, logs.Texts.Count);
            Assert.Contains("NAMED.ILB", logs.Texts[0], comparisonType: StringComparison.Ordinal);
            Assert.Contains("OTHER.ILB", logs.Texts[1], comparisonType: StringComparison.Ordinal);
        }
        finally
        {
            GameReadFailures.Clear();
        }
    }

    // The sequences of a unit open their libraries at the first read.
    [Fact]
    public void AUnitOpensTheLibraryOfItsSequencesAtTheFirstRead()
    {
        ImageLibraryManager images = new(owner: null);
        ImageLibraryManagerObject entry = Add(images, fileName: "UNITS\\NAMED.ILB");
        using IDisposable packScope = EngineFixture.UsePack(EngineFixture.CreateGamePack(images));
        UnitGraphicsResource graphics = new(null) { Holder = EngineFixture.Engine };
        graphics.AttachToEngineAfterChildren(EngineFixture.Engine);
        ImageSequenceList stored = SequencesOf(graphics);
        ImageSequence sequence = new(stored);
        sequence.SetImageLibraryName("UNITS\\NAMED.ILB");
        stored.SetImageSequence(0, sequence: sequence);
        Assert.Null(sequence.ImageLibrary);

        _ = graphics.Sequences;

        Assert.NotNull(sequence.ImageLibrary);
        Assert.Same(entry.ImageLibrary, sequence.ImageLibrary);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_sequences")]
    private static extern ref readonly ImageSequenceList SequencesOf(UnitGraphicsResource graphics);

    private static ImageLibraryManagerObject Add(ImageLibraryManager images, string fileName)
    {
        ImageLibraryManagerObject entry = images.DiskList.AddImageLibraryFile(fileName);
        entry.ImageLibrary = new ImageLibrary(null);
        return entry;
    }
}
