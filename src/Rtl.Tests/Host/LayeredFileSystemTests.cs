using Aow.Platform;

namespace Aow.Rtl.Tests;

/// <summary>
/// Issue 771: a write never hides a file or a folder of the installed game by accident. A copy of an installed file
/// gets its final name when it is complete, and a name that a layer shows as a file is no folder and the other way
/// round. A name is found without regard to case and with both separators. These tests run on Windows, Linux and
/// macOS.
/// </summary>
public sealed class LayeredFileSystemTests
{
    private const string InstalledMap = "installed map";

    [Fact]
    public void AWriteToAnInstalledFileCopiesItThroughATemporary()
    {
        using LayerFixture fixture = new();
        // A crash in an earlier copy left this one. The new copy takes its place and moves to the final name.
        fixture.WriteUserFile(Path.Combine("Maps", "a.hsm.openaow-tmp"), text: "half");

        using (Stream stream = fixture.Files.Open("maps/a.hsm", mode: FileOpenMode.ReadWrite))
        {
            using StreamReader reader = new(stream);
            Assert.Equal(InstalledMap, reader.ReadToEnd());
        }

        Assert.Equal(["a.hsm"], fixture.UserNames("Maps"));
        Assert.Equal(InstalledMap, File.ReadAllText(Path.Combine(fixture.Root, "Maps", "a.hsm")));
    }

    [Fact]
    public void AFailedCopyLeavesNothingAtTheNameOfTheInstalledFile()
    {
        using LayerFixture fixture = new();
        // The temporary cannot be made, because a folder has its name.
        _ = Directory.CreateDirectory(Path.Combine(fixture.User, "Maps", "a.hsm.openaow-tmp"));

        AssertRefused(() => fixture.Files.Open(@"Maps\a.hsm", mode: FileOpenMode.ReadWrite));

        Assert.Equal(["a.hsm.openaow-tmp"], fixture.UserNames("Maps"));
        Assert.Equal("root", fixture.Files.Layer(@"Maps\a.hsm"));
        Assert.True(fixture.Files.FileExists(@"Maps\a.hsm"));
    }

    [Theory]
    [InlineData("readme.txt")]
    [InlineData("README.TXT")]
    [InlineData(@"Maps\a.hsm")]
    [InlineData("maps/A.HSM")]
    // A folder below the name of a file needs that name for a folder too.
    [InlineData(@"readme.txt\deep")]
    [InlineData("Maps/a.hsm/deep/deeper")]
    public void AFolderDoesNotTakeTheNameOfAnInstalledFile(string path)
    {
        using LayerFixture fixture = new();

        Assert.False(fixture.Files.CreateDirectory(path));

        fixture.AssertInstallVisible();
    }

    [Theory]
    [InlineData("Maps", false)]
    [InlineData("MAPS", false)]
    [InlineData(@"Maps\Deep", false)]
    [InlineData("maps/DEEP", false)]
    [InlineData(@"readme.txt\new.txt", false)]
    [InlineData("maps/A.HSM/deep/new.txt", false)]
    [InlineData("Maps", true)]
    [InlineData("maps/DEEP", true)]
    [InlineData(@"readme.txt\new.txt", true)]
    public void AFileDoesNotTakeTheNameOfAnInstalledFolderAndAFileIsNoFolder(string path, bool isReplacing)
    {
        using LayerFixture fixture = new();
        fixture.WriteUserFile("source.txt", text: "source");

        if (isReplacing)
        {
            Assert.False(fixture.Files.ReplaceFile("source.txt", target: path));
            Assert.False(fixture.Files.RenameFile("source.txt", target: path));
            Assert.True(fixture.Files.FileExists("source.txt"));
        }
        else
        {
            AssertRefused(() => fixture.Files.Open(path, mode: FileOpenMode.Create));
            AssertRefused(() => fixture.Files.Open(path, mode: FileOpenMode.ReadWrite));
        }

        Assert.Equal(["source.txt"], fixture.UserNames(""));
        fixture.AssertInstallVisible();
    }

