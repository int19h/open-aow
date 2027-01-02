using Aow.Platform;
using Aow.Platform.Import;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>Issue 821. Where a start on a desktop finds the game files, and what it keeps. The registry, Steam and the screen have stand-ins.</summary>
[Collection("Engine")]
[EngineState]
public sealed class DesktopGameFilesTests : IDisposable
{
    private readonly ImportScene _scene = new();
    private readonly StandInRegistry _registry = new();

    private string User => _scene.User;

    private string Imported => User + "-GameData";

    public void Dispose() => _scene.Dispose();

    /// <summary>Every place holds a good copy, and each start loses the first one of the order.</summary>
    [Fact]
    public void EachPlaceComesBeforeTheNextOne()
    {
        string option = PutGame("option"), environment = PutGame("environment"), chosen = PutGame("chosen"), installed = PutGame("installed");
        _ = PutGame(Path.GetFileName(Imported));
        _registry.Gog = installed;
        _ = Files().UseFolder(chosen);

        Assert.Equal(option, Start(option, environmentRoot: environment)?.Folder);
        Assert.Equal(environment, Start(gameRoot: null, environmentRoot: environment)?.Folder);
        Assert.Equal(chosen, Start()?.Folder);
        new JsonSettingsStore(User).Write(JsonSettingsStore.GameFolderKey, "");
        Assert.Equal(new(Imported, UserDirectory: User, IsImported: true), Start());
        Directory.Delete(Imported, recursive: true);
        Assert.Equal(new(installed, UserDirectory: User, IsImported: false), Start());
        _registry.Gog = null;
        List<DesktopStart.Ask> asked = [];
        Assert.Null(Start(asked: asked));
        Assert.Equal([new(MobileStart.Import)], asked);
    }

    [Fact]
    public void ANamedPlaceThatIsWrongIsNotReplacedByAnotherCopy()
    {
        string wrong = Path.Combine(_scene.Root, "absent");
        _registry.Gog = PutGame("installed");
        _ = Files().UseFolder(_registry.Gog);

        Assert.Equal(wrong, Start(wrong)?.Folder);
        Assert.Equal(wrong, Start(gameRoot: null, environmentRoot: wrong)?.Folder);
        Assert.Equal(ConfiguredPaths.MissingGameRootOptionMessage, Assert.Throws<ArgumentException>(() => Start("")).Message);
    }

    [Fact]
    public void TheSwitchAsksThoughPlacesAreKnown()
    {
        string game = PutGame("installed");
        _registry.Gog = game;
        _ = Files().UseFolder(game);
        List<DesktopStart.Ask> asked = [];
        Assert.Null(Start(gameRoot: null, environmentRoot: game, chooses: true, asked: asked));
        Assert.Equal([new(MobileStart.Import)], asked);
        _ = Assert.Throws<ArgumentException>(() => Start(game, chooses: true));

        // The player closed the screen, so the next start plays from the old place.
        Assert.Equal(game, Start()?.Folder);
    }

