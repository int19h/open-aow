using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 800. A name that the host refuses to show is not free (platform.md section 7). The layered service and the
/// physical one give the same answers.
/// </summary>
public sealed class NamePresenceTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("openaow-o800-");
    private readonly string _folder;

    public NamePresenceTests()
    {
        _ = _root.CreateSubdirectory("game");
        _folder = _root.CreateSubdirectory("user").CreateSubdirectory("Save").FullName;
        File.WriteAllText(Path.Combine(_folder, "old.oasg"), contents: "old");
        _ = Directory.CreateDirectory(Path.Combine(_folder, "folder.oasg"));
    }

    public void Dispose() => _root.Delete(true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AReadableFolderHasTakenAndFreeNames(bool isLayered)
    {
        IFileSystem files = Files(isLayered);
        Assert.Equal(NamePresence.Taken, files.PresenceOf(@"Save\old.oasg"));
        Assert.Equal(NamePresence.Taken, files.PresenceOf(@"Save\folder.oasg"));
        Assert.Equal(NamePresence.Taken, files.PresenceOf(@"Save\"));
        Assert.Equal(NamePresence.Free, files.PresenceOf(@"Save\new.oasg"));
        Assert.Equal(NamePresence.Free, files.PresenceOf(@"Missing\"));
        Assert.Equal(NamePresence.Free, files.PresenceOf(@"Missing\new.oasg"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFolderWithARefusedListIsUnreadableAndHasNoFreeName(bool isLayered)
    {
        IFileSystem files = Files(isLayered);
        using RefusedPath refused = new(_folder);
        if (!RefusedPath.IsEffective)
        {
            return;
        }

        Assert.Equal(NamePresence.Unreadable, files.PresenceOf(@"Save"));
        Assert.Equal(NamePresence.Unreadable, files.PresenceOf(@"Save\"));
        Assert.NotEqual(NamePresence.Free, files.PresenceOf(@"Save\old.oasg"));
        Assert.Equal(NamePresence.Unreadable, files.PresenceOf(@"Save\new.oasg"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFileWithARefusedContentIsNotFree(bool isLayered)
    {
        IFileSystem files = Files(isLayered);
        using RefusedPath refused = new(Path.Combine(_folder, "old.oasg"));
        Assert.Equal(NamePresence.Taken, files.PresenceOf(@"Save\old.oasg"));
    }

    /// <summary>A folder can allow the list of its names and nothing more. Windows has no such folder.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnLinuxAndMacOSANameInAFolderThatShowsOnlyItsNamesIsUnreadable(bool isLayered)
    {
        if (OperatingSystem.IsWindows() || !RefusedPath.IsEffective)
        {
            return;
        }

        IFileSystem files = Files(isLayered);
        using RefusedPath refused = new(_folder, mode: UnixFileMode.UserRead);
        Assert.Equal(NamePresence.Unreadable, files.PresenceOf(@"Save\old.oasg"));
        Assert.Equal(NamePresence.Free, files.PresenceOf(@"Save\new.oasg"));
    }

    private IFileSystem Files(bool isLayered)
    {
        string user = Path.Combine(_root.FullName, "user");
        if (isLayered)
        {
            return new LayeredFileSystem(Path.Combine(_root.FullName, "game"), userDirectory: user);
        }

        PhysicalFileSystem files = new();
        Assert.True(files.SetCurrentDirectory(user));
        return files;
    }
}