    [Fact]
    public void ANameOfADeletedInstalledFileIsFreeForAFolder()
    {
        using LayerFixture fixture = new();
        Assert.True(fixture.Files.DeleteFile("readme.txt"));

        Assert.True(fixture.Files.CreateDirectory("README.txt"));
        using (fixture.Files.Open("readme.txt/new.txt", mode: FileOpenMode.Create))
        {
        }

        Assert.True(fixture.Files.DirectoryExists("readme.txt"));
        Assert.True(fixture.Files.FileExists(@"readme.txt\new.txt"));
    }

    [Fact]
    public void NewNamesBesideAndBelowTheInstalledOnesAreAllowed()
    {
        using LayerFixture fixture = new();

        Assert.True(fixture.Files.CreateDirectory(@"Maps\New"));
        using (fixture.Files.Open("maps/new/b.hsm", mode: FileOpenMode.Create))
        {
        }

        using (fixture.Files.Open("Maps/a.hsm", mode: FileOpenMode.Create))
        {
        }

        Assert.True(fixture.Files.FileExists(@"Maps\New\b.hsm"));
        Assert.Equal("user", fixture.Files.Layer("Maps/a.hsm"));
        Assert.Equal(InstalledMap, File.ReadAllText(Path.Combine(fixture.Root, "Maps", "a.hsm")));
    }

    [Fact]
    public void OneFolderForBothLayersRefusesTheSameNames()
    {
        using LayerFixture fixture = new(isOneFolder: true);

        Assert.False(fixture.Files.CreateDirectory("README.TXT"));
        AssertRefused(() => fixture.Files.Open("maps", mode: FileOpenMode.Create));
        AssertRefused(() => fixture.Files.Open("readme.txt/new.txt", mode: FileOpenMode.Create));

        fixture.AssertInstallVisible();
    }

    // The host refuses with one of these two inside one folder, and the callers handle both.
    private static void AssertRefused(Func<Stream> open)
    {
        Exception? error = Record.Exception(() =>
        {
            using Stream stream = open();
        });
        Assert.True(error is IOException or UnauthorizedAccessException, userMessage: error?.ToString() ?? "The file opened.");
    }

    private sealed class LayerFixture : IDisposable
    {
        private readonly ProbeDirectory _probe = new();

        // The probe changed the process directory, so a throw here disposes it before it rethrows.
        internal LayerFixture(bool isOneFolder = false)
        {
            try
            {
                Root = Path.Combine(_probe.Root, "root");
                User = isOneFolder ? Root : Path.Combine(_probe.Root, "user");
                Write(Path.Combine(Root, "readme.txt"), text: "readme");
                Write(Path.Combine(Root, "Maps", "a.hsm"), text: InstalledMap);
                Write(Path.Combine(Root, "Maps", "Deep", "c.hsm"), text: "deep map");
                Files = new LayeredFileSystem(Root, userDirectory: User);
            }
            catch
            {
                ConstructionUndo.Call(_probe.Dispose);
                throw;
            }
        }

        internal string Root { get; }

        internal string User { get; }

        internal LayeredFileSystem Files { get; }

        internal void WriteUserFile(string relative, string text) => Write(Path.Combine(User, relative), text: text);

        internal string[] UserNames(string relative)
            => [.. Directory.EnumerateFileSystemEntries(Path.Combine(User, relative)).Select(static entry => Path.GetFileName(entry)).Order(StringComparer.Ordinal)];

        internal void AssertInstallVisible()
        {
            Assert.True(Files.FileExists("readme.txt"));
            Assert.True(Files.FileExists(@"Maps\a.hsm"));
            Assert.True(Files.FileExists(@"Maps\Deep\c.hsm"));
        }

        private static void Write(string path, string text)
        {
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, contents: text);
        }

        public void Dispose() => _probe.Dispose();
    }
}