    [Fact]
    public void TheStoresComeInTheirOrder()
    {
        string gog = PutGame("gog"), steam = PutGame("steam"), steam32 = PutGame("steam32"), original = PutGame("original");
        string library = PutSteam(Path.Combine(_scene.Root, "SteamFolder")), userLibrary = PutSteam(Path.Combine(_scene.Root, "SteamUser"));
        _registry.Gog = gog;
        _registry.Values[new(IsMachine: true, Is32Bit: false, Key: @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 61500", Name: "InstallLocation")] = steam;
        _registry.Values[new(IsMachine: true, Is32Bit: true, Key: @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 61500", Name: "InstallLocation")] = steam32;
        _registry.Values[new(IsMachine: true, Is32Bit: true, Key: @"SOFTWARE\Valve\Steam", Name: "InstallPath")] = Path.Combine(_scene.Root, "SteamFolder");
        _registry.Values[new(IsMachine: false, Is32Bit: false, Key: @"SOFTWARE\Valve\Steam", Name: "SteamPath")] = Path.Combine(_scene.Root, "SteamUser");

        // The original writes the separator at the end.
        _registry.Values[new(IsMachine: false, Is32Bit: false, Key: @"SOFTWARE\Triumph Studios\Age of Wonders\General", Name: "Root Directory")] = original + Path.DirectorySeparatorChar;

        foreach (string expected in new[] { gog, steam, steam32, library, userLibrary, original })
        {
            WarningLogger logger = new();
            using (logger.Isolate())
            {
                Assert.Equal(expected, Start()?.Folder);
            }

            Assert.Contains(logger.Texts, filter: text => text.StartsWith("Game files, named by ", comparisonType: StringComparison.Ordinal) && text.EndsWith(expected, comparisonType: StringComparison.Ordinal));
            Directory.Delete(expected, recursive: true);
        }

        Assert.Null(Start());
    }

    [Fact]
    public void AnInstalledCopyThatIsNotCompleteGivesWayToTheNext()
    {
        string broken = PutGame("broken"), good = PutGame("good");
        File.Delete(Path.Combine(broken, "Dict", "AoW.mld"));
        _registry.Gog = broken;
        _registry.Values[new(IsMachine: false, Is32Bit: false, Key: @"SOFTWARE\Triumph Studios\Age of Wonders\General", Name: "Root Directory")] = good;
        WarningLogger logger = new();
        using (logger.Isolate())
        {
            Assert.Equal(good, Start()?.Folder);
        }

        Assert.Contains($"The game folder named by GOG does not serve: {broken}. This copy of the game is not complete. Missing: Dict/AoW.mld.", collection: logger.Texts);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Age of Wonders")]
    [InlineData("<absent>")]
    public void AValueThatNamesNoFolderIsNoError(string value)
    {
        _registry.Gog = value;
        List<DesktopStart.Ask> asked = [];
        Assert.Null(Start(asked: asked));
        Assert.Equal([new(MobileStart.Import)], asked);
    }

    [Theory]
    [InlineData(".steam/steam")]
    [InlineData(".steam/root")]
    [InlineData(".local/share/Steam")]
    [InlineData(".steam/debian-installation")]
    [InlineData(".var/app/com.valvesoftware.Steam/.local/share/Steam")]
    [InlineData(".var/app/com.valvesoftware.Steam/data/Steam")]
    [InlineData("snap/steam/common/.local/share/Steam")]
    public void SteamOnLinuxIsFoundInItsUsualFolders(string folder)
    {
        string home = Path.Combine(_scene.Root, "home");
        string game = PutSteam(Path.Combine([home, .. folder.Split('/')]));
        InstalledGame found = Assert.Single(new InstalledGames(registry: null, steamFolders: InstalledGames.LinuxSteamFolders(home)).Find());
        Assert.Equal(Path.GetFullPath(game), Path.GetFullPath(found.Folder));
    }

    /// <summary>A new list has the path below the number of the library, and the sizes of the applications have numbers too. An old list has the path at the number.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnotherLibraryOfSteamIsRead(bool isOldList)
    {
        string steam = Path.Combine(_scene.Root, "Steam"), library = Path.Combine(_scene.Root, "Other Library");
        string game = PutSteam(library);
        string escaped = library.Replace(@"\", @"\\");
        _ = Directory.CreateDirectory(Path.Combine(steam, "steamapps"));
        File.WriteAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"), contents: isOldList
            ? $"\"LibraryFolders\"\n{{\n\t\"TimeNextStatsReport\"\t\t\"1\"\n\t\"1\"\t\t\"{escaped}\"\n}}\n"
            : $"\"libraryfolders\"\n{{\n\t\"0\"\n\t{{\n\t\t\"path\"\t\t\"{escaped}\"\n\t\t\"apps\"\n\t\t{{\n\t\t\t\"61500\"\t\t\"335085729\"\n\t\t}}\n\t}}\n}}\n");
        Assert.Equal([game], SteamLibraries.GameFolders(steam, application: "61500"));
        Assert.Empty(SteamLibraries.GameFolders(steam, application: "61501"));
    }

    /// <summary>Windows has this value on every computer. Another system has no registry, and the class is not used there.</summary>
    [Fact]
    public void OnWindowsTheRegistryIsReadInBothViews()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Null(InstalledGames.OfThisComputer().Registry);
            return;
        }

        WindowsRegistry registry = new();
        foreach (bool is32Bit in new[] { false, true })
        {
            Assert.False(string.IsNullOrEmpty(registry.Read(new(IsMachine: true, Is32Bit: is32Bit, Key: @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", Name: "ProductName"))));
            Assert.Null(registry.Read(new(IsMachine: true, Is32Bit: is32Bit, Key: @"SOFTWARE\OpenAoW\No Such Key", Name: "path")));
            Assert.Null(registry.Read(new(IsMachine: true, Is32Bit: is32Bit, Key: @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", Name: "No Such Value")));
        }

        _ = Assert.IsType<WindowsRegistry>(InstalledGames.OfThisComputer().Registry);
    }

    /// <summary>The player can choose the folder itself, one of its folders, or the folder of the store.</summary>
    [Theory]
    [InlineData("Games/Store/Age of Wonders")]
    [InlineData("Games/Store/Age of Wonders/Release")]
    [InlineData("Games/Store/Age of Wonders/Scenario/Custom")]
    [InlineData("Games/Store/Age of Wonders/Images/TCombat/St")]
    [InlineData("Games/Store")]
    [InlineData("Games")]
    public void AFolderNearTheGameIsAccepted(string chosen)
    {
        string game = PutGame(Path.Combine("Games", "Store", "Age of Wonders"));
        Assert.Equal(new(game, UserDirectory: User, IsImported: false), Files().UseFolder(Path.Combine([_scene.Root, .. chosen.Split('/')])));
        Assert.Equal(game, Start()?.Folder);
    }

    [Fact]
    public void AFolderWithoutTheGameIsRefusedWithTheReason()
    {
        string first = PutGame(Path.Combine("Two", "First"));
        _ = PutGame(Path.Combine("Two", "Second"));
        string empty = Directory.CreateDirectory(Path.Combine(_scene.Root, "Empty")).FullName;
        Assert.Equal(ImportText.FolderWithoutGame, Refusal(empty));
        Assert.Equal(ImportText.FolderWithoutGame, Refusal(Path.Combine(_scene.Root, "absent")));
        Assert.Equal(ImportText.SeveralGames, Refusal(Path.Combine(_scene.Root, "Two")));

        File.Delete(Path.Combine(first, "Dict", "AoW.mld"));
        Assert.Equal("This copy of the game is not complete. Missing: Dict/AoW.mld.", Refusal(first));
        Directory.Delete(Path.Combine(first, "Scenario"), recursive: true);
        Directory.Delete(Path.Combine(first, "Dict"), recursive: true);
        Assert.Equal("This copy of the game is not complete. Missing: Dict/AoW.mld, Dict/CampMaps.mld, Dict/Campaign.mld, ….", Refusal(first));

        string damaged = PutGame("Damaged");
        File.WriteAllText(Path.Combine(damaged, "Release", "Release.hss"), contents: "release");
        Assert.Equal(ImportText.DamagedCopy, Refusal(damaged));
        Assert.Null(new JsonSettingsStore(User).Read(JsonSettingsStore.GameFolderKey));
    }

    /// <summary>The game writes to the folder of the player. A game folder that overlaps it is then not read only.</summary>
    [Fact]
    public void AGameInTheFolderOfThePlayerIsRefused()
    {
        string inside = PutGame(Path.Combine("OpenAoW", "copy"));
        string expected = $"The folder of the game and the folder with your saved games have to be separate: {User}.";
        Assert.Equal(expected, Refusal(inside));
        string around = PutGame("around");
        string user = Path.Combine(around, "user");
        DesktopGameFiles files = new(user, installedGames: new(_registry, steamFolders: []));
        Assert.Equal(expected.Replace(User, user), Assert.Throws<GameImportException>(() => files.UseFolder(around)).Message);
        DesktopGameFiles same = new(around, installedGames: new(_registry, steamFolders: []));
        _ = Assert.Throws<GameImportException>(() => same.UseFolder(around));
    }

    [Fact]
    public void AFolderOfThePlayerStaysAsItIs()
    {
        string game = PutGame(Path.Combine("Games", "Age of Wonders"));

        // An import has names beside its folder that mean something. A folder of the player has no such names.
        _ = PutGame(Path.Combine("Games", "Age of Wonders.replaced"));
        Dictionary<string, DateTime> before = Listing(Path.Combine(_scene.Root, "Games"));
        _ = Files().UseFolder(game);
        Assert.Equal(game, Start()?.Folder);
        GameReadFailures.Open();
        GameReadFailures.Note(@"Images\A.ILB", reason: "probe");
        try
        {
            Assert.DoesNotContain(HostText.NextStartOffersFiles, ImportScreenText.DesktopDamagedFiles(Start()));
            _ = ImportScreenText.DesktopOuterMessage(starting: true, error: new InvalidDataException("probe"), start: Start());
        }
        finally
        {
            GameReadFailures.Clear();
        }

        Assert.Equal(before, Listing(Path.Combine(_scene.Root, "Games")));
        Assert.Equal(game, Start()?.Folder);
    }

    [Fact]
    public void ALinkToTheGameLeadsToItsFolder()
    {
        string game = PutGame("game"), link = Path.Combine(_scene.Root, "link");
        if (!DirectoryLinks.TryCreate(link, target: game))
        {
            return;
        }

        try
        {
            _registry.Gog = link;
            Assert.Equal(game, Start()?.Folder);
            Assert.Equal(game, Files().UseFolder(link).Folder);
        }
        finally
        {
            // The link alone goes. The game behind it stays for the cleanup.
            Directory.Delete(link);
        }
    }

    /// <summary>A drive that is not connected keeps its place, and no other copy takes it over.</summary>
    [Fact]
    public void AChosenFolderThatIsGoneIsKeptUntilAnotherOneIsChosen()
    {
        string game = PutGame("drive"), away = Path.Combine(_scene.Root, "away"), other = PutGame("other");
        _registry.Gog = PutGame("installed");
        _ = Files().UseFolder(game);
        Directory.Move(game, destDirName: away);

        List<DesktopStart.Ask> asked = [];
        Assert.Null(Start(asked: asked));
        Assert.Equal([new(MobileStart.Import, Message: $"The folder with the game files is not there: {game}. Connect its drive and try again, or choose the game files again.", CanTryAgain: true, Place: game)], asked);
        DesktopStart.Play? again = Start(answer: files =>
        {
            Directory.Move(away, destDirName: game);
            return files.Next() as DesktopStart.Play;
        });
        Assert.Equal(game, again?.Folder);

        File.Delete(Path.Combine(game, "Dict", "AoW.mld"));
        asked.Clear();
        Assert.Null(Start(asked: asked));
        Assert.Equal([new(MobileStart.Import, Message: $"This copy of the game is not complete. Missing: Dict/AoW.mld.\n\n{game}", CanTryAgain: true, Place: game)], asked);
        _ = Files().UseFolder(other);
        Assert.Equal(other, Start()?.Folder);
    }

    [Fact]
    public void AZipIsUnpackedBesideTheFolderOfThePlayerAndTakesThePlaceOfAChosenFolder()
    {
        _ = Files().UseFolder(PutGame("chosen"));
        Assert.Equal(new DesktopStart.Play(Imported, UserDirectory: User, IsImported: true), Import(PutZip()));
        Assert.Equal(new(Imported, UserDirectory: User, IsImported: true), Start());
        Assert.Equal(["settings.json"], Directory.GetFileSystemEntries(User).Select(Path.GetFileName));

        string text = Path.Combine(_scene.Root, "text.zip");
        File.WriteAllText(text, contents: "not a zip file");
        Assert.Equal(ImportText.UnknownFile, Assert.Throws<GameImportException>(() => Import(text)).Message);
        Assert.Equal(Imported, Start()?.Folder);
    }

    /// <summary>Another OpenAoW unpacks the files: this one waits and plays when they are there, and it neither moves nor deletes anything.</summary>
    [Fact]
    public void WhileAnotherProcessUnpacksTheFilesAStartWaits()
    {
        string zip = PutZip(), unfinished = Imported + ".unfinished";
        _ = Import(zip);
        _registry.Gog = PutGame("installed");
        _ = Directory.CreateDirectory(unfinished);
        Directory.Move(Imported, destDirName: Imported + ".replaced");
        using (FolderLock.TryTake(Imported, isShared: false))
        {
            List<DesktopStart.Ask> asked = [];
            Assert.Null(Start(asked: asked));
            Assert.Equal([new(MobileStart.Import, IsWaiting: true)], asked);
            Assert.Equal(new DesktopStart.Ask(MobileStart.Import, IsWaiting: true), Import(zip));
            Assert.True(Directory.Exists(unfinished) && Directory.Exists(Imported + ".replaced") && !Directory.Exists(Imported));
        }

        // The other process died. Its lock is gone, its file stays, and the earlier game comes back.
        Assert.True(File.Exists(Imported + ".lock"));
        Assert.Equal(Imported, Start()?.Folder);
    }

    /// <summary>Two processes that unpack at the same time. Each has its own lock, and the files of one serve both.</summary>
    [Fact]
    public async Task TwoImportsAtOnceEndInOneGame()
    {
        string zip = PutZip();
        using Barrier barrier = new(2);
        DesktopStart[] ends = await Task.WhenAll(Enumerable.Range(0, count: 2).Select(_ => Task.Run(() =>
        {
            DesktopGameFiles files = Files();
            barrier.SignalAndWait();
            DesktopStart next = files.Import(zip, progress: new Progress<GameImportProgress>(), cancellation: default);
            while (next is DesktopStart.Ask { IsWaiting: true })
            {
                Thread.Sleep(50);
                next = files.NextUnpacked(takesInstalled: false);
            }

            return next;
        })));
        Assert.All(ends, static end => Assert.NotNull(((DesktopStart.Play)end).Lock));
        Assert.All(ends, end => Assert.Equal(new DesktopStart.Play(Imported, UserDirectory: User, IsImported: true), WithoutLock(end)));
        Assert.Equal(["OpenAoW", "OpenAoW-GameData", "OpenAoW-GameData.lock", "game.zip"], Directory.GetFileSystemEntries(_scene.Root).Select(Path.GetFileName).Where(static name => name != "OpenAoW").Append("OpenAoW").Order(StringComparer.Ordinal));
    }

    /// <summary>A game that plays from the files keeps them. Another start can play too, and an import says who has them.</summary>
    [Fact]
    public void AGameThatPlaysKeepsItsFiles()
    {
        string zip = PutZip();
        DesktopStart.Play first = Assert.IsType<DesktopStart.Play>(Files().Import(zip, progress: new Progress<GameImportProgress>(), cancellation: default));
        using (first.Lock)
        {
            Assert.Equal(Imported, Start()?.Folder);
            Assert.Equal(ImportText.FilesInUse, Assert.Throws<GameImportException>(() => Import(zip)).Message);
        }

        Assert.Equal(new DesktopStart.Play(Imported, UserDirectory: User, IsImported: true), Import(zip));
    }

    /// <summary>A place that cannot be written is no lack of space. The sentence of the phones stays for a full drive alone.</summary>
    [Fact]
    public void AnImportThatCannotWriteGivesTheReason()
    {
        // A file stands where the folder of the unfinished import has to be.
        File.WriteAllText(Imported + ".unfinished", contents: "");
        string message = Assert.Throws<GameImportException>(() => Import(PutZip())).Message;
        Assert.StartsWith(ImportText.NotUnpacked + "\n\n", message, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("400 MB", message, comparisonType: StringComparison.Ordinal);
    }

    /// <summary>Setup programs write a folder in several ways.</summary>
    [Theory]
    [InlineData("\"{0}\"")]
    [InlineData("  {0}  ")]
    [InlineData("  \" {0} \"  ")]
    [InlineData("\"{0}/\"")]
    [InlineData("%AOW_TEST_FOLDER%/Age of Wonders")]
    public void EachRegistryValueIsMadeClean(string form)
    {
        string game = PutGame("Age of Wonders"), steam = Path.Combine(_scene.Root, "Steam");
        string library = PutSteam(steam);
        Environment.SetEnvironmentVariable("AOW_TEST_FOLDER", value: _scene.Root);
        try
        {
            string value = string.Format(form, arg0: game);
            foreach (RegistryText place in new RegistryText[]
            {
                new(IsMachine: true, Is32Bit: true, Key: @"SOFTWARE\GOG.com\Games\1207658883", Name: "path"),
                new(IsMachine: true, Is32Bit: true, Key: @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 61500", Name: "InstallLocation"),
                new(IsMachine: false, Is32Bit: false, Key: @"SOFTWARE\Triumph Studios\Age of Wonders\General", Name: "Root Directory"),
            })
            {
                _registry.Values.Clear();
                _registry.Values[place] = value;
                Assert.Equal(game, Start()?.Folder);
            }

            _registry.Values.Clear();
            _registry.Values[new(IsMachine: false, Is32Bit: false, Key: @"SOFTWARE\Valve\Steam", Name: "SteamPath")] = form.Contains('{') ? string.Format(form, arg0: steam) : "%AOW_TEST_FOLDER%/Steam";
            Assert.Equal(library, Start()?.Folder);
        }
        finally
        {
            Environment.SetEnvironmentVariable("AOW_TEST_FOLDER", value: null);
        }
    }

    /// <summary>
    /// A real computer: Steam has no uninstall entry for the game, its folder has forward slashes and a small letter for the
    /// drive, and the game is in the second library.
    /// </summary>
    [Fact]
    public void TheGameInTheSecondLibraryOfSteamIsFoundWithoutAnUninstallEntry()
    {
        string steam = Path.Combine(_scene.Root, "Steam"), library = Path.Combine(_scene.Root, "SteamLibrary");
        string game = PutSteam(library);
        string applications = Directory.CreateDirectory(Path.Combine(steam, "steamapps")).FullName;
        File.WriteAllText(Path.Combine(applications, "libraryfolders.vdf"), contents: $"\"libraryfolders\"\n{{\n{Library(number: 0, path: steam, application: "228980")}{Library(number: 1, path: library, application: "61500")}}}\n");
        string value = steam.Replace('\\', newChar: '/');
        _registry.Values[new(IsMachine: false, Is32Bit: false, Key: @"SOFTWARE\Valve\Steam", Name: "SteamPath")] = OperatingSystem.IsWindows() ? value.ToLowerInvariant() : value;
        Assert.Equal(game, Start()?.Folder);

        static string Library(int number, string path, string application)
            => $"\t\"{number}\"\n\t{{\n\t\t\"path\"\t\t\"{path.Replace(@"\", @"\\")}\"\n\t\t\"label\"\t\t\"\"\n\t\t\"apps\"\n\t\t{{\n\t\t\t\"{application}\"\t\t\"452114883\"\n\t\t}}\n\t}}\n";
    }

    /// <summary>A start that failed on unpacked files asks for them again, as on a phone, also when a store has a copy.</summary>
    [Fact]
    public void DamagedUnpackedFilesAreOfferedAgain()
    {
        _ = Import(PutZip());
        _registry.Gog = PutGame("installed");
        DesktopStart.Play start = Start()!;
        GameReadFailures.Open();
        GameReadFailures.Note(@"Images\A.ILB", reason: "probe");
        try
        {
            Assert.EndsWith(HostText.NextStartOffersFiles, ImportScreenText.DesktopDamagedFiles(start), comparisonType: StringComparison.Ordinal);
        }
        finally
        {
            GameReadFailures.Clear();
        }

        AssertOffer();
        Assert.Equal(ImportScreenText.FailedStartMessage(new InvalidDataException("probe")), ImportScreenText.DesktopOuterMessage(starting: true, error: new InvalidDataException("probe"), start: start));
        AssertOffer();
        OutOfMemoryException memory = new("probe");
        Assert.DoesNotContain(HostText.FilesCanBeAddedAgain, ImportScreenText.DesktopOuterMessage(starting: true, error: memory, start: start));
        Assert.Equal(Imported, Start()?.Folder);

        void AssertOffer()
        {
            List<DesktopStart.Ask> asked = [];
            Assert.Null(Start(asked: asked));
            Assert.Equal([new(MobileStart.ImportAfterDamage)], asked);
        }
    }

    [Fact]
    public void UnpackedFilesThatAreNotCompleteGiveWayToAnInstalledCopy()
    {
        _ = Import(PutZip());
        File.Delete(Path.Combine(Imported, "Dict", "AoW.mld"));
        List<DesktopStart.Ask> asked = [];
        Assert.Null(Start(asked: asked));
        Assert.Equal([new(MobileStart.ImportIncomplete, Message: "This copy of the game is not complete. Missing: Dict/AoW.mld.")], asked);
        _registry.Gog = PutGame("installed");
        Assert.Equal(_registry.Gog, Start()?.Folder);
    }

    [Fact]
    public void TheSentencesHaveTheLanguageOfTheSettings()
    {
        string game = PutGame("game");
        _ = Files().UseFolder(game);
        new JsonSettingsStore(User).Write(LocalizationRuntime.LanguageTagKey, "de");
        Directory.Delete(game, recursive: true);
        ISettingsStore? before = RtlHost.Settings;
        List<DesktopStart.Ask> asked = [];
        string title = "";
        Assert.Null(Start(asked: asked, answer: _ =>
        {
            title = ImportScreenText.TitleFor(MobileStart.Import);
            return null;
        }));
        Assert.Equal("Spieldateien hinzuf\u00FCgen", title);
        Assert.StartsWith($"Der Ordner mit den Spieldateien ist nicht da: {game}.", Assert.Single(asked).Message, comparisonType: StringComparison.Ordinal);
        Assert.Same(before, RtlHost.Settings);
    }

    /// <summary>The choice replaces a damaged settings file, so the game cannot tell the player about it later.</summary>
    [Fact]
    public void ADamagedSettingsFileIsToldBeforeAChoiceReplacesIt()
    {
        string settings = Path.Combine(Directory.CreateDirectory(User).FullName, "settings.json");
        File.WriteAllText(settings, contents: "{ damaged");
        List<DesktopStart.Ask> asked = [];
        string game = PutGame("game");
        Assert.Equal(game, Start(asked: asked, answer: files => files.UseFolder(game))?.Folder);
        Assert.Equal($"The settings file {settings} is damaged. The game goes on without it. A copy of the damaged file is at {settings}.rejected.", Assert.Single(asked).Message);
        Assert.Equal(game, Start()?.Folder);
    }

    private static Dictionary<string, DateTime> Listing(string folder)
        => Directory.EnumerateFileSystemEntries(folder, searchPattern: "*", searchOption: SearchOption.AllDirectories).ToDictionary(static path => path, elementSelector: File.GetLastWriteTimeUtc);

    private string Refusal(string folder) => Assert.Throws<GameImportException>(() => Files().UseFolder(folder)).Message;

    private DesktopGameFiles Files() => new(User, installedGames: new(_registry, steamFolders: []));

    private DesktopStart Import(string file) => WithoutLock(Files().Import(file, progress: new Progress<GameImportProgress>(), cancellation: default));

    // A process keeps the lock until it ends. These starts end at once.
    private static DesktopStart WithoutLock(DesktopStart start)
    {
        if (start is not DesktopStart.Play play)
        {
            return start;
        }

        play.Lock?.Dispose();
        return play with { Lock = null };
    }

    private DesktopStart.Play? Start(string? gameRoot = null, string? environmentRoot = null, bool chooses = false, List<DesktopStart.Ask>? asked = null, Func<DesktopGameFiles, DesktopStart.Play?>? answer = null)
    {
        DesktopStart.Play? start = DesktopGameFiles.Find(gameRoot, environmentRoot: environmentRoot, chooses: chooses, userDirectory: User, installedGames: () => new(_registry, steamFolders: []), show: (files, ask) =>
        {
            asked?.Add(ask);
            return answer?.Invoke(files);
        });
        return start is null ? null : (DesktopStart.Play)WithoutLock(start);
    }

    private string PutGame(string name) => _scene.PutGame(name);

    private string PutZip() => _scene.PutZip();

    // A library of Steam that holds the game.
    private string PutSteam(string library)
    {
        string applications = Path.Combine(library, "steamapps");
        _ = Directory.CreateDirectory(applications);
        File.WriteAllText(Path.Combine(applications, "appmanifest_61500.acf"), contents: "\"AppState\"\n{\n\t\"appid\"\t\t\"61500\"\n\t\"installdir\"\t\t\"Age of Wonders\"\n\t\"UserConfig\"\n\t{\n\t\t\"installdir\"\t\t\"wrong\"\n\t}\n}\n");
        return PutGame(Path.Combine(applications, "common", "Age of Wonders"));
    }

    /// <summary>The values that a test puts there, under the exact names of the real ones.</summary>
    private sealed class StandInRegistry : IRegistryReader
    {
        private static readonly RegistryText s_gog = new(IsMachine: true, Is32Bit: true, Key: @"SOFTWARE\GOG.com\Games\1207658883", Name: "path");

        public Dictionary<RegistryText, string> Values { get; } = [];

        public string? Gog
        {
            get => Values.GetValueOrDefault(s_gog);
            set
            {
                if (value is null)
                {
                    _ = Values.Remove(s_gog);
                }
                else
                {
                    Values[s_gog] = value;
                }
            }
        }

        public string? Read(RegistryText text) => Values.GetValueOrDefault(text);
    }
}
