using System.Text;
using Aow.Platform;

namespace Aow.Rtl.Tests;

/// <summary>
/// A delete of a file of the installed game makes an empty marker file with the same relative path in
/// the reserved folder of the user layer. The marker hides the installed file from every lookup and
/// listing, a user file always wins over it, and the installed game is never written. These tests run
/// on Windows, Linux and macOS. Tests that need two spellings of one name in one folder run the twin
/// rule where the volume stores both spellings and the one-name rule where it does not, and both
/// branches assert the same outcome.
/// </summary>
public sealed class LayeredDeleteMarkerTests
{
    private const string InstalledHeroes = "installed heroes";
    private const string InstalledSave = "installed save";

    // Rule 1: a delete makes the marker, the marker has the relative path and no content.

    [Fact]
    public void ADeleteOfAnInstalledFileMakesAnEmptyMarkerAndLeavesTheInstallUntouched()
    {
        using MarkerFixture fixture = new();
        Assert.True(fixture.Files.DeleteFile(@"User\Heroes.ahl"));

        string marker = fixture.MarkerPath("User", "Heroes.ahl");
        Assert.True(File.Exists(marker));
        Assert.Equal(0, new FileInfo(marker).Length);
        Assert.Equal(InstalledHeroes, File.ReadAllText(Path.Combine(fixture.Root, "User", "Heroes.ahl")));
        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.Equal(["Items.ail"], [.. fixture.Files.Enumerate("User").Select(entry => entry.Name)]);
    }

    [Fact]
    public void TheMarkerKeepsTheSpellingOfTheInstalledName()
    {
        using MarkerFixture fixture = new();
        Assert.True(fixture.Files.DeleteFile(@"USER/heroes.AHL"));

        Assert.Equal(["Heroes.ahl"], Names(Path.Combine(fixture.User, LayeredFileSystem.DeletedFolderName, "User")));
        Assert.Equal(["User"], Names(Path.Combine(fixture.User, LayeredFileSystem.DeletedFolderName)));
    }

    // Rule 2: lookup, existence, attributes, reading and listings obey the marker.

