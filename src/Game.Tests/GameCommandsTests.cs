using System.Text;
using Aow.Formats;
using Aow.Game.Host;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Commands;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;
using Aow.Platform.Menus;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 819. The menu bar of macOS and iPadOS shows the commands of the game. These tests read and pick them without a menu
/// bar: what is possible where, and that each command does what its twin in the game does.
/// </summary>
public sealed class GameCommandsTests
{
    private const int OpenRow = 0;
    private const int SaveRow = 1;

    // The name of a place in the game, and the commands that are possible there.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData("own turn", "Open Save Scale FullScreen Help")]
    [InlineData("turn of another player", "Open Scale FullScreen Help")]
    [InlineData("nobody is seated", "Open Scale FullScreen Help")]
    [InlineData("turns at the same time", "Open Save Scale FullScreen Help")]
    [InlineData("e-mail game", "Open Save Scale FullScreen Help")]
    [InlineData("battle", "Open Scale FullScreen Help")]
    [InlineData("battle of a picture", "FullScreen")]
    [InlineData("town", "FullScreen")]
    [InlineData("open dialog", "FullScreen")]
    [InlineData("video settings", "Scale FullScreen")]
    [InlineData("help window", "FullScreen Help")]
    [InlineData("save dialog", "Paste FullScreen")]
    [InlineData("next player of a hot seat", "FullScreen")]
    [InlineData("game that loads", "FullScreen")]
    [InlineData("film", "")]
    public void APlaceOfTheGameSaysWhatIsPossible(string place, string expected)
        => InGame((form, _, _) =>
        {
            GoTo(form, place: place);

            Assert.Equal(expected, Possible(form));
        });

    [InstalledFact]
    public void TheTitleOpensAndDoesNotSave()
        => AtTitle((form, _, _) =>
        {
            Assert.Equal("Open Scale FullScreen Help", Possible(form));

            // A command stays possible over its own dialog.
            form.UI.VideoDialog.ShowModes();
            Assert.Equal("Scale FullScreen", Possible(form));
            form.UI.VideoDialog.Window.Visible = false;
            form.UI.HelpWindow.ShowHelp(500);
            Assert.Equal("FullScreen Help", Possible(form));
            form.UI.HelpWindow.MainWindow.Visible = false;

            form.UI.TitleWindow.MainWindow.Visible = true;
            Assert.Equal("FullScreen", Possible(form));
        });

    [InstalledFact]
    public void TheMapOfACampaignHasNoDragonMenu()
        => AtTitle((form, _, _) =>
        {
            _ = SmallCampaignPagesTests.OpenCampaignMap(form, side: 0);

            Assert.Equal("FullScreen", Possible(form));
        });

    [InstalledManifestFact(playedSave: true)]
    public void AScenarioOfACampaignSavesACampaign()
        => InGame((form, menu, dialogs) =>
        {
            form.UI.Engine.NewCampaign(WorldMapCampaign.ClassId);
            form.UI.Engine.Campaign!.FileName = "story.cam";
            form.UI.Engine.Campaign.ScenarioStarted = true;

            Pick(form, menu, place: MenuPlace.File, row: SaveRow);

            Assert.Equal("story.oacg", Path.GetFileName(Assert.Single(dialogs.Put).Path));
            Assert.Equal("story.cam", form.UI.Engine.Campaign.FileName);
        });

    [InstalledManifestFact(playedSave: true)]
    public void APickInAPlaceThatTheGameLeftDoesNothing()
        => InGame((form, menu, dialogs) =>
        {
            GameCommand open = menu.Command(MenuPlace.File, row: OpenRow);
            GoTo(form, place: "town");

            menu.Pick!(open);
            TitleSceneSizeTests.Step(form);

            Assert.Equal(0, dialogs.OpenCount);
        });

    [InstalledManifestFact(playedSave: true)]
    public void AMenuOfTheSystemGetsOnlyChanges()
        => InGame((form, menu, _) =>
        {
            int shown = menu.ShownCount;
            TitleSceneSizeTests.Step(form);
            TitleSceneSizeTests.Step(form);
            Assert.Equal(shown, menu.ShownCount);

            GoTo(form, place: "town");
            TitleSceneSizeTests.Step(form);
            Assert.Equal(shown + 1, menu.ShownCount);
            Assert.False(menu.Item(MenuPlace.File, row: OpenRow).Row.IsPossible);
        });

