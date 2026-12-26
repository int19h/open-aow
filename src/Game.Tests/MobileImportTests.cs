using System.Diagnostics;
using System.IO.Compression;
using Aow.Formats;
using Aow.Formats.Original;
using Aow.Game.Saves;
using Aow.Platform.Import;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 722. The start uses the importer's rule, and a Release.hss the reader cannot read is refused.
/// On Windows the case check uses the WSL filesystem, because File.Exists there tells letter case
/// apart and Win32 ignores MatchCasing. This host refuses fsutil file setCaseSensitiveInfo with
/// access denied. On Linux a temporary directory tells letter case apart. On macOS the check mounts
/// a case-sensitive APFS image, because the default disk does not tell letter case apart.
/// </summary>
public sealed class MobileImportTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("aow-mobile-import-").FullName;
    private readonly List<(string Mount, string? Image)> _caseMounts = [];

    private string Game => Path.Combine(_root, "GameData");

    private string Saves => Path.Combine(_root, "user", "Save", "keep.asg");

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
        foreach ((string mount, string? image) in _caseMounts)
        {
            if (image is not null)
            {
                DetachImage(mount);
            }

            if (Directory.Exists(mount))
            {
                Directory.Delete(mount, recursive: true);
            }

            if (image is null)
            {
                continue;
            }

            if (Directory.Exists(image))
            {
                Directory.Delete(image, recursive: true);
            }
            else if (File.Exists(image))
            {
                File.Delete(image);
            }
        }
    }

    [Fact]
    public void AHandBuiltReleaseFileReads()
    {
        FileProfile profile = FileProfile.Find("scenario-set") ?? throw new InvalidOperationException("The scenario-set profile is missing.");
        _ = GameFiles.Import(ReleaseFile(), profile, kind: "scenario-set", fileName: "Release.hss");
    }

    [Fact]
    public void AnUnreadableReleaseFileIsRefused()
    {
        PutSave();
        using MemoryStream zip = Zip(("Release/Release.hss", "release"u8.ToArray()), ("Scenario/Custom/A.hsm", "map"u8.ToArray()));
        _ = Assert.Throws<GameImportException>(() => GameDataImporter.Import(zip, folder: Game));
        Assert.Equal("kept", File.ReadAllText(Saves));
        Assert.False(Directory.Exists(Game));
    }

    [Fact]
    public void AStartRefusesAReleaseFileTheReaderCannotRead()
    {
        PutNames(body: "release"u8.ToArray());
        Assert.False(GameDataImporter.FindGame(Game));
    }

    [Fact]
    public void AFailedStartOffersImportAgainAndAGoodCopyReplacesOnlyTheGame()
    {
        PutNames(body: ReleaseFile());
        PutSave();
        GameDataImporter.OfferAgain(Game);
        Assert.False(GameDataImporter.FindGame(Game));
        Assert.Equal("kept", File.ReadAllText(Saves));

        using MemoryStream zip = Zip(("Release/Release.hss", ReleaseFile()), ("Scenario/Custom/A.hsm", "map"u8.ToArray()));
        GameDataImporter.Import(zip, folder: Game);
        Assert.False(File.Exists(Game + ".reimport"));
        Assert.True(GameDataImporter.FindGame(Game));
        Assert.Equal("kept", File.ReadAllText(Saves));
    }

    [Fact]
    public void ACancelledSecondImportLeavesTheSavesAndTheOffer()
    {
        PutNames(body: ReleaseFile());
        PutSave();
        GameDataImporter.OfferAgain(Game);
        Assert.False(GameDataImporter.FindGame(Game));
        Assert.True(File.Exists(Game + ".reimport"));
        Assert.Equal("kept", File.ReadAllText(Saves));
        Assert.True(File.Exists(Path.Combine(Game, "Release", "Release.hss")));
    }

    [Fact]
    public void APlayerFileIsNotAFailureOfTheGameData()
    {
        PutSave();
        Assert.False(GameDataImporter.IsGameDataFailure(FileError(Saves, layer: "user"), gameFolder: Game));
        Assert.False(GameDataImporter.IsGameDataFailure(new InvalidOperationException("outer", innerException: FileError(Saves, layer: "user")), gameFolder: Game));
        Assert.False(GameDataImporter.IsGameDataFailure(new ConversionException(new FormatDiagnostic(Codes.Corrupt, Message: "refused") { File = Saves }), gameFolder: Game));
    }

    [Fact]
    public void AFailureWithNoFileIsNotAFailureOfTheGameData()
    {
        Assert.False(GameDataImporter.IsGameDataFailure(new ConversionException(new FormatDiagnostic(Codes.Corrupt, Message: "refused")), gameFolder: Game));
        Assert.False(GameDataImporter.IsGameDataFailure(new IOException("The disk is full."), gameFolder: Game));
    }

    [Fact]
    public void AGameFileAndAnAmbiguousInstallAreFailuresOfTheGameData()
    {
        string release = Path.Combine(Game, "Release", "Release.hss");
        Assert.True(GameDataImporter.IsGameDataFailure(FileError(release, layer: "root"), gameFolder: Game));
        Assert.True(GameDataImporter.IsGameDataFailure(new ConversionException(new FormatDiagnostic(Codes.Corrupt, Message: "refused") { File = release }), gameFolder: Game));
        Assert.True(GameDataImporter.IsGameDataFailure(new IOException("Ambiguous install name: Release"), gameFolder: Game));
    }

    [Fact]
    public void TheImportOfferIsOneStart()
    {
        PutNames(body: ReleaseFile());
        PutSave();
        GameDataImporter.OfferAgain(Game);
        Assert.True(GameDataImporter.TakeImportOffer(Game));
        Assert.False(File.Exists(Game + ".reimport"));
        Assert.True(GameDataImporter.FindGame(Game));
        Assert.Equal("kept", File.ReadAllText(Saves));
    }

    [Fact]
    public void ThePhoneSourcesAskBeforeTheHostAndDropTheOfferWhenTheScreenOpens()
    {
        string root = TestData.RepositoryRoot ?? throw new InvalidOperationException("The repository root is missing.");
        string gameStart = File.ReadAllText(Path.Combine(root, "src", "Android", "GameStart.cs"));
        int ready = gameStart.IndexOf("ReadyToPlay", comparisonType: StringComparison.Ordinal);
        int created = gameStart.IndexOf("Directory.CreateDirectory", comparisonType: StringComparison.Ordinal);
        int host = gameStart.IndexOf("SdlHost.ForPlayer", comparisonType: StringComparison.Ordinal);
        Assert.True(ready >= 0 && created > ready && host > ready);
        string main = File.ReadAllText(Path.Combine(root, "src", "Android", "MainActivity.cs"));
        int import = main.IndexOf("typeof(ImportActivity)", comparisonType: StringComparison.Ordinal);
        int exit = main.IndexOf("JavaSystem.Exit", comparisonType: StringComparison.Ordinal);
        Assert.True(import >= 0 && exit > import);
        string activity = File.ReadAllText(Path.Combine(root, "src", "Android", "ImportActivity.cs"));
        Assert.Contains("savedInstanceState is not null", activity, comparisonType: StringComparison.Ordinal);
        Assert.Contains("TakeImportOffer", activity, comparisonType: StringComparison.Ordinal);
        string ios = File.ReadAllText(Path.Combine(root, "src", "Ios", "Program.cs"));
        Assert.Contains("Your saved games are kept.", ios, comparisonType: StringComparison.Ordinal);
        Assert.Contains("TakeImportOffer", ios, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("Saved games stay in:", ios, comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void AMixedCaseGameIsPresentForTheStart()
    {
        string folder = CaseSensitiveDirectory();
        _ = Directory.CreateDirectory(Path.Combine(folder, "RELEASE"));
        File.WriteAllBytes(Path.Combine(folder, "RELEASE", "release.HSS"), bytes: ReleaseFile());
        _ = Directory.CreateDirectory(Path.Combine(folder, "Scenario", "Custom"));
        Assert.False(File.Exists(Path.Combine(folder, "Release", "Release.hss")), userMessage: "The exact spelling exists, so this directory does not tell letter case apart.");
        string? shipped = ConfiguredPaths.MissingShippedContent(folder);
        if (OperatingSystem.IsWindows())
        {
            // Win32 matches names itself and ignores EnumerationOptions.MatchCasing.
            Assert.False(GameDataImporter.FindGame(folder));
            Assert.NotNull(shipped);
        }
        else
        {
            Assert.True(GameDataImporter.FindGame(folder));
            Assert.NotNull(shipped);
        }
    }

    private static GameFileErrorException FileError(string path, string layer)
        => new(new FileLogRecord(path, layer: layer, report: new GameFileReport
        {
            Operation = "open",
            Profile = GameProfile.WorldMap,
            Error = new FormatDiagnostic(Codes.Corrupt, Message: "refused") { File = path },
        }));

    private void PutSave()
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(Saves)!);
        File.WriteAllText(Saves, contents: "kept");
    }

    private void PutNames(byte[] body)
    {
        string release = Path.Combine(Game, "Release");
        _ = Directory.CreateDirectory(release);
        _ = Directory.CreateDirectory(Path.Combine(Game, "Scenario", "Custom"));
        File.WriteAllBytes(Path.Combine(release, "Release.hss"), bytes: body);
    }

    private string CaseSensitiveDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            return WindowsCaseDirectory();
        }

        if (OperatingSystem.IsMacOS())
        {
            return MacCaseDirectory();
        }

        string created = Directory.CreateTempSubdirectory("aow-case-").FullName;
        _caseMounts.Add((created, null));
        ProveCaseApart(created);
        return created;
    }

    private string WindowsCaseDirectory()
    {
        string name = "aow-g722-" + Guid.NewGuid().ToString("N");
        string linux = "/tmp/" + name;
        string windows = RunTool(
            fileName: "wsl.exe",
            arguments: ["-e", "bash", "-lc", $"mkdir -p {linux} && wslpath -w {linux}"]);
        _caseMounts.Add((windows, null));
        ProveCaseApart(windows);
        return windows;
    }

    private string MacCaseDirectory()
    {
        string name = "aow-g722-" + Guid.NewGuid().ToString("N");
        string image = Path.Combine(Path.GetTempPath(), name + ".sparseimage");
        string mount = Path.Combine(Path.GetTempPath(), name);
        _ = Directory.CreateDirectory(mount);
        _caseMounts.Add((mount, image));
        _ = RunTool(
            fileName: "/usr/bin/hdiutil",
            arguments: ["create", "-size", "20m", "-fs", "Case-sensitive APFS", "-volname", name, "-type", "SPARSE", "-quiet", image]);
        _ = RunTool(
            fileName: "/usr/bin/hdiutil",
            arguments: ["attach", image, "-nobrowse", "-mountpoint", mount]);
        ProveCaseApart(mount);
        return mount;
    }

    private static string RunTool(string fileName, IReadOnlyList<string> arguments)
    {
        ProcessStartInfo start = new()
        {
            FileName = fileName,
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start) ?? throw new InvalidOperationException($"{fileName} did not start.");
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            string detail = error.Length == 0 ? output : error;
            throw new InvalidOperationException(detail.Length == 0 ? $"{fileName} failed." : detail.Trim());
        }

        return output.Trim();
    }

    private static void DetachImage(string mount)
    {
        ProcessStartInfo start = new()
        {
            FileName = "/usr/bin/hdiutil",
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add("detach");
        start.ArgumentList.Add(mount);
        start.ArgumentList.Add("-force");
        using Process? process = Process.Start(start);
        if (process is null)
        {
            return;
        }

        _ = process.StandardOutput.ReadToEnd();
        _ = process.StandardError.ReadToEnd();
        process.WaitForExit();
    }

    private static void ProveCaseApart(string directory)
    {
        string spelled = Path.Combine(directory, "Aa.txt");
        File.WriteAllText(spelled, contents: "A");
        Assert.False(File.Exists(Path.Combine(directory, "aa.txt")), userMessage: "The directory does not tell letter case apart.");
        File.Delete(spelled);
    }

    // Header 52, one outer entry, an empty GamePack table, and the CRC-32 the reader checks.
    internal static byte[] ReleaseFile()
    {
        byte[] file = new byte[60];
        file[0] = 52;
        file[4] = 4;
        "HSS"u8.CopyTo(file.AsSpan(5, length: 3));
        file[52] = 1;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(56), value: Crc32.Compute(file.AsSpan(0, length: 56)));
        return file;
    }

    private static MemoryStream Zip(params (string Name, byte[] Body)[] files)
    {
        MemoryStream stream = new();
        using (ZipArchive zip = new(stream, mode: ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach ((string name, byte[] body) in files)
            {
                using Stream entry = zip.CreateEntry(name).Open();
                entry.Write(body);
            }
        }

        stream.Position = 0;
        return stream;
    }
}
