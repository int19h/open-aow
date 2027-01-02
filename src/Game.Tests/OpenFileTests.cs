using Aow.Formats;
using Aow.Game.Audio;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 820. A file that the player opens outside of the game: a save loads, a map opens the page that starts a scenario, and
/// everything else gives a sentence. Each way in ends in <see cref="MainForm.OpenFile"/>, so most tests start there.
/// </summary>
public sealed class OpenFileTests
{
    private const string MapName = "Scenario/Custom/Mountain Clash.hsm";

    private static readonly (string Kind, string Sentence)[] s_refusals =
    [
        ("tactical map", "Root class id"),
        ("damaged map", "offset outside its object"),
        ("damaged save", "offset outside its object"),
        ("newer save", "newer than the supported version"),
        ("newer map", "newer than the supported version"),
        ("campaign", "not of the kind that the game opens here"),
        ("gone save", "cannot be read"),
        ("gone map", "cannot be read"),
        ("text file", "not of the kind that the game opens here"),
        ("no extension", "not of the kind that the game opens here"),
        ("folder", "not of the kind that the game opens here"),
        ("e-mail map", "not of the kind that the game opens here"),
    ];

    [InstalledManifestFact(playedSave: true)]
    public void EachRefusalNamesTheFileAndTheTitleStays()
        => WithFolder(folder => AtTitle(form => EachRefusal(folder, form, check: () =>
        {
            Assert.True(form.UI.TitleScene.Window.Visible);
            Assert.False(form.UI.TitleWindow.MainWindow.Visible);
            Assert.Null(form.UI.Engine.StrategicMapOrNull);
        })));

    [InstalledManifestFact(playedSave: true)]
    public void EachRefusalNamesTheFileAndTheGameGoesOn()
        => WithFolder(folder => InGame(form =>
        {
            StrategicMap before = form.UI.Engine.StrategicMap;
            EachRefusal(folder, form, check: () =>
            {
                Assert.Same(before, form.UI.Engine.StrategicMap);
                Assert.False(before.ExitPending);
                Assert.True(before.Status.HasFlag(HexSpriteMapStatuses.Modified));
                Assert.True(form.UI.TaskBar.TaskWindow.Visible);
                Assert.False(form.UI.TitleScene.Window.Visible);
            });
        }));

    [InstalledManifestFact(playedSave: true)]
    public void EachRefusalNamesTheFileAndThePageStays()
        => WithFolder(folder => AtTitle(form =>
        {
            Open(form, file: PutMap(folder, name: "Outside.hsm"));
            EachRefusal(folder, form, check: () =>
            {
                Assert.True(form.UI.ScenarioSetup.ScenarioSetupPanel.Visible);
                Assert.Equal("Outside.hsm", Path.GetFileName(form.UI.SetupEvents.SetupControl.Settings.MapName));
            });
        }));

    private static void EachRefusal(string folder, MainForm form, Action check)
    {
        foreach ((string kind, string sentence) in s_refusals)
        {
            string file = Refused(folder, kind: kind);
            Open(form, file: file);

            string shown = form.UI.MessageDialog.MessageMemo.Items.Text;
            Assert.True(form.UI.MessageDialog.Window.Visible, userMessage: kind);
            Assert.Contains(sentence, shown, comparisonType: StringComparison.Ordinal);
            Assert.Contains(Path.GetFileName(file), shown, comparisonType: StringComparison.Ordinal);
            SmallSetupWindowTests.Tap(form, control: SmallSetupWindowTests.Find(form.UI.MessageDialog.OKPanel, name: "OKBtn"));
            Assert.False(form.UI.MessageDialog.Window.Visible, userMessage: kind);
            check();
        }
    }

    // A map of another folder, in the original and in the own format, and a map of the game.
    [InstalledManifestTheory]
    [InlineData("Outside.hsm")]
    [InlineData("Outside.ohsm")]
    [InlineData(null)]
    public void AMapOpensThePageThatStartsAScenario(string? name)
        => WithFolder(folder => AtTitle(form =>
        {
            string file = name is null ? Path.Combine(InstalledSave.Root, MapName) : PutMap(folder, name: name);

            Open(form, file: file);

            SetupControl control = AssertPage(form, file: file);
            Assert.Equal(PlayerConnectionType.Local, control.Settings.ConnectionType);
            Assert.Contains(control.Settings.FileName, form.UI.ScenarioSetup.ScenarioLabel.Text, comparisonType: StringComparison.Ordinal);
            Assert.NotEmpty(control.Settings.FileName);
            Assert.Equal(name is not null, actual: FileBoundary.IsExternal(control.Settings.MapName));
            Assert.Null(form.UI.Engine.StrategicMapOrNull);

            // Nothing started, and the player can go back.
            form.UI.ScenarioSetup.ExitGameClick();
            form.UI.MultiWindow.BackButtonClick();
            Steps(form, count: 2);
            Assert.True(form.UI.TitleScene.Window.Visible);
            Assert.False(form.UI.TitleWindow.MainWindow.Visible);
        }));