    [InstalledManifestFact(playedSave: true)]
    public void APickFromTheMenuClosesTheDragonMenu()
        => InGame((form, menu, _) =>
        {
            form.UI.PopupWindows.OverviewsMenu.SetVisibleWithoutUpdate(true);

            Pick(form, menu, place: MenuPlace.Help, row: 0);

            Assert.False(form.UI.PopupWindows.OverviewsMenu.Visible);
        });

    [InstalledManifestFact(playedSave: true)]
    public void OpenAsksAboutAGameThatIsNotSavedAndLeavesTheFileWhereItIs()
        => WithFolder(folder => InGame((form, menu, dialogs) =>
        {
            FileDialogWindow files = form.UI.FileDialogWindow;
            string outside = Path.Combine(folder, "Outside.asg");
            File.Copy(InstalledSave.Save, destFileName: outside);
            StrategicMap before = form.UI.Engine.StrategicMap;
            before.SetModified();
            string listed = files.Directory;

            Pick(form, menu, place: MenuPlace.File, row: OpenRow);
            Assert.Equal([".oasg", ".oacg", ".ohsm", ".asg", ".acg", ".hsm"], dialogs.Extensions);
            TitleSceneSizeTests.Step(form);
            Assert.False(menu.Item(MenuPlace.File, row: OpenRow).Row.IsPossible);
            Assert.False(menu.Item(MenuPlace.File, row: SaveRow).Row.IsPossible);
            dialogs.Answer!(new SaveFileAnswer.Chosen(outside));
            Steps(form, count: 3);
            Assert.True(form.UI.MessageDialog.Window.Visible, userMessage: "the game did not ask");
            Assert.Same(before, form.UI.Engine.StrategicMap);

            form.UI.MessageDialog.NoBtnClick();
            Steps(form, count: 5);

            Assert.NotSame(before, form.UI.Engine.StrategicMap);
            Assert.Equal("Outside.asg", FileDialogWindow.BareFileName(form.UI.Engine.StrategicMap.FileName));
            Assert.True(FileBoundary.IsExternal(form.UI.Engine.StrategicMap.FileName));
            // The list of the dragon menu stays at the folder of the game, and the file is not in it.
            Assert.Equal(listed, files.Directory);
            form.UI.NewTurnDialog.Window.Visible = false;
            files.Mode = FileDialogMode.Load;
            files.Window.Visible = true;
            Assert.Equal("", files.SaveFileNameEdit.Text);
            files.Window.Visible = false;
            files.Mode = FileDialogMode.Save;
            files.Window.Visible = true;
            Assert.Equal("Outside.oasg", files.SaveFileNameEdit.Text);
            files.Window.Visible = false;

            // The exit asks for a name in the folder of the game and does not write outside.
            form.UI.Engine.StrategicMap.SetModified();
            form.UI.Engine.StrategicMap.ExitGame(ExitGameMode.Exit, done: null);
            Steps(form, count: 2);
            form.UI.MessageDialog.YesBtnClick();
            Steps(form, count: 2);
            Assert.True(files.Window.Visible, userMessage: "the exit wrote to the file outside");
            Assert.Equal(["Outside.asg"], Directory.GetFiles(folder).Select(Path.GetFileName));
        }));

    [InstalledManifestFact(playedSave: true)]
    public void AFileFromOutsideWaitsUntilTheGameCanOpenIt()
        => WithFolder(folder => InGame((form, menu, _) =>
        {
            string outside = Path.Combine(folder, "Outside.asg");
            File.Copy(InstalledSave.Save, destFileName: outside);
            StrategicMap before = form.UI.Engine.StrategicMap;
            before.ResetModified();
            GoTo(form, place: "open dialog");

            form.OpenFile(outside);
            Steps(form, count: 3);
            Assert.Same(before, form.UI.Engine.StrategicMap);
            Assert.False(menu.Item(MenuPlace.File, row: OpenRow).Row.IsPossible);

            form.UI.GamePlayDialog.Window.Visible = false;
            Steps(form, count: 5);
            Assert.NotSame(before, form.UI.Engine.StrategicMap);
        }));

