using System.Diagnostics;
using System.IO.Compression;
using Aow.Formats;
using Aow.Formats.Json;
using Aow.Formats.Tree;
using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Draw.Images;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Platform;
using Aow.Platform.Import;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>
/// A copy of the installed game with one file missing or cut, and a save loaded after the hero
/// set failed to read. The cases skip when the installed game is absent.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class GameContentStartTests
{
    [Fact]
    public void TheStartListCoversWhatTheTitleOpens()
    {
        foreach (string name in InstalledWindowGate.MainFormStartupFiles)
        {
            Assert.Contains(GameContent.Required, required => required.Equals(name, comparisonType: StringComparison.OrdinalIgnoreCase));
        }
    }

    [SkippableFact]
    public void AMissingFileOfEachClassRefusesTheStartAndNamesItself()
    {
        SkipWithoutGame();
        using CopyHold copy = CopyHold.Create();
        AssertMissing(copy, relative: "Release/HERORES.PFS");
        AssertMissing(copy, relative: "Images/General.ilb");
        AssertMissing(copy, relative: "Dict/ResStr.mld");
        AssertMissing(copy, relative: "Release/Release.hss");
    }

    [SkippableFact]
    public void ACutFileKeepsTheStartExceptForRelease()
    {
        SkipWithoutGame();
        using CopyHold copy = CopyHold.Create();
        Cut(copy, relative: "Release/Ability.pfs");
        Assert.True(GameDataImporter.CanStart(copy.Folder));
        Restore(copy, relative: "Release/Ability.pfs");

        Cut(copy, relative: "Images/General.ilb");
        Assert.True(GameDataImporter.CanStart(copy.Folder));
        Restore(copy, relative: "Images/General.ilb");

        Cut(copy, relative: "Dict/ResStr.mld");
        Assert.True(GameDataImporter.CanStart(copy.Folder));
        Restore(copy, relative: "Dict/ResStr.mld");

        Cut(copy, relative: "Release/Release.hss");
        WarningLogger logs = new();
        using IDisposable scope = logs.Isolate();
        Assert.False(GameDataImporter.CanStart(copy.Folder));
        Assert.Equal(ImportScreenText.DamagedCopy, GameDataImporter.LastRefusal);
        Assert.Contains(logs.Texts, text => text.Contains("Release.hss was refused", comparisonType: StringComparison.Ordinal));
    }

    [SkippableFact]
    public void APartialZipLeavesThePresentCopy()
    {
        SkipWithoutGame();
        using CopyHold copy = CopyHold.Create();
        string kept = Path.Combine(copy.Folder, "Images", "General.ilb");
        long length = new FileInfo(kept).Length;
        using MemoryStream zip = ZipOf(copy.Folder, include: relative => relative.StartsWith("Release/", comparisonType: StringComparison.OrdinalIgnoreCase) || relative.StartsWith("Scenario/", comparisonType: StringComparison.OrdinalIgnoreCase));
        GameImportException error = Assert.Throws<GameImportException>(() => GameDataImporter.Import(zip, folder: copy.Folder));
        Assert.Equal(ImportScreenText.Incomplete, error.Message);
        Assert.Equal(length, new FileInfo(kept).Length);
        Assert.True(GameDataImporter.CanStart(copy.Folder));
    }

    [SkippableFact]
    public void AZipWithACutReleaseLeavesThePresentCopy()
    {
        SkipWithoutGame();
        using CopyHold copy = CopyHold.Create();
        string release = Path.Combine(copy.Folder, "Release", "Release.hss");
        byte[] kept = File.ReadAllBytes(release);
        using MemoryStream zip = ZipOf(copy.Folder, include: relative => true, cutRelease: true);
        GameImportException error = Assert.Throws<GameImportException>(() => GameDataImporter.Import(zip, folder: copy.Folder));
        Assert.Equal(ImportScreenText.DamagedCopy, error.Message);
        Assert.Equal(kept, File.ReadAllBytes(release));
    }

    [SkippableFact]
    public async Task AFreshProcessReadsTheRealReleaseFile()
    {
        SkipWithoutGame();
        using CopyHold copy = CopyHold.Create();
        string zipPath = Path.Combine(copy.Root, "game.zip");
        using (FileStream file = File.Create(zipPath))
        {
            using ZipArchive zip = new(file, mode: ZipArchiveMode.Create);
            foreach (string relative in CopiedNames())
            {
                string source = Path.Combine(copy.Folder, relative.Replace('/', Path.DirectorySeparatorChar));
                ZipArchiveEntry entry = zip.CreateEntry(relative);
                using Stream written = entry.Open();
                using FileStream read = File.OpenRead(source);
                read.CopyTo(written);
            }
        }

        string dll = typeof(GameContentStartTests).Assembly.Location;
        ProcessStartInfo start = new()
        {
            FileName = "dotnet",
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add("exec");
        start.ArgumentList.Add(dll);
        start.ArgumentList.Add("--release-probe");
        start.ArgumentList.Add(copy.Folder);
        start.ArgumentList.Add(zipPath);
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("dotnet did not start.");
        Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
        Task<string> errorTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(milliseconds: 180_000))
        {
            process.Kill(entireProcessTree: true);
            throw new InvalidOperationException("The release probe did not finish.");
        }

        string output = await outputTask;
        string errorOutput = await errorTask;

        Assert.True(process.ExitCode == 0, userMessage: output + errorOutput);
        Assert.Contains("RELEASE_READ=ok", output, comparisonType: StringComparison.Ordinal);
        Assert.Contains("CAN_START=true", output, comparisonType: StringComparison.Ordinal);
        Assert.Contains("IMPORT=ok", output, comparisonType: StringComparison.Ordinal);
    }

    [SkippableFact]
    public void AGoodSaveWithAMissingHeroSetIsNotCalledCorrupt()
    {
        SkipWithoutGame();
        string? save = TestData.Save(TestData.PlayedSaveName);
        Skip.If(save is null || !File.Exists(save), reason: TestData.MissingSaveMessage(TestData.PlayedSaveName) ?? "The played save is absent.");
        using CopyHold copy = CopyHold.Create();
        string heroes = Path.Combine(copy.Folder, "Release", "HERORES.PFS");
        File.Delete(heroes);
        string user = Path.Combine(copy.Root, "user");
        string savedDirectory = Directory.GetCurrentDirectory();
        IFileSystem savedFiles = RtlHost.Files;
        string savedExe = LegacyApplication.Application.ExeName;
        string savedImage = ImageLibraries.BaseImageLibraryPath;
        string savedSound = AudioHost.BaseSoundEnginePath;
        string savedLocalization = LocalizationRuntime.StartupDirectory;
        StrategicMap? savedMap = EngineFixture.Engine.StrategicMap;
        GamePack? savedPack = EngineFixture.Engine.GamePack;
        CombatMap? savedCombat = EngineFixture.Engine.CombatMap;
        Action<string> savedMessage = LegacyApplication.MessageHandler;
        List<string> shown = [];
        List<FileLogRecord> records = [];
        Action<FileLogRecord>? previousLog = FileBoundary.Log;
        GameEngine? engine = null;
        try
        {
            LegacyApplication.MessageHandler = shown.Add;
            LayeredFileSystem layered = new(copy.Folder, userDirectory: user);
            _ = layered.SetCurrentDirectory(copy.Folder);
            RtlHost.Files = layered;
            LegacyApplication.Application.ExeName = Path.Combine(copy.Folder, "AoW.exe");
            Startup.InitializeAll();
            engine = Startup.CreateEngine(PlayerInput.Unattended);
            NullSoundSystem.Install();
            CombatClasses.Register(engine);
            engine.Registry.SetAutoSave(false);
            FileBoundary.Log = records.Add;
            _ = engine.InitializeHexSpriteSet($"{engine.StartupDirectory}RELEASE\\RELEASE.HSS", progress: null);
            string staged = InstalledSave.Stage(user);
            List<DroppedObject> dropped = [];
            _ = engine.LoadHsm(staged, edit: false, progress: null, profile: GameProfile.WorldMap, dropped: dropped);
            bool namedHeroes = false;
            foreach (FileLogRecord record in records)
            {
                string text = record.ToString();
                if (!text.Contains("HERORES", comparisonType: StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                namedHeroes = true;
                Assert.DoesNotContain("E_CORRUPT", text, comparisonType: StringComparison.Ordinal);
                Assert.DoesNotContain("corrupt", text, comparisonType: StringComparison.OrdinalIgnoreCase);
            }

            Assert.True(namedHeroes, userMessage: "No log record names HERORES.");
        }
        finally
        {
            FileBoundary.Log = previousLog;
            try
            {
                engine?.Dispose();
            }
            finally
            {
                Directory.SetCurrentDirectory(savedDirectory);
                RtlHost.Files = savedFiles;
                LegacyApplication.Application.ExeName = savedExe;
                ImageLibraries.BaseImageLibraryPath = savedImage;
                AudioHost.BaseSoundEnginePath = savedSound;
                LocalizationRuntime.StartupDirectory = savedLocalization;
                EngineFixture.Engine.StrategicMap = savedMap;
                EngineFixture.Engine.GamePack = savedPack;
                EngineFixture.Engine.CombatMap = savedCombat;
                LegacyApplication.MessageHandler = savedMessage;
            }
        }
    }

    [SkippableFact]
    public void TheCampaignMapListMatchesTheTwoCampaigns()
    {
        SkipWithoutGame();
        string root = ConfiguredPaths.ConfiguredFullGameRoot ?? throw new InvalidOperationException("AOW_GAME_ROOT is not set.");
        HashSet<string> named = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (string campaign in (string[])["Scenario/Campaign/Keepers.CAM", "Scenario/Campaign/Storm.CAM"])
        {
            string? located = GameContent.Located(root, relative: campaign);
            Skip.If(located is null, reason: campaign + " is absent.");
            if (located is null)
            {
                return;
            }

            foreach (string fileName in ScenarioFileNames(File.ReadAllBytes(located)))
            {
                _ = named.Add("Scenario/Campaign/" + fileName);
            }
        }

        Assert.Equal(named.Count, GameContent.CampaignMaps.Count);
        foreach (string relative in GameContent.CampaignMaps)
        {
            Assert.Contains(named, name => name.Equals(relative, comparisonType: StringComparison.OrdinalIgnoreCase));
        }
    }

    [SkippableFact]
    public void AMissingCampaignMapIsLoggedAndAZipWithoutItLeavesTheCopy()
    {
        SkipWithoutGame();
        using CopyHold copy = CopyHold.Create();
        const string relative = "Scenario/Campaign/Elf1.csm";
        string? located = GameContent.Located(copy.Folder, relative: relative);
        Assert.NotNull(located);
        File.Delete(located);
        WarningLogger logs = new();
        using (IDisposable scope = logs.Isolate())
        {
            Assert.True(GameDataImporter.CanStart(copy.Folder));
            Assert.Null(GameDataImporter.LastRefusal);
            Assert.Contains(logs.Texts, text => text.Contains(relative, comparisonType: StringComparison.OrdinalIgnoreCase));
        }

        Restore(copy, relative: relative);
        using MemoryStream zip = ZipOf(copy.Folder, include: name => !name.Equals(relative, comparisonType: StringComparison.OrdinalIgnoreCase));
        GameImportException error = Assert.Throws<GameImportException>(() => GameDataImporter.Import(zip, folder: copy.Folder));
        Assert.Equal(ImportScreenText.Incomplete, error.Message);
        Assert.NotNull(GameContent.Located(copy.Folder, relative: relative));
        Assert.True(GameDataImporter.CanStart(copy.Folder));
    }

    [Fact]
    public void TheStartDoesNotOpenTitleScr()
    {
        Assert.Contains(GameContent.Required, name => name.Equals("Int/TitleScr.ILB", comparisonType: StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(InstalledWindowGate.MainFormStartupFiles, name => name.Contains("TitleScr", comparisonType: StringComparison.OrdinalIgnoreCase));
    }

    [SkippableFact]
    public void AHalfTitleScreenStillFailsTheLengthCheck()
    {
        SkipWithoutGame();
        string root = ConfiguredPaths.ConfiguredFullGameRoot ?? throw new InvalidOperationException("AOW_GAME_ROOT is not set.");
        string? source = GameContent.Located(root, relative: "Int/TitleScr.ILB");
        Assert.NotNull(source);
        byte[] half = HalfOf(File.ReadAllBytes(source));
        using ImageLibrary library = new(null);
        using MemoryStream stream = new(half);
        EndOfStreamException error = Assert.Throws<EndOfStreamException>(() => library.LoadFromStream(stream));
        Assert.Contains("shorter than the length", error.Message, comparisonType: StringComparison.Ordinal);
    }

    [SkippableFact]
    public void AVersion3LibraryIgnoresAStaleLength()
    {
        SkipWithoutGame();
        string root = ConfiguredPaths.ConfiguredFullGameRoot ?? throw new InvalidOperationException("AOW_GAME_ROOT is not set.");
        string? source = GameContent.Located(root, relative: "Images/Effects/ExplSmll.ILB");
        Assert.NotNull(source);
        byte[] body = File.ReadAllBytes(source);
        float version = BitConverter.ToSingle(body, startIndex: 8);
        Assert.True(version < 4f, userMessage: $"ExplSmll.ILB reports version {version}.");
        BitConverter.GetBytes(body.Length + 64).CopyTo(body, index: 20);
        using ImageLibrary library = new(null);
        using MemoryStream stream = new(body);
        Exception? error = Record.Exception(() => library.LoadFromStream(stream));
        Assert.Null(error);
    }

    [SkippableFact]
    public void AHalfImageLibraryIsRecordedAndAPlayerLibraryKeepsItsMessage()
    {
        SkipWithoutGame();
        string root = ConfiguredPaths.ConfiguredFullGameRoot ?? throw new InvalidOperationException("AOW_GAME_ROOT is not set.");
        string? source = GameContent.Located(root, relative: "Int/GenericF.ILB");
        Assert.NotNull(source);
        byte[] half = HalfOf(File.ReadAllBytes(source));
        string temp = Directory.CreateTempSubdirectory("aow-g722-ilb-").FullName;
        IFileSystem savedFiles = RtlHost.Files;
        string savedImage = ImageLibraries.BaseImageLibraryPath;
        Action<string> savedMessage = LegacyApplication.MessageHandler;
        try
        {
            RtlHost.Files = new PhysicalFileSystem();
            GameReadFailures.Clear();
            using ImageLibrary library = new(null);
            using (MemoryStream stream = new(half))
            {
                EndOfStreamException error = Assert.Throws<EndOfStreamException>(() => library.LoadFromStream(stream));
                Assert.Contains("shorter than the length", error.Message, comparisonType: StringComparison.Ordinal);
            }

            string gameDir = Path.Combine(temp, "Int");
            _ = Directory.CreateDirectory(gameDir);
            File.WriteAllBytes(Path.Combine(gameDir, "GenericF.ILB"), bytes: half);
            ImageLibraries.BaseImageLibraryPath = gameDir + Path.DirectorySeparatorChar;
            List<string> shown = [];
            LegacyApplication.MessageHandler = shown.Add;
            library.ComponentState |= ComponentStates.Loading;
            // A bare name is resolved against the current directory. The call names the file that was written.
            library.SetFileName(Path.Combine(gameDir, "GenericF.ILB"));
            Assert.Empty(shown);
            Assert.Contains("GenericF.ILB", GameReadFailures.Text, comparisonType: StringComparison.OrdinalIgnoreCase);

            GameReadFailures.Clear();
            string userDir = Path.Combine(temp, "User");
            _ = Directory.CreateDirectory(userDir);
            File.WriteAllBytes(Path.Combine(userDir, "GenericF.ILB"), bytes: half);
            ImageLibraries.BaseImageLibraryPath = userDir + Path.DirectorySeparatorChar;
            shown.Clear();
            library.SetFileName(Path.Combine(userDir, "GenericF.ILB"));
            Assert.Contains(shown, text => text.StartsWith("Error loading:", comparisonType: StringComparison.Ordinal));
            Assert.False(GameReadFailures.Any);
        }
        finally
        {
            GameReadFailures.Clear();
            LegacyApplication.MessageHandler = savedMessage;
            ImageLibraries.BaseImageLibraryPath = savedImage;
            RtlHost.Files = savedFiles;
            Directory.Delete(temp, recursive: true);
        }
    }

    [SkippableFact]
    public void AHalfDictionaryIsRecordedAndAPlayerDictionaryIsNot()
    {
        SkipWithoutGame();
        string root = ConfiguredPaths.ConfiguredFullGameRoot ?? throw new InvalidOperationException("AOW_GAME_ROOT is not set.");
        string? source = GameContent.Located(root, relative: "Dict/ResStr.mld");
        Assert.NotNull(source);
        byte[] half = HalfOf(File.ReadAllBytes(source));
        string temp = Directory.CreateTempSubdirectory("aow-g722-mld-").FullName;
        IFileSystem savedFiles = RtlHost.Files;
        try
        {
            RtlHost.Files = new PhysicalFileSystem();
            GameReadFailures.Clear();
            string gameFile = Path.Combine(temp, "Dict", "ResStr.mld");
            _ = Directory.CreateDirectory(Path.GetDirectoryName(gameFile)!);
            File.WriteAllBytes(gameFile, bytes: half);
            MldDictionary dictionary = new();
            Assert.NotNull(Record.Exception(() => dictionary.Open(gameFile)));
            Assert.Contains("ResStr.mld", GameReadFailures.Text, comparisonType: StringComparison.OrdinalIgnoreCase);

            GameReadFailures.Clear();
            string playerFile = Path.Combine(temp, "User", "ResStr.mld");
            _ = Directory.CreateDirectory(Path.GetDirectoryName(playerFile)!);
            File.WriteAllBytes(playerFile, bytes: half);
            Assert.NotNull(Record.Exception(() => dictionary.Open(playerFile)));
            Assert.False(GameReadFailures.Any);
        }
        finally
        {
            GameReadFailures.Clear();
            RtlHost.Files = savedFiles;
            Directory.Delete(temp, recursive: true);
        }
    }

    [SkippableFact]
    public void AHalfSetAndHalfLibrariesAreRecordedWithoutAUnitBox()
    {
        SkipWithoutGame();
        using CopyHold copy = CopyHold.Create();
        Half(copy, relative: "Images/General.ilb");
        Half(copy, relative: "Release/Unitres.pfs");
        Half(copy, relative: "Release/HEROES.PFS");
        Half(copy, relative: "Release/ITEMS.PFS");
        string user = Path.Combine(copy.Root, "user");
        string savedDirectory = Directory.GetCurrentDirectory();
        IFileSystem savedFiles = RtlHost.Files;
        string savedExe = LegacyApplication.Application.ExeName;
        string savedImage = ImageLibraries.BaseImageLibraryPath;
        string savedSound = AudioHost.BaseSoundEnginePath;
        string savedLocalization = LocalizationRuntime.StartupDirectory;
        StrategicMap? savedMap = EngineFixture.Engine.StrategicMap;
        GamePack? savedPack = EngineFixture.Engine.GamePack;
        CombatMap? savedCombat = EngineFixture.Engine.CombatMap;
        Action<string> savedMessage = LegacyApplication.MessageHandler;
        List<string> shown = [];
        GameEngine? engine = null;
        GameReadFailures.Clear();
        try
        {
            LegacyApplication.MessageHandler = shown.Add;
            LayeredFileSystem layered = new(copy.Folder, userDirectory: user);
            _ = layered.SetCurrentDirectory(copy.Folder);
            RtlHost.Files = layered;
            LegacyApplication.Application.ExeName = Path.Combine(copy.Folder, "AoW.exe");
            Startup.InitializeAll();
            engine = Startup.CreateEngine(PlayerInput.Unattended);
            NullSoundSystem.Install();
            CombatClasses.Register(engine);
            engine.Registry.SetAutoSave(false);
            _ = engine.InitializeHexSpriteSet($"{engine.StartupDirectory}RELEASE\\RELEASE.HSS", progress: null);
            Assert.DoesNotContain(shown, text => text.Contains("Used unit missing", comparisonType: StringComparison.Ordinal));
            Assert.Contains("UNITRES.PFS", GameReadFailures.Text, comparisonType: StringComparison.OrdinalIgnoreCase);
            Assert.Contains("GENERAL.ILB", GameReadFailures.Text, comparisonType: StringComparison.OrdinalIgnoreCase);
            Restore(copy, relative: "Release/Unitres.pfs");
            shown.Clear();
            _ = engine.LoadHss($"{engine.StartupDirectory}RELEASE\\RELEASE.HSS", edit: false, progress: null, profile: GameProfile.ScenarioSet);
            Assert.DoesNotContain(shown, text => text.Contains("Used unit missing", comparisonType: StringComparison.Ordinal));
            Assert.Contains("HEROES.PFS", GameReadFailures.Text, comparisonType: StringComparison.OrdinalIgnoreCase);
            Assert.Contains("ITEMS.PFS", GameReadFailures.Text, comparisonType: StringComparison.OrdinalIgnoreCase);
            Assert.Contains("GENERAL.ILB", GameReadFailures.Text, comparisonType: StringComparison.OrdinalIgnoreCase);
            string damaged = ImportScreenText.DamagedFiles();
            Assert.Contains("HEROES.PFS", damaged, comparisonType: StringComparison.OrdinalIgnoreCase);
            Assert.Contains("GENERAL.ILB", damaged, comparisonType: StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            GameReadFailures.Clear();
            try
            {
                engine?.Dispose();
            }
            finally
            {
                Directory.SetCurrentDirectory(savedDirectory);
                RtlHost.Files = savedFiles;
                LegacyApplication.Application.ExeName = savedExe;
                ImageLibraries.BaseImageLibraryPath = savedImage;
                AudioHost.BaseSoundEnginePath = savedSound;
                LocalizationRuntime.StartupDirectory = savedLocalization;
                EngineFixture.Engine.StrategicMap = savedMap;
                EngineFixture.Engine.GamePack = savedPack;
                EngineFixture.Engine.CombatMap = savedCombat;
                LegacyApplication.MessageHandler = savedMessage;
            }
        }
    }

    [SkippableFact]
    public void ACutTargetLibraryIsNamedOnceAndALaterLoadKeepsItsOwnReason()
    {
        SkipWithoutGame();
        using CopyHold copy = CopyHold.Create();
        string sourceRoot = ConfiguredPaths.ConfiguredFullGameRoot ?? throw new InvalidOperationException("AOW_GAME_ROOT is not set.");
        string? targhex = GameContent.Located(sourceRoot, relative: "Images/TargHex.ILB");
        Assert.NotNull(targhex);
        CopyForWriting(targhex, target: Path.Combine(copy.Folder, "Images", "TargHex.ILB"), overwrite: false);
        Half(copy, relative: "Images/TargHex.ILB");
        string user = Path.Combine(copy.Root, "user");
        string savedDirectory = Directory.GetCurrentDirectory();
        IFileSystem savedFiles = RtlHost.Files;
        string savedExe = LegacyApplication.Application.ExeName;
        string savedImage = ImageLibraries.BaseImageLibraryPath;
        string savedSound = AudioHost.BaseSoundEnginePath;
        string savedLocalization = LocalizationRuntime.StartupDirectory;
        StrategicMap? savedMap = EngineFixture.Engine.StrategicMap;
        GamePack? savedPack = EngineFixture.Engine.GamePack;
        CombatMap? savedCombat = EngineFixture.Engine.CombatMap;
        Action<string> savedMessage = LegacyApplication.MessageHandler;
        List<string> shown = [];
        GameEngine? engine = null;
        GameReadFailures.Clear();
        try
        {
            LegacyApplication.MessageHandler = shown.Add;
            LayeredFileSystem layered = new(copy.Folder, userDirectory: user);
            _ = layered.SetCurrentDirectory(copy.Folder);
            RtlHost.Files = layered;
            LegacyApplication.Application.ExeName = Path.Combine(copy.Folder, "AoW.exe");
            Startup.InitializeAll();
            engine = Startup.CreateEngine(PlayerInput.Unattended);
            NullSoundSystem.Install();
            Assert.False(GameReadFailures.StartAny);
            Assert.DoesNotContain("TARGHEX", GameReadFailures.Text, comparisonType: StringComparison.OrdinalIgnoreCase);
            ImportScreenText.WatchLateFiles(copy.Folder, offerAgain: true);
            CustomImageLibrary? library = engine.GamePack.ImageLibraryManager.LinkToImageLibrary(ImageLibraryManagerCategories.Disk, fileName: "TargHex.ILB");
            Assert.NotNull(library);
            Assert.Empty(shown);
            GameReadFailures.ShowPending();
            string message = Assert.Single(shown);
            Assert.Contains("TARGHEX.ILB", message, comparisonType: StringComparison.OrdinalIgnoreCase);
            Assert.Contains("is damaged", message, comparisonType: StringComparison.Ordinal);
            Assert.Contains("pictures", message, comparisonType: StringComparison.Ordinal);
            Assert.Contains("The next start offers to add the game files again.", message, comparisonType: StringComparison.Ordinal);
            Assert.True(File.Exists(copy.Folder + ".reimport"));
            _ = engine.GamePack.ImageLibraryManager.LinkToImageLibrary(ImageLibraryManagerCategories.Disk, fileName: "TargHex.ILB");
            GameReadFailures.ShowPending();
            _ = Assert.Single(shown);

            // A missing save still opens a load window, so the library noted before this open is not this load.
            string save = Path.Combine(user, "Save", "good.asg");
            _ = FileBoundary.Open(save, profile: GameProfile.WorldMap);
            FileLogRecord recorded = FileBoundary.RecordLoadFailure(save, profile: GameProfile.WorldMap, operation: "open", error: new InvalidOperationException("The unit list has no member."));
            FormatDiagnostic diagnostic = recorded.Report.Error ?? throw new InvalidOperationException("The load recorded no diagnostic.");
            string sentence = diagnostic.PlayerSentence();
            Assert.Contains("The unit list has no member.", sentence, comparisonType: StringComparison.Ordinal);
            Assert.DoesNotContain("TARGHEX", sentence, comparisonType: StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("damaged or incomplete", sentence, comparisonType: StringComparison.Ordinal);
            Assert.Contains(Codes.Type, diagnostic.ToString(), comparisonType: StringComparison.Ordinal);
            Assert.Contains("TARGHEX", GameReadFailures.Text, comparisonType: StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            GameReadFailures.Clear();
            try
            {
                engine?.Dispose();
            }
            finally
            {
                Directory.SetCurrentDirectory(savedDirectory);
                RtlHost.Files = savedFiles;
                LegacyApplication.Application.ExeName = savedExe;
                ImageLibraries.BaseImageLibraryPath = savedImage;
                AudioHost.BaseSoundEnginePath = savedSound;
                LocalizationRuntime.StartupDirectory = savedLocalization;
                EngineFixture.Engine.StrategicMap = savedMap;
                EngineFixture.Engine.GamePack = savedPack;
                EngineFixture.Engine.CombatMap = savedCombat;
                LegacyApplication.MessageHandler = savedMessage;
            }
        }
    }

    private static void SkipWithoutGame()
    {
        string? configured = ConfiguredPaths.ConfiguredFullGameRoot;
        Skip.If(configured is null, reason: "AOW_GAME_ROOT is not set.");
        Skip.If(configured is null || GameContent.Located(configured, relative: "Release/Release.hss") is null, reason: "The installed game has no Release.hss.");
    }

    private static void AssertMissing(CopyHold copy, string relative)
    {
        string path = Path.Combine(copy.Folder, relative.Replace('/', Path.DirectorySeparatorChar));
        File.Delete(path);
        WarningLogger logs = new();
        using IDisposable scope = logs.Isolate();
        Assert.False(GameDataImporter.CanStart(copy.Folder));
        Assert.Equal(ImportScreenText.Incomplete, GameDataImporter.LastRefusal);
        Assert.Contains(logs.Texts, text => text.Contains(relative, comparisonType: StringComparison.Ordinal));
        Restore(copy, relative: relative);
    }

    // On Linux and macOS the copy of a read-only file is read-only, and these tests cut their copies.
    private static void CopyForWriting(string source, string target, bool overwrite)
    {
        File.Copy(source, destFileName: target, overwrite: overwrite);
        File.SetAttributes(target, fileAttributes: FileAttributes.Normal);
    }

    private static void Cut(CopyHold copy, string relative)
    {
        string path = Path.Combine(copy.Folder, relative.Replace('/', Path.DirectorySeparatorChar));
        File.WriteAllBytes(path, bytes: [1]);
    }

    private static void Half(CopyHold copy, string relative)
    {
        string path = Path.Combine(copy.Folder, relative.Replace('/', Path.DirectorySeparatorChar));
        File.WriteAllBytes(path, bytes: HalfOf(File.ReadAllBytes(path)));
    }

    private static byte[] HalfOf(byte[] body) => body[..(body.Length / 2)];

    private static void Restore(CopyHold copy, string relative)
    {
        string sourceRoot = ConfiguredPaths.ConfiguredFullGameRoot ?? throw new InvalidOperationException("AOW_GAME_ROOT is not set.");
        string? source = GameContent.Located(sourceRoot, relative: relative);
        Assert.NotNull(source);
        string path = Path.Combine(copy.Folder, relative.Replace('/', Path.DirectorySeparatorChar));
        CopyForWriting(source, target: path, overwrite: true);
    }

    private static IEnumerable<string> CopiedNames() => GameContent.Required.Concat(GameContent.CampaignMaps);

    private static List<string> ScenarioFileNames(byte[] file)
    {
        JsonObject document = GameFiles.Import(file, profile: GameProfile.Campaign.Profile, kind: "campaign").Document;
        if (document["root"] is not JsonObject root || root["Scenarios"] is not JsonArray scenarios)
        {
            throw new InvalidOperationException("A campaign does not list its scenarios as an array.");
        }

        List<string> names = [];
        foreach (JsonValue item in scenarios.Items)
        {
            // The document omits a file name at its empty default. That scenario names no map.
            if (item is not JsonObject scenario)
            {
                throw new InvalidOperationException("A campaign scenario is not an object.");
            }

            if (scenario["FileName"] is null)
            {
                continue;
            }

            if (scenario["FileName"] is not JsonString fileName || fileName.Value.Length == 0)
            {
                throw new InvalidOperationException("A campaign scenario has no file name.");
            }

            names.Add(fileName.Value);
        }

        return names;
    }

    private static MemoryStream ZipOf(string folder, Func<string, bool> include, bool cutRelease = false)
    {
        MemoryStream stream = new();
        using (ZipArchive zip = new(stream, mode: ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (string relative in CopiedNames())
            {
                if (!include(relative))
                {
                    continue;
                }

                byte[] body = relative.Equals("Release/Release.hss", comparisonType: StringComparison.OrdinalIgnoreCase) && cutRelease
                    ? "release"u8.ToArray()
                    : File.ReadAllBytes(Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar)));
                using Stream entry = zip.CreateEntry(relative).Open();
                entry.Write(body);
            }
        }

        stream.Position = 0;
        return stream;
    }

    private sealed class CopyHold : IDisposable
    {
        private CopyHold(string root, string folder)
        {
            Root = root;
            Folder = folder;
        }

        public string Root { get; }

        public string Folder { get; }

        public static CopyHold Create()
        {
            string root = Directory.CreateTempSubdirectory("aow-g722-content-").FullName;
            string folder = Path.Combine(root, "game");
            string source = ConfiguredPaths.ConfiguredFullGameRoot ?? throw new InvalidOperationException("AOW_GAME_ROOT is not set.");
            foreach (string relative in CopiedNames())
            {
                string? located = GameContent.Located(source, relative);
                if (located is null)
                {
                    Directory.Delete(root, recursive: true);
                    throw new InvalidOperationException($"The installed game has no {relative}.");
                }

                string target = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
                _ = Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                CopyForWriting(located, target, overwrite: false);
            }

            return new CopyHold(root, folder);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }

            string imported = Folder + ".probe-import";
            if (Directory.Exists(imported))
            {
                Directory.Delete(imported, recursive: true);
            }
        }
    }
}