    [Fact]
    public void AMarkerHidesTheFileFromExistenceChecks()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");

        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.False(fixture.Files.FileExists("user/HEROES.AHL"));
        Assert.False(fixture.Files.DirectoryExists(@"User\Heroes.ahl"));
        Assert.True(fixture.Files.FileExists(@"User\Items.ail"));
    }

    [Fact]
    public void AMarkerHidesTheFileFromReading()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");

        _ = Assert.Throws<FileNotFoundException>(() => fixture.Files.Open(@"User\Heroes.ahl", mode: FileOpenMode.Read));
        _ = Assert.Throws<FileNotFoundException>(() => fixture.Files.Open(@"User\Heroes.ahl", mode: FileOpenMode.Read | FileOpenMode.ShareDenyWrite));
        Assert.Equal("items", ReadText(fixture.Files, path: @"User\Items.ail"));
    }

    [Fact]
    public void AMarkerStopsACopyOnWriteOpenOfTheInstalledFile()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");

        _ = Assert.Throws<FileNotFoundException>(() => fixture.Files.Open(@"User\Heroes.ahl", mode: FileOpenMode.ReadWrite));
        Assert.False(File.Exists(Path.Combine(fixture.User, "User", "Heroes.ahl")));
    }

    [Fact]
    public void AMarkerHidesTheFileFromAttributesStampsAndTheLayerName()
    {
        using MarkerFixture fixture = new();
        Assert.Equal("root", fixture.Files.Layer(@"User\Heroes.ahl"));
        Assert.True(fixture.Files.GetAttributes(@"User\Heroes.ahl") >= 0);
        fixture.HandMarker("User", "Heroes.ahl");

        Assert.Equal(-1, fixture.Files.GetAttributes(@"User\Heroes.ahl"));
        Assert.Null(fixture.Files.LastWriteTime(@"User\Heroes.ahl"));
        Assert.Equal("none", fixture.Files.Layer(@"User\Heroes.ahl"));
        Assert.Equal("root", fixture.Files.Layer(@"User\Items.ail"));
    }

    [Fact]
    public void AMarkerHidesTheFileFromListingsAndFileSearches()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");

        Assert.DoesNotContain(fixture.Files.Enumerate("User"), entry => entry.Name == "Heroes.ahl");
        Assert.Contains(fixture.Files.Enumerate("User"), entry => entry.Name == "Items.ail");
        Assert.Equal(["Items.ail"], [.. fixture.Files.FindEntries(@"User\*.*", attributes: DelphiFiles.FileAttributeAnyFile & ~DelphiFiles.FileAttributeDirectory).Select(entry => entry.Name)]);
        Assert.Empty(fixture.Files.FindEntries(@"User\*.ahl", attributes: DelphiFiles.FileAttributeAnyFile));
    }

    [Fact]
    public void AMarkerHidesANestedFileOnlyAtItsOwnPath()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("Save", "a.asg");

        Assert.False(fixture.Files.FileExists(@"Save\a.asg"));
        Assert.True(fixture.Files.FileExists(@"Docs\a.txt"));
        Assert.True(fixture.Files.DirectoryExists("Save"));
        Assert.Equal(["b.asg"], [.. fixture.Files.Enumerate("Save").Select(entry => entry.Name)]);
    }

    [Fact]
    public void AMarkerWithTheNameOfAnInstalledFolderHasNoEffect()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("Save");
        fixture.HandMarker("Images");

        Assert.True(fixture.Files.DirectoryExists("Save"));
        Assert.Contains(fixture.Files.Enumerate(""), entry => entry.Name == "Save");
        Assert.Contains(fixture.Files.Enumerate(""), entry => entry.Name == "Images");
        Assert.True(fixture.Files.FileExists(@"Save\a.asg"));
        Assert.True(fixture.Files.SetCurrentDirectory("Images"));
    }

    [Fact]
    public void AMarkerThatIsAFolderCountsAsNoMarker()
    {
        using MarkerFixture fixture = new();
        _ = Directory.CreateDirectory(Path.Combine(fixture.User, LayeredFileSystem.DeletedFolderName, "User", "Heroes.ahl"));

        Assert.True(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.Contains(fixture.Files.Enumerate("User"), entry => entry.Name == "Heroes.ahl");
    }

    [Fact]
    public void AUserFileAlwaysWinsOverAMarker()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");
        WriteText(fixture.Files, path: @"User\Heroes.ahl", text: "mine");

        Assert.True(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.Equal("mine", ReadText(fixture.Files, path: @"user\HEROES.ahl"));
        Assert.Equal("user", fixture.Files.Layer(@"User\Heroes.ahl"));
        Assert.Equal(4, Assert.Single(fixture.Files.Enumerate("User"), entry => entry.Name == "Heroes.ahl").Size);
        Assert.True(File.Exists(fixture.MarkerPath("User", "Heroes.ahl")));
    }

    [Fact]
    public void TheHostPathOfAHiddenFileIsThePlaceAWriteWouldPutIt()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");

        Assert.Equal(Path.Combine(fixture.User, "User", "Heroes.ahl"), fixture.Files.HostPath(@"User\Heroes.ahl"));
    }

    [Fact]
    public void AReplaceOverAHiddenNameShowsTheNewFile()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");
        WriteText(fixture.Files, path: @"User\Heroes.ahl.openaow-tmp", text: "new");

        Assert.True(fixture.Files.ReplaceFile(@"User\Heroes.ahl.openaow-tmp", target: @"User\Heroes.ahl"));

        Assert.Equal("new", ReadText(fixture.Files, path: @"User\Heroes.ahl"));
        Assert.True(File.Exists(fixture.MarkerPath("User", "Heroes.ahl")));
    }

    // Rule 3: a delete makes the marker first and then deletes the user file.

    [Fact]
    public void ADeleteMakesTheMarkerBeforeItDeletesTheUserFile()
    {
        using MarkerFixture fixture = new();
        WriteText(fixture.Files, path: @"User\Heroes.ahl", text: "mine");
        string userFile = Path.Combine(fixture.User, "User", "Heroes.ahl");
        using (UndeletableFile locked = new(userFile))
        {
            if (!locked.Effective)
            {
                // The host ignores permissions (a root user). The order cannot be observed here.
                return;
            }

            Assert.False(fixture.Files.DeleteFile(@"User\Heroes.ahl"));

            Assert.True(File.Exists(fixture.MarkerPath("User", "Heroes.ahl")));
            Assert.Equal("mine", ReadText(fixture.Files, path: @"User\Heroes.ahl"));
        }

        Assert.True(fixture.Files.DeleteFile(@"User\Heroes.ahl"));
        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));
        _ = Assert.Single(Names(Path.Combine(fixture.User, LayeredFileSystem.DeletedFolderName, "User")));
    }

    [Fact]
    public void ADeleteOfAFileOnlyTheUserFolderHoldsMakesNoMarker()
    {
        using MarkerFixture fixture = new();
        WriteText(fixture.Files, path: @"Save\mine.asg", text: "mine");

        Assert.True(fixture.Files.DeleteFile(@"Save\mine.asg"));

        Assert.False(fixture.Files.FileExists(@"Save\mine.asg"));
        Assert.False(Directory.Exists(fixture.MarkerFolder));
    }

    [Fact]
    public void ADeleteOfAFileInBothLayersHidesTheInstalledFileToo()
    {
        using MarkerFixture fixture = new();
        WriteText(fixture.Files, path: @"User\Heroes.ahl", text: "mine");
        Assert.Equal("mine", ReadText(fixture.Files, path: @"User\Heroes.ahl"));

        Assert.True(fixture.Files.DeleteFile(@"User\Heroes.ahl"));

        Assert.False(File.Exists(Path.Combine(fixture.User, "User", "Heroes.ahl")));
        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.True(File.Exists(fixture.MarkerPath("User", "Heroes.ahl")));
        Assert.Equal(InstalledHeroes, File.ReadAllText(Path.Combine(fixture.Root, "User", "Heroes.ahl")));
    }

    [Fact]
    public void AMarkerThatExistsAlreadyIsSuccess()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");
        WriteText(fixture.Files, path: @"User\Heroes.ahl", text: "mine");

        Assert.True(fixture.Files.DeleteFile(@"User\Heroes.ahl"));

        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.Equal(["Heroes.ahl"], Names(Path.Combine(fixture.User, LayeredFileSystem.DeletedFolderName, "User")));
    }

    [Fact]
    public void ADeleteTwiceFailsTheSecondTimeAndKeepsOneMarker()
    {
        using MarkerFixture fixture = new();
        Assert.True(fixture.Files.DeleteFile(@"User\Heroes.ahl"));
        DateTime stamp = File.GetLastWriteTimeUtc(fixture.MarkerPath("User", "Heroes.ahl"));

        Assert.False(fixture.Files.DeleteFile(@"User\Heroes.ahl"));
        Assert.False(fixture.Files.DeleteFile(@"USER\heroes.ahl"));

        Assert.Equal(["Heroes.ahl"], Names(Path.Combine(fixture.User, LayeredFileSystem.DeletedFolderName, "User")));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(fixture.MarkerPath("User", "Heroes.ahl")));
        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));
    }

    [Fact]
    public void ADeleteOfAMissingNameOrAFolderMakesNoMarker()
    {
        using MarkerFixture fixture = new();

        Assert.False(fixture.Files.DeleteFile(@"User\Missing.ahl"));
        Assert.False(fixture.Files.DeleteFile("Save"));
        Assert.False(fixture.Files.DeleteFile(@"Nowhere\x.txt"));

        Assert.False(Directory.Exists(fixture.MarkerFolder));
        Assert.True(fixture.Files.DirectoryExists("Save"));
    }

    [Fact]
    public void ADeleteOfAnExternalPathIsRefusedAndMakesNoMarker()
    {
        using MarkerFixture fixture = new();
        string outside = Path.Combine(fixture.Base, "outside");
        _ = Directory.CreateDirectory(outside);
        string outsideFile = Path.Combine(outside, "x.txt");
        File.WriteAllText(outsideFile, contents: "x");

        Assert.False(fixture.Files.DeleteFile(outsideFile));

        Assert.True(File.Exists(outsideFile));
        Assert.False(Directory.Exists(fixture.MarkerFolder));
    }

    [Fact]
    public void WriteAgainAndDeleteAgainStaysHidden()
    {
        using MarkerFixture fixture = new();
        Assert.True(fixture.Files.DeleteFile(@"User\Heroes.ahl"));
        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));

        WriteText(fixture.Files, path: @"User\Heroes.ahl", text: "second");
        Assert.True(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.Equal("second", ReadText(fixture.Files, path: @"User\Heroes.ahl"));

        Assert.True(fixture.Files.DeleteFile(@"User\Heroes.ahl"));
        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.False(File.Exists(Path.Combine(fixture.User, "User", "Heroes.ahl")));

        WriteText(fixture.Files, path: @"User\Heroes.ahl", text: "third");
        Assert.Equal("third", ReadText(fixture.Files, path: @"User\Heroes.ahl"));
        Assert.Equal(["Heroes.ahl"], Names(Path.Combine(fixture.User, LayeredFileSystem.DeletedFolderName, "User")));
    }

    [Fact]
    public void UndoByHandRemovesTheMarkerOrTheWholeFolder()
    {
        using MarkerFixture fixture = new();
        Assert.True(fixture.Files.DeleteFile(@"User\Heroes.ahl"));
        Assert.True(fixture.Files.DeleteFile(@"Save\a.asg"));
        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));

        File.Delete(fixture.MarkerPath("User", "Heroes.ahl"));
        Assert.True(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.Equal(InstalledHeroes, ReadText(fixture.Files, path: @"User\Heroes.ahl"));
        Assert.False(fixture.Files.FileExists(@"Save\a.asg"));

        Directory.Delete(fixture.MarkerFolder, recursive: true);
        Assert.True(fixture.Files.FileExists(@"Save\a.asg"));
        Assert.Contains(fixture.Files.Enumerate("Save"), entry => entry.Name == "a.asg");
    }

    [Fact]
    public void ARestartBetweenTheStepsKeepsTheState()
    {
        using MarkerFixture fixture = new();
        Assert.True(fixture.Files.DeleteFile(@"User\Heroes.ahl"));

        fixture.Restart();
        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.DoesNotContain(fixture.Files.Enumerate("User"), entry => entry.Name == "Heroes.ahl");
        WriteText(fixture.Files, path: @"User\Heroes.ahl", text: "again");

        fixture.Restart();
        Assert.Equal("again", ReadText(fixture.Files, path: @"User\Heroes.ahl"));
        Assert.True(fixture.Files.DeleteFile(@"User\Heroes.ahl"));

        fixture.Restart();
        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.False(fixture.Files.DeleteFile(@"User\Heroes.ahl"));
        Directory.Delete(fixture.MarkerFolder, recursive: true);

        fixture.Restart();
        Assert.True(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.Equal(InstalledHeroes, ReadText(fixture.Files, path: @"User\Heroes.ahl"));
    }

    // Rule 4: a rename of an installed file is a copy and then a delete.

    [Fact]
    public void ARenameOfAnInstalledFileCopiesItAndHidesTheOldName()
    {
        using MarkerFixture fixture = new();
        Assert.True(fixture.Files.RenameFile(@"Save\a.asg", target: @"Save\renamed.asg"));

        Assert.Equal(InstalledSave, ReadText(fixture.Files, path: @"Save\renamed.asg"));
        Assert.False(fixture.Files.FileExists(@"Save\a.asg"));
        Assert.True(File.Exists(fixture.MarkerPath("Save", "a.asg")));
        Assert.False(File.Exists(Path.Combine(fixture.User, "Save", "a.asg")));
        Assert.Equal(InstalledSave, File.ReadAllText(Path.Combine(fixture.Root, "Save", "a.asg")));
        Assert.Equal(["b.asg", "renamed.asg"], [.. fixture.Files.Enumerate("Save").Select(entry => entry.Name)]);

        fixture.Restart();
        Assert.False(fixture.Files.FileExists(@"Save\a.asg"));
        Assert.Equal(InstalledSave, ReadText(fixture.Files, path: @"Save\renamed.asg"));
    }

    [Fact]
    public void ARenameOfAFileInBothLayersMovesTheUserContentAndHidesTheInstalledName()
    {
        using MarkerFixture fixture = new();
        WriteText(fixture.Files, path: @"Save\a.asg", text: "mine");

        Assert.True(fixture.Files.RenameFile(@"Save\a.asg", target: @"Save\moved.asg"));

        Assert.Equal("mine", ReadText(fixture.Files, path: @"Save\moved.asg"));
        Assert.False(fixture.Files.FileExists(@"Save\a.asg"));
        Assert.False(File.Exists(Path.Combine(fixture.User, "Save", "a.asg")));
        Assert.True(File.Exists(fixture.MarkerPath("Save", "a.asg")));
    }

    [Fact]
    public void ARenameOfAUserOnlyFileMovesItAndMakesNoMarker()
    {
        using MarkerFixture fixture = new();
        WriteText(fixture.Files, path: @"Save\mine.asg", text: "mine");

        Assert.True(fixture.Files.RenameFile(@"Save\mine.asg", target: @"Save\sub\other.asg"));

        Assert.Equal("mine", ReadText(fixture.Files, path: @"Save\sub\other.asg"));
        Assert.False(fixture.Files.FileExists(@"Save\mine.asg"));
        Assert.False(Directory.Exists(fixture.MarkerFolder));
    }

    [Fact]
    public void ARenameOfAHiddenOrMissingNameFails()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("Save", "a.asg");

        Assert.False(fixture.Files.RenameFile(@"Save\a.asg", target: @"Save\x.asg"));
        Assert.False(fixture.Files.RenameFile(@"Save\none.asg", target: @"Save\y.asg"));

        Assert.False(fixture.Files.FileExists(@"Save\x.asg"));
        Assert.False(fixture.Files.FileExists(@"Save\y.asg"));
    }

    [Fact]
    public void ARenameOntoAnExistingUserFileFailsAndChangesNothing()
    {
        using MarkerFixture fixture = new();
        WriteText(fixture.Files, path: @"Save\taken.asg", text: "taken");

        Assert.False(fixture.Files.RenameFile(@"Save\a.asg", target: @"Save\taken.asg"));

        Assert.Equal(InstalledSave, ReadText(fixture.Files, path: @"Save\a.asg"));
        Assert.Equal("taken", ReadText(fixture.Files, path: @"Save\taken.asg"));
        Assert.False(Directory.Exists(fixture.MarkerFolder));
    }

    [Fact]
    public void AFailedDeleteStepAfterTheCopyLeavesBothNames()
    {
        using MarkerFixture fixture = new();
        // A file where the marker folder belongs makes the second step fail after the copy.
        File.WriteAllText(fixture.MarkerFolder, contents: "not a folder");

        Assert.False(fixture.Files.RenameFile(@"Save\a.asg", target: @"Save\copy.asg"));

        Assert.Equal(InstalledSave, ReadText(fixture.Files, path: @"Save\a.asg"));
        Assert.Equal(InstalledSave, ReadText(fixture.Files, path: @"Save\copy.asg"));
        Assert.False(fixture.Files.FileExists(@"Save\copy.asg.openaow-tmp"));
    }

    [Fact]
    public void ARenameThatChangesOnlyTheCaseOfAnInstalledFileCopiesItWithoutAMarker()
    {
        using MarkerFixture fixture = new();
        Assert.True(fixture.Files.RenameFile(@"Save\a.asg", target: @"Save\A.ASG"));

        Assert.Equal(InstalledSave, ReadText(fixture.Files, path: @"Save\a.asg"));
        Assert.Equal(["A.ASG"], Names(Path.Combine(fixture.User, "Save")));
        Assert.False(Directory.Exists(fixture.MarkerFolder));
        Assert.Equal(["A.ASG", "b.asg"], [.. fixture.Files.Enumerate("Save").Select(entry => entry.Name)]);
    }

    // Fold 1: a taken target, the order for a file in both layers, the copy through a temporary, the time stamp.

    [Fact]
    public void ARenameOntoANameOfTheInstallOnlyFailsAndChangesNothing()
    {
        using MarkerFixture fixture = new();

        Assert.False(fixture.Files.RenameFile(@"Save\a.asg", target: @"Save\b.asg"));

        Assert.Equal(InstalledSave, ReadText(fixture.Files, path: @"Save\a.asg"));
        Assert.Equal("second save", ReadText(fixture.Files, path: @"Save\b.asg"));
        Assert.Equal("root", fixture.Files.Layer(@"Save\b.asg"));
        Assert.False(Directory.Exists(fixture.MarkerFolder));
        Assert.False(Directory.Exists(Path.Combine(fixture.User, "Save")));
    }

    [Fact]
    public void ARenameOntoANameInBothLayersOrAFolderFailsAndChangesNothing()
    {
        using MarkerFixture fixture = new();
        WriteText(fixture.Files, path: @"Save\b.asg", text: "mine");
        WriteText(fixture.Files, path: @"Save\own.asg", text: "own");

        Assert.False(fixture.Files.RenameFile(@"Save\a.asg", target: @"Save\b.asg"));
        Assert.False(fixture.Files.RenameFile(@"Save\own.asg", target: @"Save\b.asg"));
        Assert.False(fixture.Files.RenameFile(@"Save\a.asg", target: "Images"));
        Assert.False(fixture.Files.RenameFile(@"Save\own.asg", target: "Docs"));

        Assert.Equal("mine", ReadText(fixture.Files, path: @"Save\b.asg"));
        Assert.Equal("own", ReadText(fixture.Files, path: @"Save\own.asg"));
        Assert.Equal(InstalledSave, ReadText(fixture.Files, path: @"Save\a.asg"));
        Assert.False(Directory.Exists(fixture.MarkerFolder));
    }

    [Fact]
    public void ARenameOntoANameThatAMarkerHidesIsFree()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("Save", "b.asg");

        Assert.True(fixture.Files.RenameFile(@"Save\a.asg", target: @"Save\b.asg"));

        Assert.Equal(InstalledSave, ReadText(fixture.Files, path: @"Save\b.asg"));
        Assert.False(fixture.Files.FileExists(@"Save\a.asg"));
        Assert.Equal("user", fixture.Files.Layer(@"Save\b.asg"));
        Assert.Equal("second save", File.ReadAllText(Path.Combine(fixture.Root, "Save", "b.asg")));
    }

    [Fact]
    public void ARenameThatChangesOnlyTheCaseOfAUserFileIsAllowed()
    {
        using MarkerFixture fixture = new();
        WriteText(fixture.Files, path: @"Save\z.asg", text: "zed");

        Assert.True(fixture.Files.RenameFile(@"Save\z.asg", target: @"Save\Z.ASG"));

        // Windows keeps the new spelling. A host that tells case apart finds the old stored name again, so it
        // keeps the old spelling and the rename is allowed without a change.
        string stored = Assert.Single(Names(Path.Combine(fixture.User, "Save")));
        Assert.True(string.Equals(stored, "Z.ASG", comparisonType: StringComparison.Ordinal) || (!OperatingSystem.IsWindows() && stored == "z.asg"));
        Assert.Equal("zed", ReadText(fixture.Files, path: @"save\z.asg"));
        Assert.Equal("zed", ReadText(fixture.Files, path: @"SAVE\Z.ASG"));
        Assert.False(Directory.Exists(fixture.MarkerFolder));
    }

    [Fact]
    public void ARenameOfAFileInBothLayersMakesTheMarkerFirstAndMovesTheUserFile()
    {
        using MarkerFixture fixture = new();
        WriteText(fixture.Files, path: @"Save\a.asg", text: "mine");
        string userFile = Path.Combine(fixture.User, "Save", "a.asg");
        using (UnmovableFile locked = new(userFile))
        {
            if (!locked.Effective)
            {
                // The host ignores permissions (a root user). The order cannot be observed here.
                return;
            }

            Assert.False(fixture.Files.RenameFile(@"Save\a.asg", target: @"Docs\moved.asg"));

            Assert.True(File.Exists(fixture.MarkerPath("Save", "a.asg")));
            Assert.Equal("mine", ReadText(fixture.Files, path: @"Save\a.asg"));
            Assert.False(fixture.Files.FileExists(@"Docs\moved.asg"));
            Assert.Empty(Directory.EnumerateFiles(Path.Combine(fixture.User, "Docs")));
        }

        Assert.True(fixture.Files.RenameFile(@"Save\a.asg", target: @"Docs\moved.asg"));
        Assert.Equal("mine", ReadText(fixture.Files, path: @"Docs\moved.asg"));
        Assert.False(fixture.Files.FileExists(@"Save\a.asg"));
        Assert.Equal(["a.asg"], Names(Path.Combine(fixture.MarkerFolder, "Save")));
    }

    [Fact]
    public void ARenameOfAFileOfTheInstallOnlyCopiesThroughATemporaryAndRemovesAStaleOne()
    {
        using MarkerFixture fixture = new();
        WriteText(fixture.Files, path: @"Save\copy.asg.openaow-tmp", text: "stale");

        Assert.True(fixture.Files.RenameFile(@"Save\a.asg", target: @"Save\copy.asg"));

        Assert.Equal(InstalledSave, ReadText(fixture.Files, path: @"Save\copy.asg"));
        Assert.False(fixture.Files.FileExists(@"Save\copy.asg.openaow-tmp"));
        Assert.Equal(["copy.asg"], Names(Path.Combine(fixture.User, "Save")));
        Assert.True(File.Exists(fixture.MarkerPath("Save", "a.asg")));
    }

    [Fact]
    public void AFailedCopyLeavesNoNewNameNoTemporaryAndNoMarker()
    {
        using MarkerFixture fixture = new();
        string installed = Path.Combine(fixture.Root, "Save", "a.asg");
        using (UnreadableFile locked = new(installed))
        {
            if (!locked.Effective)
            {
                // The host ignores permissions (a root user). The copy cannot fail here.
                return;
            }

            Assert.False(fixture.Files.RenameFile(@"Save\a.asg", target: @"Save\copy.asg"));

            Assert.False(fixture.Files.FileExists(@"Save\copy.asg"));
            Assert.False(fixture.Files.FileExists(@"Save\copy.asg.openaow-tmp"));
            Assert.False(Directory.Exists(fixture.MarkerFolder));
            Assert.True(fixture.Files.FileExists(@"Save\a.asg"));
        }

        Assert.True(fixture.Files.RenameFile(@"Save\a.asg", target: @"Save\copy.asg"));
    }

    [Fact]
    public void ARenameKeepsTheTimeOfLastChangeOfAFileOfTheInstallOnly()
    {
        using MarkerFixture fixture = new();
        string installed = Path.Combine(fixture.Root, "Save", "a.asg");
        File.SetLastWriteTimeUtc(installed, lastWriteTimeUtc: s_oldStamp);
        File.SetAttributes(installed, fileAttributes: FileAttributes.ReadOnly);

        AssertRenameKeepsTheStamp(fixture, source: @"Save\a.asg", target: @"Save\kept.asg");
    }

    [Fact]
    public void ARenameKeepsTheTimeOfLastChangeOfAFileOfTheUserFolderOnly()
    {
        using MarkerFixture fixture = new();
        WriteText(fixture.Files, path: @"Save\own.asg", text: "own");
        File.SetLastWriteTimeUtc(Path.Combine(fixture.User, "Save", "own.asg"), lastWriteTimeUtc: s_oldStamp);

        AssertRenameKeepsTheStamp(fixture, source: @"Save\own.asg", target: @"Docs\kept.asg");
    }

    [Fact]
    public void ARenameKeepsTheTimeOfLastChangeOfAFileInBothLayers()
    {
        using MarkerFixture fixture = new();
        WriteText(fixture.Files, path: @"Save\a.asg", text: "mine");
        File.SetLastWriteTimeUtc(Path.Combine(fixture.User, "Save", "a.asg"), lastWriteTimeUtc: s_oldStamp);

        AssertRenameKeepsTheStamp(fixture, source: @"Save\a.asg", target: @"Save\kept.asg");
    }

    [Fact]
    public void ACaseOnlyRenameKeepsTheTimeOfLastChange()
    {
        using MarkerFixture fixture = new();
        File.SetLastWriteTimeUtc(Path.Combine(fixture.Root, "Save", "a.asg"), lastWriteTimeUtc: s_oldStamp);

        AssertRenameKeepsTheStamp(fixture, source: @"Save\a.asg", target: @"Save\A.ASG");
    }

    private static readonly DateTime s_oldStamp = new(2001, 2, 3, 4, 5, 6, kind: DateTimeKind.Utc);

    private static void AssertRenameKeepsTheStamp(MarkerFixture fixture, string source, string target)
    {
        DateTime before = fixture.Files.LastWriteTime(source) ?? throw new InvalidOperationException("The source has no time.");
        Assert.True(before < DateTime.Now.AddYears(-10), userMessage: $"The fixture stamp is not old: {before}");

        Assert.True(fixture.Files.RenameFile(source, target: target));

        Assert.Equal(before, fixture.Files.LastWriteTime(target));
        string folder = target[..target.LastIndexOf('\\')];
        RtlFileEntry listed = Assert.Single(fixture.Files.Enumerate(folder), entry => string.Equals(entry.Name, target[(target.LastIndexOf('\\') + 1)..], comparisonType: StringComparison.OrdinalIgnoreCase));
        Assert.Equal(before, listed.Modified);
    }

    // Rule 5: one folder for both layers has no markers.

    [Fact]
    public void WithOneFolderForBothLayersADeleteIsADelete()
    {
        using MarkerFixture fixture = new();
        LayeredFileSystem single = new(fixture.Root, userDirectory: fixture.Root);

        Assert.True(single.DeleteFile(@"User\Heroes.ahl"));

        Assert.False(File.Exists(Path.Combine(fixture.Root, "User", "Heroes.ahl")));
        Assert.False(single.FileExists(@"User\Heroes.ahl"));
        Assert.False(Directory.Exists(Path.Combine(fixture.Root, LayeredFileSystem.DeletedFolderName)));
        Assert.False(single.DeleteFile(@"User\Heroes.ahl"));
        Assert.False(Directory.Exists(Path.Combine(fixture.Root, LayeredFileSystem.DeletedFolderName)));
    }

    [Fact]
    public void WithOneFolderForBothLayersARenameIsAMoveAndAMarkerHidesNothing()
    {
        using MarkerFixture fixture = new();
        string markerPath = Path.Combine(fixture.Root, LayeredFileSystem.DeletedFolderName, "Save", "b.asg");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(markerPath)!);
        File.WriteAllBytes(markerPath, bytes: []);
        LayeredFileSystem single = new(fixture.Root, userDirectory: fixture.Root);

        Assert.True(single.FileExists(@"Save\b.asg"));
        Assert.True(single.RenameFile(@"Save\a.asg", target: @"Save\c.asg"));

        Assert.False(File.Exists(Path.Combine(fixture.Root, "Save", "a.asg")));
        Assert.Equal(InstalledSave, ReadText(single, path: @"Save\c.asg"));
        Assert.Equal(["b.asg", "c.asg"], [.. single.Enumerate("Save").Select(entry => entry.Name)]);
        Assert.Equal(["b.asg"], Names(Path.GetDirectoryName(markerPath)!));
    }

    // Rule 6: the reserved folder is in no listing and no game path enters it.

    [Fact]
    public void TheReservedFolderIsInNoListing()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");
        _ = Directory.CreateDirectory(Path.Combine(fixture.Root, LayeredFileSystem.DeletedFolderName));
        File.WriteAllText(Path.Combine(fixture.Root, LayeredFileSystem.DeletedFolderName, "x.txt"), contents: "x");
        fixture.Restart();

        Assert.DoesNotContain(fixture.Files.Enumerate(""), entry => entry.Name.Equals(LayeredFileSystem.DeletedFolderName, comparisonType: StringComparison.OrdinalIgnoreCase));
        Assert.Contains(fixture.Files.Enumerate(""), entry => entry.Name == "User");
        Assert.DoesNotContain(fixture.Files.FindEntries("*", attributes: DelphiFiles.FileAttributeAnyFile | DelphiFiles.FileAttributeDirectory), entry => entry.Name.StartsWith(".openaow", comparisonType: StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(fixture.Files.Enumerate(@"Save\.."), entry => entry.Name.StartsWith(".openaow", comparisonType: StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TheReservedFolderIsInNoListingOfASingleFolder()
    {
        using MarkerFixture fixture = new();
        string reserved = Path.Combine(fixture.Root, LayeredFileSystem.DeletedFolderName);
        _ = Directory.CreateDirectory(reserved);
        File.WriteAllText(Path.Combine(reserved, "x.txt"), contents: "x");
        LayeredFileSystem single = new(fixture.Root, userDirectory: fixture.Root);

        Assert.DoesNotContain(single.Enumerate(""), entry => entry.Name == LayeredFileSystem.DeletedFolderName);
        Assert.False(single.FileExists(@".openaow-deleted\x.txt"));
        Assert.False(single.DirectoryExists(".openaow-deleted"));
    }

    [Fact]
    public void AFolderWithTheReservedNameBelowTheTopIsAnOrdinaryFolder()
    {
        using MarkerFixture fixture = new();
        string nested = Path.Combine(fixture.Root, "Save", LayeredFileSystem.DeletedFolderName);
        _ = Directory.CreateDirectory(nested);
        File.WriteAllText(Path.Combine(nested, "x.txt"), contents: "x");
        fixture.Restart();

        Assert.True(fixture.Files.DirectoryExists(@"Save\.openaow-deleted"));
        Assert.True(fixture.Files.FileExists(@"Save\.openaow-deleted\x.txt"));
        Assert.Contains(fixture.Files.Enumerate("Save"), entry => entry.Name == LayeredFileSystem.DeletedFolderName);
    }

    [Theory]
    [InlineData(@".openaow-deleted")]
    [InlineData(@".openaow-deleted\User\Heroes.ahl")]
    [InlineData(@".OPENAOW-DELETED\User\Heroes.ahl")]
    [InlineData(@".OpenAoW-Deleted/User/Heroes.ahl")]
    [InlineData(@".\.openaow-deleted\User\Heroes.ahl")]
    [InlineData(@"..\.openaow-deleted\User\Heroes.ahl")]
    [InlineData(@"Save\..\.openaow-deleted\User\Heroes.ahl")]
    [InlineData(@"Save\..\.OPENAOW-deleted\User\Heroes.ahl")]
    [InlineData(@".openaow-deleted\..\User\Heroes.ahl")]
    public void NoQueryOfAGamePathEntersTheReservedFolder(string path)
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");

        AssertRefused(fixture, path);
    }

    // Windows drops trailing dots and spaces of a name, so those spellings are the reserved folder there.
    // Other hosts keep them as part of the name, which is an ordinary name that holds nothing.
    [Theory]
    [InlineData(@".openaow-deleted.\User\Heroes.ahl")]
    [InlineData(@".openaow-deleted \User\Heroes.ahl")]
    [InlineData(@".OPENAOW-DELETED. .\User\Heroes.ahl")]
    public void AWindowsSpellingWithTrailingDotsOrSpacesIsTheReservedFolder(string path)
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");

        if (OperatingSystem.IsWindows())
        {
            AssertRefused(fixture, path);
            return;
        }

        Assert.False(fixture.Files.FileExists(path));
        Assert.Equal("none", fixture.Files.Layer(path));
        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));
    }

    [Fact]
    public void NoQueryOfAHostPathEntersTheReservedFolder()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");

        AssertRefused(fixture, path: fixture.MarkerPath("User", "Heroes.ahl"));
        AssertRefused(fixture, path: fixture.MarkerPath("User", "..", "User", "Heroes.ahl"));
        AssertRefused(fixture, path: Path.Combine(fixture.User, "Save", "..", LayeredFileSystem.DeletedFolderName, "User", "Heroes.ahl"));
    }

    [Fact]
    public void TheReservedFolderIsNotAUserFolder()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");

        Assert.Null(fixture.Files.UserFolder(fixture.MarkerFolder));
        Assert.Null(fixture.Files.UserFolder(LayeredFileSystem.DeletedFolderName));
        Assert.Null(fixture.Files.UserFolder(Path.Combine(fixture.MarkerFolder, "User")));
        Assert.Null(fixture.Files.UserFolder(LayeredFileSystem.DeletedFolderName.ToUpperInvariant()));
        Assert.NotNull(fixture.Files.UserFolder("Save"));
    }

    [Fact]
    public void ADeleteMakesNoMarkerForTheReservedFolderOrInsideIt()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("User", "Heroes.ahl");

        Assert.False(fixture.Files.DeleteFile(@".openaow-deleted\User\Heroes.ahl"));
        Assert.False(fixture.Files.RemoveDirectory(".openaow-deleted"));

        Assert.True(File.Exists(fixture.MarkerPath("User", "Heroes.ahl")));
        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));
    }

    // Rule 7: names that differ only in case follow the rule of the listings, the ordinal-first entry wins.

    [Fact]
    public void AMarkerWithAnotherCaseHidesTheInstalledFile()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("user", "HEROES.AHL");

        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.False(fixture.Files.FileExists(@"USER\heroes.ahl"));
        Assert.DoesNotContain(fixture.Files.Enumerate("User"), entry => entry.Name == "Heroes.ahl");
        Assert.True(fixture.Files.FileExists(@"User\Items.ail"));
    }

    [Fact]
    public void ADeleteFindsTheMarkerOfAnotherCase()
    {
        using MarkerFixture fixture = new();
        fixture.HandMarker("user", "HEROES.AHL");
        WriteText(fixture.Files, path: @"User\Heroes.ahl", text: "mine");

        Assert.True(fixture.Files.DeleteFile(@"User\Heroes.ahl"));

        Assert.False(fixture.Files.FileExists(@"User\Heroes.ahl"));
        Assert.Equal(["HEROES.AHL"], Names(Path.Combine(fixture.User, LayeredFileSystem.DeletedFolderName, "user")));
        Assert.Equal(["user"], Names(fixture.MarkerFolder));
    }

    [Fact]
    public void WhenTwoMarkersDifferOnlyInCaseTheOrdinalFirstFolderCountsAsNoMarker()
    {
        using MarkerFixture fixture = new();
        // B.txt sorts before b.txt in ordinal order, so the folder is the winner and the file is a twin.
        string directory = Path.Combine(fixture.User, LayeredFileSystem.DeletedFolderName, "Docs");
        _ = Directory.CreateDirectory(Path.Combine(directory, "B.txt"));
        _ = TryCreateMarkerFile(Path.Combine(directory, "b.txt"));

        Assert.True(fixture.Files.FileExists(@"Docs\b.txt"));
        Assert.True(fixture.Files.FileExists(@"DOCS\B.TXT"));
        Assert.Contains(fixture.Files.Enumerate("Docs"), entry => entry.Name == "b.txt");
    }

    [Fact]
    public void WhenTwoMarkersDifferOnlyInCaseTheOrdinalFirstFileHidesTheName()
    {
        using MarkerFixture fixture = new();
        // A.txt sorts before a.txt, so the file is the winner and the folder is a twin.
        string directory = Path.Combine(fixture.User, LayeredFileSystem.DeletedFolderName, "Docs");
        _ = Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, "A.txt"), bytes: []);
        try
        {
            _ = Directory.CreateDirectory(Path.Combine(directory, "a.txt"));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // One stored spelling on this volume.
        }

        Assert.False(fixture.Files.FileExists(@"Docs\a.txt"));
        Assert.False(fixture.Files.FileExists(@"DOCS\A.TXT"));
        Assert.DoesNotContain(fixture.Files.Enumerate("Docs"), entry => entry.Name.Equals("a.txt", comparisonType: StringComparison.OrdinalIgnoreCase));
    }

    // The item library delete names the file as the startup directory and a relative path. A host path and a path
    // on the virtual drive reach the same relative name.
    [Fact]
    public void ADeleteByAHostPathOrByTheVirtualDriveMakesTheSameMarker()
    {
        using MarkerFixture fixture = new();
        Assert.True(fixture.Files.DeleteFile(Path.Combine(fixture.Root, "User", "Items.ail")));
        Assert.True(fixture.Files.DeleteFile($@"{fixture.Files.VirtualDrive}\USER\Heroes.ahl"));

        Assert.Equal(["Heroes.ahl", "Items.ail"], Names(Path.Combine(fixture.MarkerFolder, "User")));
        Assert.Empty(fixture.Files.Enumerate("User"));
    }

    // Callers of the delete rule: a temporary file is only ever in the user layer.

    [Fact]
    public void ADeleteOfAReplacementTemporaryMakesNoMarker()
    {
        using MarkerFixture fixture = new();
        WriteText(fixture.Files, path: @"Save\a.asg.openaow-tmp", text: "temporary");

        Assert.True(fixture.Files.DeleteFile(@"Save\a.asg.openaow-tmp"));

        Assert.False(fixture.Files.FileExists(@"Save\a.asg.openaow-tmp"));
        Assert.True(fixture.Files.FileExists(@"Save\a.asg"));
        Assert.False(Directory.Exists(fixture.MarkerFolder));
    }

    private static void AssertRefused(MarkerFixture fixture, string path)
    {
        LayeredFileSystem files = fixture.Files;
        string[] before = Everything(fixture.User);
        Assert.False(files.FileExists(path));
        Assert.False(files.DirectoryExists(path));
        Assert.Equal(-1, files.GetAttributes(path));
        Assert.Null(files.LastWriteTime(path));
        Assert.Equal("none", files.Layer(path));
        Assert.Empty(files.Enumerate(path));
        Assert.False(files.SetCurrentDirectory(path));
        _ = Assert.Throws<FileNotFoundException>(() => files.Open(path, mode: FileOpenMode.Read));
        _ = Assert.Throws<IOException>(() => files.Open(path, mode: FileOpenMode.Create));
        _ = Assert.Throws<IOException>(() => files.Open(path, mode: FileOpenMode.ReadWrite));
        Assert.False(files.DeleteFile(path));
        Assert.False(files.RenameFile(path, target: @"Save\taken.asg"));
        Assert.False(files.RenameFile(@"Save\a.asg", target: path));
        Assert.False(files.CreateDirectory(path));
        Assert.False(files.RemoveDirectory(path));
        Assert.Equal(-1, files.SetAttributes(path, attributes: 0));
        Assert.False(files.ReplaceFile(@"Save\a.asg", target: path));
        _ = Assert.Throws<ArgumentException>(() => files.ExpandPath(path));
        Assert.Equal(path, files.ExtractRelativePath(@"Save\a.asg", destination: path));
        Assert.Equal(before, Everything(fixture.User));
        Assert.True(files.FileExists(@"Save\a.asg"));
    }

    private static string[] Everything(string directory)
        => [.. Directory.EnumerateFileSystemEntries(directory, searchPattern: "*", searchOption: SearchOption.AllDirectories)
            .Select(entry => Path.GetRelativePath(directory, path: entry))
            .Order(StringComparer.Ordinal)];

    private static string[] Names(string directory)
        => [.. Directory.EnumerateFileSystemEntries(directory).Select(entry => Path.GetFileName(entry)).Order(StringComparer.Ordinal)];

    private static bool TryCreateMarkerFile(string path)
    {
        try
        {
            File.WriteAllBytes(path, bytes: []);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string ReadText(IFileSystem files, string path)
    {
        using Stream stream = files.Open(path, mode: FileOpenMode.Read);
        using StreamReader reader = new(stream, encoding: Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static void WriteText(IFileSystem files, string path, string text)
    {
        using Stream stream = files.Open(path, mode: FileOpenMode.Create);
        stream.Write(Encoding.UTF8.GetBytes(text));
    }

    // A user file that a delete cannot remove. Windows refuses a delete of a read-only file. Other hosts
    // refuse it when the folder cannot be written. Effective is false when the host ignores that, as for a
    // root user.
    private sealed class UndeletableFile : IDisposable
    {
        private readonly string _file;
        private readonly string _folder;
        private readonly UnixFileMode _folderMode;

        internal UndeletableFile(string file)
        {
            _file = file;
            _folder = Path.GetDirectoryName(file)!;
            if (OperatingSystem.IsWindows())
            {
                File.SetAttributes(file, fileAttributes: FileAttributes.ReadOnly);
                Effective = true;
                return;
            }

            _folderMode = File.GetUnixFileMode(_folder);
            File.SetUnixFileMode(_folder, mode: UnixFileMode.UserRead | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            string probe = Path.Combine(_folder, "probe.tmp");
            try
            {
                File.WriteAllBytes(probe, bytes: []);
                File.Delete(probe);
                Effective = false;
            }
            catch (UnauthorizedAccessException)
            {
                Effective = true;
            }
        }

        internal bool Effective { get; }

        public void Dispose()
        {
            if (OperatingSystem.IsWindows())
            {
                File.SetAttributes(_file, fileAttributes: FileAttributes.Normal);
                return;
            }

            File.SetUnixFileMode(_folder, mode: _folderMode);
        }
    }

    // A user file that cannot be moved. Windows refuses a move of a file that another handle holds without
    // delete sharing. Other hosts refuse it when the folder cannot be written. Effective is false when the
    // host ignores that, as for a root user.
    private sealed class UnmovableFile : IDisposable
    {
        private readonly FileStream? _hold;
        private readonly string _folder = "";
        private readonly UnixFileMode _folderMode;

        internal UnmovableFile(string file)
        {
            if (OperatingSystem.IsWindows())
            {
                _hold = new FileStream(file, mode: FileMode.Open, access: FileAccess.Read, share: FileShare.Read);
                Effective = true;
                return;
            }

            _folder = Path.GetDirectoryName(file)!;
            _folderMode = File.GetUnixFileMode(_folder);
            File.SetUnixFileMode(_folder, mode: UnixFileMode.UserRead | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            string probe = Path.Combine(_folder, "probe.tmp");
            try
            {
                File.WriteAllBytes(probe, bytes: []);
                File.Delete(probe);
                Effective = false;
            }
            catch (UnauthorizedAccessException)
            {
                Effective = true;
            }
        }

        internal bool Effective { get; }

        public void Dispose()
        {
            if (OperatingSystem.IsWindows())
            {
                _hold?.Dispose();
                return;
            }

            File.SetUnixFileMode(_folder, mode: _folderMode);
        }
    }

    // An installed file that cannot be read, so a copy of it fails. Windows holds it without read sharing.
    // Other hosts remove the read permission. Effective is false when the host ignores that.
    private sealed class UnreadableFile : IDisposable
    {
        private readonly FileStream? _hold;
        private readonly string _file = "";
        private readonly UnixFileMode _mode;

        internal UnreadableFile(string file)
        {
            if (OperatingSystem.IsWindows())
            {
                _hold = new FileStream(file, mode: FileMode.Open, access: FileAccess.Read, share: FileShare.None);
                Effective = true;
                return;
            }

            _file = file;
            _mode = File.GetUnixFileMode(file);
            File.SetUnixFileMode(file, mode: UnixFileMode.None);
            try
            {
                using FileStream probe = File.OpenRead(file);
                Effective = false;
            }
            catch (UnauthorizedAccessException)
            {
                Effective = true;
            }
        }

        internal bool Effective { get; }

        public void Dispose()
        {
            if (OperatingSystem.IsWindows())
            {
                _hold?.Dispose();
                return;
            }

            File.SetUnixFileMode(_file, mode: _mode);
        }
    }

    private sealed class MarkerFixture : IDisposable
    {
        private readonly ProbeDirectory _probe = new();

        // The probe changed the process directory, so a throw here disposes it before it rethrows.
        internal MarkerFixture()
        {
            try
            {
                Root = Path.Combine(_probe.Root, "root");
                User = Path.Combine(_probe.Root, "user");
                Install(Path.Combine("User", "Heroes.ahl"), text: InstalledHeroes);
                Install(Path.Combine("User", "Items.ail"), text: "items");
                Install(Path.Combine("Save", "a.asg"), text: InstalledSave);
                Install(Path.Combine("Save", "b.asg"), text: "second save");
                Install(Path.Combine("Images", "a.ilb"), text: "ilb");
                Install(Path.Combine("Docs", "a.txt"), text: "a");
                Install(Path.Combine("Docs", "b.txt"), text: "b");
                Files = new LayeredFileSystem(Root, userDirectory: User);
            }
            catch
            {
                ConstructionUndo.Call(_probe.Dispose);
                throw;
            }
        }

        internal string Base => _probe.Root;

        internal string Root { get; }

        internal string User { get; }

        internal LayeredFileSystem Files { get; private set; }

        internal string MarkerFolder => Path.Combine(User, LayeredFileSystem.DeletedFolderName);

        internal string MarkerPath(params string[] parts) => Path.Combine([MarkerFolder, .. parts]);

        // A new service over the same two folders, as after a restart of the game.
        internal void Restart() => Files = new LayeredFileSystem(Root, userDirectory: User);

        // A marker made by hand, as a player or another tool makes it. No parts after the first
        // make a file with the name of the first part.
        internal void HandMarker(params string[] parts)
        {
            string path = MarkerPath(parts);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes: []);
        }

        private void Install(string relative, string text)
        {
            string path = Path.Combine(Root, relative);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, contents: text);
        }

        public void Dispose() => _probe.Dispose();
    }
}