    [InstalledFact]
    public void AFileThatIsNoSaveTellsItAndTheTitleStays()
        => WithFolder(folder => AtTitle((form, _, _) =>
        {
            string broken = Path.Combine(folder, "Broken.oasg");
            File.WriteAllText(broken, contents: "no save");

            form.OpenFile(broken);
            Steps(form, count: 2);

            Assert.True(form.UI.MessageDialog.Window.Visible);
            Assert.Contains("Broken.oasg", form.UI.MessageDialog.MessageMemo.Items.Text, comparisonType: StringComparison.Ordinal);
            Assert.True(form.UI.TitleScene.Window.Visible);
        }));

    [InstalledManifestFact(playedSave: true)]
    public void SaveGivesAFinishedFileToTheSystemAndTheGameKeepsItsName()
        => WithFolder(folder => InGame((form, menu, dialogs) =>
        {
            StrategicMap map = form.UI.Engine.StrategicMap;
            map.SetModified();
            string name = map.FileName;

            Pick(form, menu, place: MenuPlace.File, row: SaveRow);
            (string path, Action<SaveFileAnswer> answer) = Assert.Single(dialogs.Put);
            Assert.Equal(Path.ChangeExtension(TestData.PlayedSaveName, extension: ".oasg"), Path.GetFileName(path));
            Assert.False(menu.Item(MenuPlace.File, row: SaveRow).Row.IsPossible);
            string target = Path.Combine(folder, "Mine.oasg");
            File.Move(path, destFileName: target);
            answer(new SaveFileAnswer.Chosen(target));
            TitleSceneSizeTests.Step(form);

            Assert.Equal(name, map.FileName);
            Assert.False(map.Status.Contains(HexSpriteMapStatuses.Modified));
            Assert.False(Directory.Exists(Path.GetDirectoryName(path)));
            Assert.True(FileBoundary.Open(RtlHost.Files.ExpandPath(target), profile: GameProfile.WorldMap) is FileOutcome<GameFileTree>.Worked);

            // The next save of this game offers the last name.
            Pick(form, menu, place: MenuPlace.File, row: SaveRow);
            Assert.Equal("Mine.oasg", Path.GetFileName(dialogs.Put[1].Path));
        }));