    [InstalledFact(MapName)]
    public void AGameFromAMapOfAnotherFolderSavesInTheFolderOfTheGame()
        => WithFolder(folder => AtTitle(form =>
        {
            string file = PutMap(folder, name: "Outside.hsm");
            form.UI.Engine.Hooks.SuppressAI = true;
            // An installed game has a folder here, and the map is not in it.
            form.UI.Engine.StartupDirectory = InstalledSave.Root + "\\";
            Open(form, file: file);

            form.UI.ScenarioSetup.StartBtnClick();
            for (int i = 0; i < 400 && (form.UI.Engine.StrategicMapOrNull?.Day ?? 0) == 0; i++)
            {
                TitleSceneSizeTests.Step(form);
            }

            StrategicMap map = form.UI.Engine.StrategicMap;
            Steps(form, count: 5);
            form.UI.NewTurnDialog.Window.Visible = false;
            Assert.False(form.UI.TitleWindow.MainWindow.Visible);

            // An exit asks for a name for such a game (GameCommandsTests), and the autosave is in the folder of the game.
            Assert.True(FileBoundary.IsExternal(map.FileName));
            map.PlayerControl.AutoSave();
            Assert.Equal(["Outside.hsm"], Directory.GetFileSystemEntries(folder).Select(Path.GetFileName));
            Assert.Equal(["autosave.oasg"], Directory.GetFiles(Path.Combine(Assert.IsType<string>(RtlHost.Files.UserDirectory), "Save")).Select(Path.GetFileName));
        }));