    [InstalledManifestTheory(playedSave: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void ASaveThatDidNotLeaveTheGameStaysUnsaved(bool isFailure)
        => InGame((form, menu, dialogs) =>
        {
            StrategicMap map = form.UI.Engine.StrategicMap;
            map.SetModified();
            Pick(form, menu, place: MenuPlace.File, row: SaveRow);
            (string path, Action<SaveFileAnswer> answer) = Assert.Single(dialogs.Put);

            answer(isFailure ? new SaveFileAnswer.Failed(path) : new SaveFileAnswer.Cancelled());
            TitleSceneSizeTests.Step(form);

            Assert.True(map.Status.Contains(HexSpriteMapStatuses.Modified));
            Assert.False(File.Exists(path));
            Assert.True(menu.Item(MenuPlace.File, row: SaveRow).Row.IsPossible);
        });

    // The game goes on behind the dialog, so its file can be older than the game when the player answers.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    [InlineData(false, false, false)]
    public void TheGameCountsAsSavedOnlyWhenThePlayerHasTheFile(bool isModified, bool isChangedLater, bool isChosen)
        => InGame((form, menu, dialogs) =>
        {
            StrategicMap map = form.UI.Engine.StrategicMap;
            map.RestoreModified(isModified);
            Pick(form, menu, place: MenuPlace.File, row: SaveRow);
            (string path, Action<SaveFileAnswer> answer) = Assert.Single(dialogs.Put);
            Assert.Equal(isModified, actual: map.Status.Contains(HexSpriteMapStatuses.Modified));
            if (isChangedLater)
            {
                map.SetModified();
            }

            answer(isChosen ? new SaveFileAnswer.Chosen(path) : new SaveFileAnswer.Cancelled());
            TitleSceneSizeTests.Step(form);

            Assert.Equal(isModified && (isChangedLater || !isChosen), actual: map.Status.Contains(HexSpriteMapStatuses.Modified));
        });

    [InstalledManifestFact(playedSave: true)]
    public void TheExitAsksWhileTheDialogOfASaveIsOpen()
        => InGame((form, menu, dialogs) =>
        {
            StrategicMap map = form.UI.Engine.StrategicMap;
            map.SetModified();
            Pick(form, menu, place: MenuPlace.File, row: SaveRow);
            _ = Assert.Single(dialogs.Put);

            map.ExitGame(ExitGameMode.Exit, done: null);
            Steps(form, count: 3);

            Assert.True(form.UI.MessageDialog.Window.Visible, userMessage: "the exit did not ask");
            Assert.Same(map, form.UI.Engine.StrategicMapOrNull);
        });

    [InstalledManifestFact(playedSave: true)]
    public void ASecondPickWaitsForTheWriteAndTheAnswerOfTheFirst()
        => InGame((form, menu, dialogs) =>
        {
            GameCommand save = menu.Command(MenuPlace.File, row: SaveRow);
            GameCommand open = menu.Command(MenuPlace.File, row: OpenRow);

            menu.Pick!(save);
            menu.Pick!(save);
            menu.Pick!(open);
            Steps(form, count: 6);

            string path = Assert.Single(dialogs.Put).Path;
            Assert.True(File.Exists(path));
            Assert.Equal(0, dialogs.OpenCount);
            Assert.False(save.IsPossible || open.IsPossible);

            dialogs.Put[0].Answer(new SaveFileAnswer.Cancelled());
            Steps(form, count: 2);
            Assert.True(save.IsPossible && open.IsPossible);
        });

    [InstalledManifestFact(playedSave: true)]
    public void AWriteThatFailsLeavesTheCommandsPossible()
        => InGame((form, menu, dialogs) =>
        {
            StrategicMap map = form.UI.Engine.StrategicMap;
            map.SetModified();
            string name = Path.ChangeExtension(TestData.PlayedSaveName, extension: ".oasg");
            _ = Directory.CreateDirectory(Path.Combine(Assert.IsType<string>(RtlHost.Files.UserDirectory), "Outgoing", name));

            Pick(form, menu, place: MenuPlace.File, row: SaveRow);

            Assert.Empty(dialogs.Put);
            Assert.True(menu.Item(MenuPlace.File, row: SaveRow).Row.IsPossible && menu.Item(MenuPlace.File, row: OpenRow).Row.IsPossible);
            Assert.True(map.Status.Contains(HexSpriteMapStatuses.Modified));
        });

    /// <summary>A system without a dialog answers inside of the call.</summary>
    [InstalledManifestFact(playedSave: true)]
    public void AnAnswerInsideOfTheCallFreesTheCommands()
        => InGame((form, menu, dialogs) =>
        {
            dialogs.AnswersAtOnce = true;
            form.UI.Engine.StrategicMap.SetModified();

            Pick(form, menu, place: MenuPlace.File, row: SaveRow);
            string path = Assert.Single(dialogs.Put).Path;
            Assert.False(File.Exists(path));
            Assert.True(form.UI.Engine.StrategicMap.Status.Contains(HexSpriteMapStatuses.Modified));
            Assert.True(menu.Item(MenuPlace.File, row: SaveRow).Row.IsPossible);

            Pick(form, menu, place: MenuPlace.File, row: OpenRow);
            Assert.True(form.UI.MessageDialog.Window.Visible);
            form.UI.MessageDialog.OKBtnClick();
            Steps(form, count: 2);
            Assert.True(menu.Item(MenuPlace.File, row: OpenRow).Row.IsPossible);
        });

    [InstalledFact]
    public void AStartEmptiesTheFolderOfAnInterruptedSave()
        => AtTitle((form, _, dialogs) =>
        {
            string folder = Directory.CreateDirectory(Path.Combine(Assert.IsType<string>(RtlHost.Files.UserDirectory), "Outgoing")).FullName;
            File.WriteAllText(Path.Combine(folder, "First.oasg"), contents: "");
            File.WriteAllText(Path.Combine(folder, "Second.oacg"), contents: "");

            _ = Attach(form, dialogs: dialogs);

            Assert.False(Directory.Exists(folder));
        });

    [InstalledManifestFact(playedSave: true)]
    public void AScaleIsThePickOfThePlayerAndAnOpenDialogFollows()
        => InGame((form, menu, _) =>
        {
            VideoDialog video = form.UI.VideoDialog;
            HeadlessDisplayHost host = (HeadlessDisplayHost)form.Display.Host;
            video.ShowModes();
            video.DisplayModesList.Selected = 2;
            TitleSceneSizeTests.Step(form);
            Assert.Equal([true, false, false], Scales(menu).Select(item => item.Row.IsChecked));
            Assert.False(host.ScaleChosenByPlayer);

            Pick(form, menu, place: MenuPlace.View, row: 1);

            Assert.Equal((2, 2, true), (host.Scale, host.RequestedScale, host.ScaleChosenByPlayer));
            Assert.Equal([false, true, false], Scales(menu).Select(item => item.Row.IsChecked));
            Assert.Equal(1, video.DisplayModesList.Selected);
            Assert.Equal(1, video.CurrentMode());
            Assert.Equal(VideoDialog.ScaleText(VideoDialog.Choices(host, isFullscreen: false)[1]), menu.Item(MenuPlace.View, row: 1).Row.Text);
        });

    [InstalledFact]
    public void AScaleAtTheTitleKeepsTheSizeOfTheTitle()
        => TitleSceneSizeTests.Boot(fullscreen: true, 3_840, 2_160, body: (form, host) =>
        {
            MenuDouble menu = Attach(form, dialogs: new DialogsDouble());
            (int, int) size = (form.Display.BackSurfaceWidth, form.Display.BackSurfaceHeight);

            Pick(form, menu, place: MenuPlace.View, row: 2);

            Assert.Equal((3, true), (host.RequestedScale, host.ScaleChosenByPlayer));
            Assert.Equal(size, (form.Display.BackSurfaceWidth, form.Display.BackSurfaceHeight));
        });

    [InstalledManifestFact(playedSave: true)]
    public void FullScreenIsThePickOfThePlayer()
        => InGame((form, menu, _) =>
        {
            HeadlessDisplayHost host = (HeadlessDisplayHost)form.Display.Host;
            MenuItem item = menu.Item(MenuPlace.View, row: 3);
            Assert.Equal((form.UI.VideoDialog.FullscreenLabel.Text, false), (item.Row.Text, item.Row.IsChecked));

            Pick(form, menu, place: MenuPlace.View, row: 3);

            Assert.Equal((true, true), (host.Fullscreen, host.DisplayModeChosenByPlayer));
            Assert.True(menu.Item(MenuPlace.View, row: 3).Row.IsChecked);
        });

    /// <summary>macOS fills the screen after the call, and it has a button of its own for it.</summary>
    [InstalledManifestFact(playedSave: true)]
    public void AFullScreenThatComesLaterGetsThePictureOfItsRow()
        => InGame((form, menu, _) =>
        {
            HeadlessDisplayHost host = (HeadlessDisplayHost)form.Display.Host;
            // The way back leaves the mode of a window, which is also what the switch of macOS sees.
            Pick(form, menu, place: MenuPlace.View, row: 3);
            Pick(form, menu, place: MenuPlace.View, row: 3);
            WindowLayoutCheck.Resize(form, 640, 480);
            Assert.False(host.Fullscreen);

            host.Fullscreen = true;
            form.DesktopChanged();
            Steps(form, count: 2);

            Assert.True(host.Fullscreen);
            Assert.Equal((1_920, 1_080), (form.Display.BackSurfaceWidth, form.Display.BackSurfaceHeight));
            Assert.Equal("1x (1920x1080)", menu.Item(MenuPlace.View, row: 0).Row.Text);
        });

    [InstalledFact]
    public void ATabletHasNoFullScreenRow()
        => TitleSceneSizeTests.Boot(fullscreen: true, 2_752, 2_064, capability: FullscreenCapability.ReadOnly, body: (form, _) =>
        {
            MenuDouble menu = Attach(form, dialogs: new DialogsDouble());

            Assert.All(menu.View(MenuPlace.View).Items, action: item => Assert.Null(item.Row.Shortcut));
        });

    [InstalledManifestFact(playedSave: true)]
    public void EachTopicOfTheHelpOpensItsText()
        => InGame((form, menu, _) =>
        {
            MenuView help = menu.View(MenuPlace.Help);
            Assert.Equal(8, help.Items.Select(item => item.Row.Text).Where(text => text.Length > 0).Distinct().Count());
            for (int i = 0; i < help.Items.Length; i++)
            {
                Pick(form, menu, place: MenuPlace.Help, row: i);

                Assert.True(form.UI.HelpWindow.MainWindow.Visible);
                Assert.Equal(help.Items[i].Row.Text, form.UI.HelpWindow.HeaderMemo.Items[0]);
                Assert.NotEqual(0, form.UI.HelpWindow.HelpMemo.Items.Count);
            }

            // The dragon menu has these two.
            form.UI.HelpWindow.ShowHelp(507);
            Assert.Equal(help.Items[0].Row.Text, form.UI.HelpWindow.HeaderMemo.Items[0]);
            form.UI.HelpWindow.ShowHelp(500);
            Assert.Equal(help.Items[1].Row.Text, form.UI.HelpWindow.HeaderMemo.Items[0]);
        });

    [InstalledManifestFact(playedSave: true)]
    public void PastePutsTheClipboardIntoTheTextField()
        => InGame((form, menu, _) =>
        {
            IClipboardService? previous = RtlHost.Clipboard;
            try
            {
                RtlHost.Clipboard = new ClipboardDouble("north");
                GoTo(form, place: "save dialog");
                form.UI.FileDialogWindow.SaveFileNameEdit.Text = "";

                Pick(form, menu, place: MenuPlace.Edit, row: 0);

                Assert.Equal("north", form.UI.FileDialogWindow.SaveFileNameEdit.Text);
            }
            finally
            {
                RtlHost.Clipboard = previous;
            }
        });

    [InstalledManifestTheory]
    [InlineData(GameSettings.Language.English, "File Edit View Help", "Open... Save... Paste")]
    [InlineData(GameSettings.Language.German, "Ablage Bearbeiten Darstellung Hilfe", "Öffnen... Sichern... Einsetzen")]
    [InlineData(GameSettings.Language.French, "Fichier Édition Présentation Aide", "Ouvrir... Enregistrer... Coller")]
    [InlineData(GameSettings.Language.Italian, "File Modifica Vista Guida", "Apri... Salva... Incolla")]
    [InlineData(GameSettings.Language.Spanish, "Archivo Edición Visualización Ayuda", "Abrir... Guardar... Pegar")]
    public void TheTextsFollowTheLanguageOfTheGame(GameSettings.Language language, string titles, string rows)
        => WindowLayoutCheck.Boot(640, 480, language: language, body: (form, _) =>
        {
            MenuDouble menu = Attach(form, dialogs: new DialogsDouble());

            Assert.Equal(titles, string.Join(' ', values: menu.Menus.Select(view => view.Title)));
            Assert.Equal(rows, string.Join(' ', values: menu.Menus.Take(2).SelectMany(view => view.Items).Select(item => item.Row.Text)));
            // The menu of iPadOS gives this one row the action that the system knows as a paste.
            Assert.Same(menu.Item(MenuPlace.Edit, row: 0).Command, Assert.Single(menu.Menus.SelectMany(view => view.Items), item => item.Command.IsPaste).Command);
            Assert.Equal(HelpWindow.TitleOf(form.UI.Engine, helpId: 507), menu.Item(MenuPlace.Help, row: 0).Row.Text);
        });

    [Fact]
    public void AKeyWithCommandIsNoKeyOfTheGame()
    {
        Assert.Equal([], Keys(new InputMapper { HasCommandKey = true }, keycode: 'o'));
        Assert.Equal([ShiftStates.Control], Keys(new InputMapper { HasCommandKey = true }, keycode: 'v'));
        Assert.Equal([], Keys(new InputMapper { HasCommandKey = true, MenuPastes = true }, keycode: 'v'));
        // The same key of another keyboard is the Windows key.
        Assert.Equal([default], Keys(new InputMapper { HasCommandKey = false }, keycode: 'o'));
    }

    private static List<ShiftStates> Keys(InputMapper mapper, int keycode)
    {
        KeySink sink = new();
        mapper.Key(keycode, scancode: 0, keyModifiers: 1_024, down: true, repeat: false, sink);
        return sink.Keys;
    }

    // The dialog asked about the name that it gives back, and about no other one.
    [Theory]
    [InlineData("Mine.oasg", "Mine.oasg", "new")]
    [InlineData("Mine.OASG", "Mine.OASG", "new")]
    [InlineData("Other", "Other.oasg", "new")]
    [InlineData("Other.txt", "Other.txt.oasg", "new")]
    [InlineData("Mine", "Mine.oasg", "old")]
    public unsafe void ASaveHasItsExtensionAndReplacesOnlyWhatThePlayerAgreedTo(string picked, string written, string content)
        => WithFolder(folder =>
        {
            string source = Path.Combine(folder, "Outgoing.oasg");
            File.WriteAllText(source, contents: "new");
            string target = Path.Combine(folder, written);
            if (picked.StartsWith("Mine", comparisonType: StringComparison.Ordinal))
            {
                File.WriteAllText(target, contents: "old");
            }

            SaveFileAnswer answer = new SdlSaveDialogs(window: null).Move(source, target: Path.Combine(folder, picked));

            Assert.Equal(content, File.ReadAllText(target));
            Assert.Equal(content == "new" ? new SaveFileAnswer.Chosen(target) : new SaveFileAnswer.Failed(target), actual: answer);
            Assert.DoesNotContain(Directory.GetFiles(folder), static file => Path.GetExtension(file).Length == 0);
        });

    /// <summary>A picture, a splash and the film have a size of their own. A change of the display leaves it on every system.</summary>
    [InstalledManifestTheory(playedSave: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void AChangeOfTheDisplayLeavesASceneWithItsOwnSize(bool isLate)
        => InGame((form, _, _) =>
        {
            HeadlessDisplayHost host = (HeadlessDisplayHost)form.Display.Host;
            VideoDialog video = form.UI.VideoDialog;
            video.SetSceneSize(640, 480);
            host.Fullscreen = true;
            video.ApplyMode();
            // The switch to full screen can end after the picture came. The mode still says window then.
            VideoDialog.ScreenMode mode = isLate ? VideoDialog.ScreenMode.Windowed : VideoDialog.ScreenMode.Game;
            VideoDialog.SetVideoMode(video, fullScreen: mode);
            VideoDialog.SceneState before = video.CaptureScene();
            Assert.Equal(mode, actual: before.FullScreen);

            form.DesktopChanged();
            Steps(form, count: 2);

            Assert.Equal(before with { ModeChanged = false }, video.CaptureScene());
        });

    private static void GoTo(MainForm form, string place)
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        switch (place)
        {
            case "own turn":
                break;
            case "turn of another player":
                map.CurrentPlayer = map.Players.First(player => player.PlayerIndex != map.SeatedPlayer && player.PlayerIndex != PlayerId.Independent).PlayerIndex;
                break;
            case "nobody is seated":
                // With turns at the same time only the empty seat forbids the save.
                GoTo(form, place: "turns at the same time");
                map.SetSeatedPlayer(null);
                break;
            case "turns at the same time":
                GoTo(form, place: "turn of another player");
                map.SetupPlayerControl(PlayMode.Simultaneous, connection: PlayerConnectionType.Local);
                break;
            case "e-mail game":
                map.ConnectionType = PlayerConnectionType.Email;
                map.SetupPlayerControl(PlayMode.Turn, connection: PlayerConnectionType.Email);
                break;
            case "battle":
                EventWindowBattleTestBase.StartBattle(form, report: new StringBuilder());
                form.UI.General.Manager.OverlayPriority = 0;
                // The battle ends with the turn of the seated player, so only the battle forbids the save.
                map.CurrentPlayer = map.SeatedPlayer;
                break;
            case "battle of a picture":
                ui.FastBattleWindow.MainWindow.SetVisibleWithoutUpdate(true);
                break;
            case "town":
                City city = SmallPlaceScreenTests.Structures<City>(map).First();
                city.SetPlayer(map.SeatedPlayer);
                ui.CityScreen.ShowCity(city);
                break;
            case "open dialog":
                ui.GamePlayDialog.Window.Visible = true;
                break;
            case "video settings":
                ui.VideoDialog.ShowModes();
                break;
            case "help window":
                ui.HelpWindow.ShowHelp(500);
                break;
            case "save dialog":
                ui.FileDialogWindow.Mode = FileDialogMode.Save;
                ui.FileDialogWindow.Window.Visible = true;
                Steps(form, count: 2);
                Assert.DoesNotContain("Paste", Possible(form), comparisonType: StringComparison.Ordinal);
                SmallWindowTests.Tap(form, control: ui.FileDialogWindow.SaveFileNameEdit);
                break;
            case "next player of a hot seat":
                ui.NewTurnDialog.Window.Visible = true;
                break;
            case "game that loads":
                ui.General.Manager.OverlayPriority = WindowManager.LoadOverlayPriority;
                break;
            case "film":
                ui.IntroScene.Window.SetVisibleWithoutUpdate(true);
                GoTo(form, place: "open dialog");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(place));
        }
    }

    private static string Possible(MainForm form)
        => string.Join(' ', values: new GameCommands(form.UI, menuBar: new MenuDouble(), dialogs: new DialogsDouble(), file: new ArrivingFile(form.UI)).Menus()
            .SelectMany(view => view.Items)
            .Where(item => item.Row.IsPossible)
            .Select(item => item.Command.GetType().Name.Replace("Command", newValue: ""))
            .Distinct());

    private static IEnumerable<MenuItem> Scales(MenuDouble menu) => menu.View(MenuPlace.View).Items.Where(item => item.Row.Shortcut is null);

    private static void Pick(MainForm form, MenuDouble menu, MenuPlace place, int row)
    {
        menu.Pick!(menu.Command(place, row));
        // The save goes through the queue of the turn, and the dialog opens in the frame after it.
        Steps(form, count: 6);
    }

    private static void Steps(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            TitleSceneSizeTests.Step(form);
        }
    }

    private static MenuDouble Attach(MainForm form, DialogsDouble dialogs)
    {
        MenuDouble menu = new();
        form.ShowMenus(menu, dialogs: dialogs);
        TitleSceneSizeTests.Step(form);
        return menu;
    }

    private static void InGame(Action<MainForm, MenuDouble, DialogsDouble> test)
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: (form, _) =>
        {
            SmallWindowTests.Map(form).SetModified();
            form.UI.Engine.Hooks.SuppressAI = true;
            form.UI.General.Manager.OverlayPriority = 0;
            DialogsDouble dialogs = new();
            test(form, Attach(form, dialogs: dialogs), dialogs);
        });

    private static void AtTitle(Action<MainForm, MenuDouble, DialogsDouble> test)
        => WindowLayoutCheck.Boot(640, 480, body: (form, _) =>
        {
            DialogsDouble dialogs = new();
            test(form, Attach(form, dialogs: dialogs), dialogs);
        });

    private static void WithFolder(Action<string> test)
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-i819-");
        try
        {
            test(folder.FullName);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private sealed class MenuDouble : IMenuBar
    {
        public IReadOnlyList<MenuView> Menus { get; private set; } = [];

        public Action<GameCommand>? Pick { get; private set; }

        public int ShownCount { get; private set; }

        public void Show(IReadOnlyList<MenuView> menus, Action<GameCommand> pick)
        {
            Menus = menus;
            Pick = pick;
            ShownCount++;
        }

        public MenuView View(MenuPlace place) => Menus.Single(view => view.Place == place);

        public MenuItem Item(MenuPlace place, int row) => View(place).Items[row];

        public GameCommand Command(MenuPlace place, int row) => Item(place, row).Command;
    }

    private sealed class DialogsDouble : ISaveFileDialogs
    {
        public int OpenCount { get; private set; }

        public IReadOnlyList<string> Extensions { get; private set; } = [];

        public Action<SaveFileAnswer>? Answer { get; private set; }

        public bool AnswersAtOnce { get; set; }

        public List<(string Path, Action<SaveFileAnswer> Answer)> Put { get; } = [];

        public void ChooseFile(IReadOnlyList<string> extensions, Action<SaveFileAnswer> answer)
        {
            OpenCount++;
            Extensions = extensions;
            Answer = answer;
            AnswerAtOnce(answer);
        }

        public void PutFile(string path, Action<SaveFileAnswer> answer)
        {
            Put.Add((path, answer));
            AnswerAtOnce(answer);
        }

        private void AnswerAtOnce(Action<SaveFileAnswer> answer)
        {
            if (AnswersAtOnce)
            {
                answer(new SaveFileAnswer.Failed(""));
            }
        }
    }

    private sealed class ClipboardDouble(string text) : IClipboardService
    {
        public string Text { get; set; } = text;
    }

    private sealed class KeySink : IDisplayEvents
    {
        public List<ShiftStates> Keys { get; } = [];

        public void KeyDown(VirtualKey key, ShiftStates shift) => Keys.Add(shift);
    }
}