    [InstalledManifestTheory(playedSave: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AMapAsksAboutTheRunningGame(bool goesOn)
        => WithFolder(folder => InGame(form =>
        {
            string file = PutMap(folder, name: "Outside.hsm");
            StrategicMap before = form.UI.Engine.StrategicMap;

            Open(form, file: file);
            Assert.True(form.UI.MessageDialog.Window.Visible, userMessage: "the game did not ask");
            Assert.Same(before, form.UI.Engine.StrategicMap);

            if (goesOn)
            {
                form.UI.MessageDialog.CancelBtnClick();
                Steps(form, count: 4);
                Assert.Same(before, form.UI.Engine.StrategicMap);
                Assert.False(form.UI.TitleWindow.MainWindow.Visible);
                return;
            }

            form.UI.MessageDialog.NoBtnClick();
            Steps(form, count: 5);
            Assert.Null(form.UI.Engine.StrategicMapOrNull);
            Assert.False(form.UI.TaskBar.TaskWindow.Visible);
            AssertOnPage(form, file: file);
        }));

    // A second file comes while the page or its menu is open.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AFileTakesThePlaceOfThePage(bool isMenu, bool isSave)
        => WithFolder(folder => AtTitle(form =>
        {
            if (isMenu)
            {
                form.UI.TitleScene.HideScene();
                form.UI.MultiWindow.Execute("");
            }
            else
            {
                Open(form, file: PutMap(folder, name: "First.hsm"));
            }

            string file = isSave ? PutSave(folder) : PutMap(folder, name: "Second.hsm");
            Open(form, file: file);

            if (!isSave)
            {
                AssertOnPage(form, file: file);
                return;
            }

            Assert.Equal("Outside.asg", FileDialogWindow.BareFileName(form.UI.Engine.StrategicMap.FileName));
            Assert.False(form.UI.ScenarioSetup.ScenarioSetupPanel.Visible);
            Assert.False(form.UI.MultiWindow.MultiPanel.Visible);
            Assert.False(form.UI.TitleWindow.MainWindow.Visible);
            Assert.True(form.UI.TaskBar.TaskWindow.Visible);
        }));

    // The question opens some frames after the first file. A second file in this time would take the place of the first one.
    [InstalledManifestFact(playedSave: true)]
    public void AFileWaitsForTheAnswerAboutTheGame()
        => WithFolder(folder => InGame(form =>
        {
            string first = PutSave(folder);
            string second = PutMap(folder, name: "Second.hsm");
            StrategicMap before = form.UI.Engine.StrategicMap;
            form.UI.FileDialogWindow.OpenFromHost(first);

            Open(form, file: second);
            Assert.Same(before, form.UI.Engine.StrategicMap);
            form.UI.MessageDialog.NoBtnClick();
            Steps(form, count: 6);

            // The first file is there, and the second one opens after it. The fresh game has nothing to ask.
            Assert.NotSame(before, form.UI.Engine.StrategicMapOrNull);
            form.UI.NewTurnDialog.Window.Visible = false;
            Steps(form, count: 6);
            if (form.UI.MessageDialog.Window.Visible)
            {
                form.UI.MessageDialog.NoBtnClick();
                Steps(form, count: 6);
            }

            AssertOnPage(form, file: second);
        }));

    // A pick that opens nothing leaves the name that the Save dialog proposes. With the name of the picked file, the player
    // writes the running game over the save of another one.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData("cancelled", "save", true)]
    [InlineData("cancelled", "save", false)]
    [InlineData("cancelled", "map", true)]
    [InlineData("damaged", "save", true)]
    [InlineData("damaged", "save", false)]
    [InlineData("gone", "save", true)]
    [InlineData("gone in the question", "save", true)]
    [InlineData("gone in the question", "save", false)]
    [InlineData("damaged in the question", "save", false)]
    public void APickThatOpensNothingLeavesTheNameOfTheGame(string end, string kind, bool isFromHost)
        => WithFolder(folder => InGame(form =>
        {
            StrategicMap before = form.UI.Engine.StrategicMap;
            string proposed = ProposedName(form);
            string listed = form.UI.FileDialogWindow.Directory;
            Assert.StartsWith(Path.GetFileNameWithoutExtension(before.FileName), proposed, comparisonType: StringComparison.OrdinalIgnoreCase);
            string place = isFromHost ? folder : Directory.CreateDirectory(Path.Combine(Assert.IsType<string>(RtlHost.Files.UserDirectory), "Save", "Other")).FullName;
            string file = end switch
            {
                "damaged" => Refused(place, kind: "damaged save"),
                "gone" => Refused(place, kind: "gone save"),
                _ => kind == "map" ? PutMap(place, name: "Outside.hsm") : PutSave(place),
            };

            Pick(form, file, isFromHost);
            bool isAsked = end is not ("damaged" or "gone");
            Assert.True(form.UI.MessageDialog.Window.Visible, userMessage: "there is no message");
            switch (end)
            {
                case "cancelled":
                    form.UI.MessageDialog.CancelBtnClick();
                    break;
                case "gone in the question":
                    File.Delete(file);
                    form.UI.MessageDialog.NoBtnClick();
                    break;
                case "damaged in the question":
                    File.WriteAllBytes(file, bytes: File.ReadAllBytes(InstalledSave.Save)[..5_000]);
                    form.UI.MessageDialog.NoBtnClick();
                    break;
                default:
                    form.UI.MessageDialog.OKBtnClick();
                    break;
            }

            Steps(form, count: 6);
            Assert.Equal(isAsked && end != "cancelled", actual: form.UI.MessageDialog.Window.Visible);
            form.UI.MessageDialog.Window.Visible = false;

            Assert.Same(before, form.UI.Engine.StrategicMap);
            Assert.Equal(listed, form.UI.FileDialogWindow.Directory);
            form.UI.FileDialogWindow.Window.Visible = false;
            Assert.Equal(proposed, ProposedName(form));
        }));

    // The Save dialog proposes the name of the game that runs, whatever way it started.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData("save", true)]
    [InlineData("save", false)]
    [InlineData("map", true)]
    public void AGameThatStartsGivesItsNameToTheSaveDialog(string kind, bool isFromHost)
        => WithFolder(folder => InGame(form =>
        {
            string place = isFromHost ? folder : Directory.CreateDirectory(Path.Combine(Assert.IsType<string>(RtlHost.Files.UserDirectory), "Save", "Other")).FullName;
            Pick(form, file: kind == "map" ? PutMap(place, name: "Outside.hsm") : PutSave(place), isFromHost);
            form.UI.MessageDialog.NoBtnClick();
            Steps(form, count: 6);
            if (kind == "map")
            {
                form.UI.ScenarioSetup.StartBtnClick();
                for (int i = 0; i < 400 && (form.UI.Engine.StrategicMapOrNull?.Day ?? 0) == 0; i++)
                {
                    TitleSceneSizeTests.Step(form);
                }
            }

            Assert.StartsWith("Outside.", ProposedName(form), comparisonType: StringComparison.Ordinal);
            Assert.Equal(isFromHost ? "Save" : "Other", FileDialogWindow.BareFileName(form.UI.FileDialogWindow.Directory.TrimEnd('\\', '/')));
        }));

    // The player opens this file in the dialog of the game or in the one of the system.
    private static void Pick(MainForm form, string file, bool isFromHost)
    {
        if (!isFromHost)
        {
            FileDialogWindow dialog = form.UI.FileDialogWindow;
            dialog.Mode = FileDialogMode.Load;
            dialog.Window.Visible = true;
            Assert.True(RtlHost.Files.SetCurrentDirectory(RtlHost.Files.ExpandPath(Path.GetDirectoryName(file)!)));
            dialog.SaveFileNameEdit.Text = Path.GetFileName(file);
            dialog.OpenbutClick();
            Steps(form, count: 4);
            return;
        }

        Open(form, file);
    }

    // What the Save dialog of the dragon menu shows when it opens.
    private static string ProposedName(MainForm form)
    {
        FileDialogWindow dialog = form.UI.FileDialogWindow;
        dialog.Mode = FileDialogMode.Save;
        dialog.Window.Visible = true;
        string name = dialog.SaveFileNameEdit.Text;
        dialog.Window.Visible = false;
        return name;
    }

    [InstalledManifestFact(playedSave: true)]
    public void TheSameSaveAsksAgain()
        => InGame(form =>
        {
            StrategicMap before = form.UI.Engine.StrategicMap;

            Open(form, file: RtlHost.Files.ExpandPath(before.FileName));

            Assert.True(form.UI.MessageDialog.Window.Visible, userMessage: "the game did not ask");
            Assert.Same(before, form.UI.Engine.StrategicMap);
        });

    [InstalledManifestFact(playedSave: true)]
    public void TheLastOfSeveralFilesWins()
        => WithFolder(folder => AtTitle(form =>
        {
            string file = PutMap(folder, name: "Second.hsm");
            form.OpenFile(PutSave(folder));
            form.OpenFile(Path.Combine(folder, "Gone.hsm"));

            Open(form, file: file);

            AssertOnPage(form, file: file);
            Assert.False(form.UI.MessageDialog.Window.Visible);
        }));

    // The intro is on. A start with a file does not play it, and a file that comes during the intro ends it.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData("save", true)]
    [InlineData("save", false)]
    [InlineData("map", true)]
    [InlineData("map", false)]
    [InlineData("gone map", true)]
    [InlineData("gone map", false)]
    public void AStartOpensAFileWithoutTheIntro(string kind, bool isArgument)
        => WithFolder(folder =>
        {
            string file = kind switch { "save" => PutSave(folder), "map" => PutMap(folder, name: "Outside.hsm"), _ => Refused(folder, kind: kind) };
            TitleSceneSizeTests.Boot(fullscreen: false, 1_920, 1_080, argument: isArgument ? file : "", playIntro: true, body: (form, _) =>
            {
                Assert.Equal(!isArgument, actual: form.UI.IntroScene.Window.Visible);
                if (!isArgument)
                {
                    form.OpenFile(file);
                }

                Steps(form, count: 5);

                Assert.False(form.UI.IntroScene.Window.Visible);
                switch (kind)
                {
                    case "save":
                        Assert.Equal("Outside.asg", FileDialogWindow.BareFileName(form.UI.Engine.StrategicMap.FileName));
                        break;
                    case "map":
                        AssertOnPage(form, file: file);
                        break;
                    default:
                        Assert.Contains("Gone.hsm", form.UI.MessageDialog.MessageMemo.Items.Text, comparisonType: StringComparison.Ordinal);
                        Assert.True(form.UI.TitleScene.Window.Visible);
                        // The title has its song, as after a start without a file.
                        Assert.Equal(["SONGS\\TITLE.IT"], AudioHost.SongPlayer.Songs);
                        break;
                }
            });
        });

    [Theory]
    [InlineData("", "")]
    [InlineData("a.oasg", "a.oasg")]
    [InlineData("a.HSM", "--mute", "a.HSM")]
    [InlineData("a.asg", "--mute", "b.ohsm", "b.ohsm")]
    [InlineData("--windowed", "")]
    [InlineData("notes.txt", "notes.txt")]
    [InlineData("--user-data", "folder", "")]
    public void TheLastFileOfTheCommandLineOpens(params string[] argumentsAndFile)
        => Assert.Equal(argumentsAndFile[^1], MainForm.FileArgument(argumentsAndFile[..^1]));

    private static void AssertOnPage(MainForm form, string file) => _ = AssertPage(form, file: file);

    private static SetupControl AssertPage(MainForm form, string file)
    {
        Assert.True(form.UI.ScenarioSetup.ScenarioSetupPanel.Visible);
        Assert.True(form.UI.TitleWindow.MainWindow.Visible);
        Assert.False(form.UI.MultiWindow.MultiPanel.Visible);
        Assert.False(form.UI.TitleScene.Window.Visible);
        Assert.False(form.UI.FileDialogWindow.Window.Visible);
        SetupControl control = form.UI.SetupEvents.SetupControl;
        Assert.Equal(Path.GetFileName(file), control.Settings.MapName.Split('/', '\\')[^1]);
        return control;
    }

    private static string PutMap(string folder, string name)
    {
        string file = Path.Combine(folder, name);
        byte[] map = File.ReadAllBytes(Path.Combine(InstalledSave.Root, MapName));
        File.WriteAllBytes(file, bytes: Path.GetExtension(name) == ".hsm" ? map : OwnMap(map));
        return file;
    }

    private static byte[] OwnMap(byte[] map) => GameFiles.Write(GameFiles.Import(map, GameProfile.WorldMap.Profile, kind: "map", fileName: "map.hsm").Document);

    private static string PutSave(string folder)
    {
        string file = Path.Combine(folder, "Outside.asg");
        File.Copy(InstalledSave.Save, destFileName: file);
        return file;
    }

    // A file that comes from the system opens in the next frame.
    private static void Open(MainForm form, string file)
    {
        form.OpenFile(file);
        Steps(form, count: 4);
    }

    // The path of a file that the game does not open.
    private static string Refused(string folder, string kind)
    {
        string Put(string name, byte[] bytes)
        {
            string file = Path.Combine(folder, name);
            File.WriteAllBytes(file, bytes: bytes);
            return file;
        }

        byte[] newer = System.Text.Encoding.UTF8.GetBytes($"{{\"$format\": \"{OwnFormat.FormatName}\", \"$version\": {OwnFormat.CurrentVersion + 1}}}\n");
        switch (kind)
        {
            case "tactical map":
                return Put("Tactical.hsm", bytes: File.ReadAllBytes(Directory.GetFiles(Path.Combine(InstalledSave.Root, "TCMaps")).Order(StringComparer.OrdinalIgnoreCase).First()));
            case "damaged map":
                return Put("Damaged.hsm", bytes: File.ReadAllBytes(Path.Combine(InstalledSave.Root, MapName))[..5_000]);
            case "damaged save":
                return Put("Damaged.asg", bytes: File.ReadAllBytes(InstalledSave.Save)[..5_000]);
            case "newer save":
                return Put("Newer.oasg", bytes: newer);
            case "newer map":
                return Put("Newer.ohsm", bytes: newer);
            case "campaign":
                return Put("Story.cam", bytes: File.ReadAllBytes(Directory.GetFiles(Path.Combine(InstalledSave.Root, "Scenario", "Campaign")).First(static file => Path.GetExtension(file).Equals(".cam", comparisonType: StringComparison.OrdinalIgnoreCase))));
            case "gone save":
                return Path.Combine(folder, "Gone.oasg");
            case "gone map":
                return Path.Combine(folder, "Gone.hsm");
            case "text file":
                return Put("Notes.txt", bytes: "notes"u8.ToArray());
            case "no extension":
                return Put("Notes", bytes: "notes"u8.ToArray());
            case "folder":
                return Directory.CreateDirectory(Path.Combine(folder, "Folder")).FullName;
            case "e-mail map":
                string text = System.Text.Encoding.UTF8.GetString(OwnMap(File.ReadAllBytes(Path.Combine(InstalledSave.Root, MapName))));
                const string Root = "\"$class\": \"StrategicMap\",";
                Assert.Contains(Root, text, comparisonType: StringComparison.Ordinal);
                return Put("Mail.ohsm", bytes: System.Text.Encoding.UTF8.GetBytes(text.Replace(Root, newValue: Root + " \"ConnectionType\": \"Email\",")));
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    private static void Steps(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            TitleSceneSizeTests.Step(form);
        }
    }

    private static void InGame(Action<MainForm> test)
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: (form, _) =>
        {
            SmallWindowTests.Map(form).SetModified();
            form.UI.Engine.Hooks.SuppressAI = true;
            form.UI.General.Manager.OverlayPriority = 0;
            test(form);
        });

    private static void AtTitle(Action<MainForm> test) => WindowLayoutCheck.Boot(640, 480, body: (form, _) => test(form));

    private static void WithFolder(Action<string> test)
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-i820-");
        try
        {
            test(folder.FullName);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
