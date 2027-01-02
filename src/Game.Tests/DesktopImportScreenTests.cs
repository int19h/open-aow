using System.IO.Compression;
using System.Runtime.InteropServices;
using Aow.Platform.Import;
using Aow.Rtl.Localize;
using SDL;
using Xunit.Abstractions;
using static SDL.SDL3;

namespace Aow.Game.Tests;

/// <summary>Issue 821. The buttons, the texts and the layout of the desktop screen that asks for the game files, without a window.</summary>
[Collection("Engine")]
[EngineState]
public sealed class DesktopImportScreenTests(ITestOutputHelper output) : IDisposable
{
    private readonly ImportScene _scene = new();

    public void Dispose() => _scene.Dispose();

    [Fact]
    public void AChosenFolderEndsTheScreen()
    {
        string game = _scene.PutGame("game");
        using DesktopImportModel model = _scene.Model();
        Assert.Equal<ImportAction>([ImportAction.ChooseFolder, ImportAction.ChooseFile], model.Actions);
        model.Press(ImportAction.ChooseFolder);
        Assert.False(model.IsEnabled);

        // A second click while the dialog is open opens no second one.
        model.Press(ImportAction.ChooseFile);
        Assert.Equal([true], _scene.Dialogs.Asked);
        _scene.Dialogs.Answer(game);
        Finish(model);
        Assert.Equal(game, model.Chosen?.Folder);
    }

    [Fact]
    public void ARefusedChoiceSaysWhyAndTheScreenStays()
    {
        string empty = Directory.CreateDirectory(Path.Combine(_scene.Root, "empty")).FullName;
        string text = Path.Combine(_scene.Root, "notes.txt");
        File.WriteAllText(text, contents: "notes");
        using DesktopImportModel model = _scene.Model();
        Choose(model, action: ImportAction.ChooseFolder, path: empty);
        Assert.Equal(ImportText.FolderWithoutGame, model.Message);
        Choose(model, action: ImportAction.ChooseFile, path: null);
        Assert.Equal(ImportText.FolderWithoutGame, model.Message);
        Choose(model, action: ImportAction.ChooseFile, path: text);
        Assert.Equal(ImportText.UnknownFile, model.Message);
        Assert.Null(model.Progress);
        Choose(model, action: ImportAction.ChooseFile, path: Path.Combine(_scene.Root, "absent.zip"));
        Assert.StartsWith(ImportText.Failed, model.Message, comparisonType: StringComparison.Ordinal);

        model.Press(ImportAction.ChooseFolder);
        _scene.Dialogs.Fail();
        Finish(model);
        Assert.Equal(ImportText.NoDialog, model.Message);
        Assert.True(model.IsEnabled);
        Assert.Null(model.Chosen);
    }

    [Fact]
    public void AnImportShowsItsProgressAndCancelLeavesNothing()
    {
        string zip = _scene.PutZip();
        using DesktopImportModel model = _scene.Model();
        model.Press(ImportAction.ChooseFile);
        _scene.Dialogs.Answer(zip);
        model.Update();
        _ = Assert.NotNull(model.Progress);
        Assert.Equal<ImportAction>([ImportAction.Cancel], model.Actions);
        model.Press(ImportAction.ChooseFile);
        _ = Assert.Single(_scene.Dialogs.Asked);
        model.Press(model.Focused);
        Assert.False(model.IsEnabled);
        Finish(model);
        Assert.Null(model.Chosen);
        Assert.Null(model.Message);
        Assert.Equal([zip], Directory.GetFileSystemEntries(_scene.Root).Where(static name => !name.EndsWith(FolderLock.Suffix, comparisonType: StringComparison.Ordinal)));

        Choose(model, action: ImportAction.ChooseFile, path: zip);
        using FolderLock? folderLock = model.Chosen?.Lock;
        Assert.NotNull(folderLock);
        Assert.Equal(new(_scene.User + "-GameData", UserDirectory: _scene.User, IsImported: true), model.Chosen! with { Lock = null });
    }

    [Fact]
    public void AClosedScreenWaitsForTheEndOfItsImport()
    {
        string zip = _scene.PutZip();
        DesktopImportModel model = _scene.Model();
        model.Press(ImportAction.ChooseFile);
        _scene.Dialogs.Answer(zip);
        model.Update();
        model.Dispose();
        Assert.Equal([zip], Directory.GetFileSystemEntries(_scene.Root).Where(static name => !name.EndsWith(FolderLock.Suffix, comparisonType: StringComparison.Ordinal)));
    }

    [Fact]
    public void TryAgainLooksAtTheSamePlace()
    {
        string game = _scene.PutGame("game"), away = Path.Combine(_scene.Root, "away");
        _ = _scene.Files.UseFolder(game);
        Directory.Move(game, destDirName: away);
        DesktopStart.Ask ask = Assert.IsType<DesktopStart.Ask>(_scene.Files.Next());
        using DesktopImportModel model = _scene.Model(ask);
        Assert.Equal(ImportAction.TryAgain, model.Focused);
        model.Press(ImportAction.TryAgain);
        Finish(model);
        Assert.Equal(ask.Message, model.Message);
        Assert.Null(model.Chosen);
        Directory.Move(away, destDirName: game);
        model.Press(ImportAction.TryAgain);
        Finish(model);
        Assert.Equal(game, model.Chosen?.Folder);
    }

    /// <summary>The start that waits shows why, its buttons rest, and it plays as soon as the other process has finished.</summary>
    [Fact]
    public void AStartThatWaitsPlaysWhenTheOtherProcessHasFinished()
    {
        string folder = _scene.User + "-GameData";
        using DesktopImportModel model = _scene.Model(new(MobileStart.Import, IsWaiting: true));
        using (FolderLock.TryTake(folder, isShared: false))
        {
            Assert.Equal(ImportScreenText.WaitsForImport, model.Explanation);
            model.Press(ImportAction.ChooseFile);
            Assert.Empty(_scene.Dialogs.Asked);
            Wait(model, isWaiting: static model => !model.IsEnabled, limit: TimeSpan.FromSeconds(2));
            _ = _scene.PutGame(Path.GetFileName(folder));
        }

        Wait(model, isWaiting: static model => model.Chosen is null, limit: TimeSpan.FromSeconds(60));
        using FolderLock? folderLock = model.Chosen?.Lock;
        Assert.Equal(folder, model.Chosen?.Folder);
    }

    /// <summary>The other process gave up. A player who chose a file is at the screen again, and no installed copy takes over.</summary>
    [Fact]
    public void AStartThatWaitsAfterAChoiceGoesBackToTheScreen()
    {
        string zip = _scene.PutZip();
        using DesktopImportModel model = _scene.Model(new(MobileStart.ImportAfterDamage, Message: "earlier", CanTryAgain: true));
        using (FolderLock.TryTake(_scene.User + "-GameData", isShared: false))
        {
            model.Press(ImportAction.ChooseFile);
            _scene.Dialogs.Answer(zip);
            Wait(model, isWaiting: static model => model.Explanation != ImportScreenText.WaitsForImport, limit: TimeSpan.FromSeconds(60));
            Assert.Null(model.Progress);
            Assert.Null(model.Message);
        }

        Wait(model, isWaiting: static model => !model.IsEnabled, limit: TimeSpan.FromSeconds(60));
        Assert.Equal(ImportText.TitleAgain, model.Title);
        Assert.Contains(ImportAction.TryAgain, collection: model.Actions);
        Assert.Null(model.Message);
    }

    /// <summary>A path of any player shows with letters that the font has. The title of the window has the path itself.</summary>
    [Theory]
    [InlineData("\u0141ukasz/Gry", "Lukasz/Gry")]
    [InlineData("J\u016Fr\u00EDk/\u010Cesk\u00E9 hry", "Jur\u00EDk/Cesk\u00E9 hry")]
    [InlineData("\u0130brahim \u015Eahin \u011E\u0131", "Ibrahim Sahin Gi")]
    [InlineData("Nguy\u1EC5n \u0110\u1EE9c", "Nguyen Duc")]
    [InlineData("Ge\u0301za \u0150ry", "G\u00E9za Ory")]
    [InlineData("\u0418\u0433\u0440\u044B/AoW", "????/AoW")]
    [InlineData("\u30B2\uD83C\uDFAE", "??")]
    public void ALetterWithoutAPictureLosesItsAccent(string path, string shown)
    {
        Assert.Equal(shown, ImportLayout.Shown(path));
        Assert.False(ImportLayout.IsShown(path));
        Assert.True(ImportLayout.IsShown(ImportLayout.Shown(path)));
    }

    /// <summary>The font inside SDL has the letters of Western Europe. Each sentence shows with real letters and inside the window.</summary>
    [Fact]
    public void EverySentenceFitsInFiveLanguages()
    {
        string[] texts = [.. typeof(ImportText).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Where(static field => field.IsLiteral).Select(static field => (string)field.GetRawConstantValue()!)];
        string folder = string.Concat(Enumerable.Repeat("/a long folder/without-any-blank-in-its-name-so-that-a-row-has-to-cut-it", count: 3));
        foreach (GameSettings.Language language in new[] { GameSettings.Language.English, GameSettings.Language.German, GameSettings.Language.French, GameSettings.Language.Italian, GameSettings.Language.Spanish })
        {
            using SavedLanguage saved = new(language);
            foreach (string text in texts)
            {
                Assert.All(ImportLayout.Shown(PortMessage.Translate(text)).Replace("\n", ""), static letter => Assert.True(SmallFont.HasLetter(letter), userMessage: $"{letter}"));
            }

            int tallest = 0;
            foreach (MobileStart mode in new[] { MobileStart.Import, MobileStart.ImportAfterDamage })
            {
                foreach (string? message in texts.Select(text => PortMessage.Format(text, arguments: [folder])).Prepend(null))
                {
                    using DesktopImportModel model = _scene.Model(new(mode, Message: message, CanTryAgain: true));
                    foreach (int width in new[] { ImportLayout.PreferredWidth, 400, 900 })
                    {
                        ImportLayout layout = new(model, width);
                        AssertInside(layout, width);
                        if (width == ImportLayout.PreferredWidth)
                        {
                            tallest = Math.Max(tallest, layout.Height);
                        }
                    }
                }
            }

            output.WriteLine($"{language}: the tallest screen has {tallest} points");

            // Twice the size on a display with 1080 rows and a bar of the system.
            Assert.InRange(tallest, low: 200, high: 486);
        }
    }

    [Fact]
    public void RowsBreakAtBlanksAndAListKeepsItsIndent()
    {
        Assert.Equal(["one two", "three"], ImportLayout.Wrap("one two three", columns: 9));
        Assert.Equal(["a", "", "b"], ImportLayout.Wrap("a\n\nb", columns: 9));
        Assert.Equal(["see", "/123/5678", "9/x end"], ImportLayout.Wrap("see /123/56789/x end", columns: 9));
        Assert.Equal(["·  one", "   two"], ImportLayout.Wrap(ImportLayout.Shown("•  one two"), columns: 9));
    }

    private static void AssertInside(ImportLayout layout, int width)
    {
        int bottom = 0;
        foreach (ImportRow row in layout.Rows)
        {
            int size = ImportLayout.LetterSize * (row.Kind == ImportRowKind.Title ? 2 : 1);
            Assert.True(row.X >= 0 && row.X + (row.Text.Length * size) <= width, userMessage: row.Text);
            Assert.True(row.Y >= bottom, userMessage: row.Text);
            bottom = row.Y + size;
        }

        ImportArea[] areas = [.. layout.Buttons.Select(static button => button.Area)];
        Assert.All(areas, area => Assert.True(area.X >= 0 && area.X + area.Width <= width && area.Y >= bottom && area.Y + area.Height <= layout.Height));
        Assert.All(layout.Buttons, static button => Assert.True(button.Text.Length * ImportLayout.LetterSize < button.Area.Width));
        for (int i = 1; i < areas.Length; i++)
        {
            Assert.True(areas[i].X >= areas[i - 1].X + areas[i - 1].Width || areas[i].Y >= areas[i - 1].Y + areas[i - 1].Height);
        }
    }

    private void Choose(DesktopImportModel model, ImportAction action, string? path)
    {
        model.Press(action);
        _scene.Dialogs.Answer(path);
        Finish(model);
    }

    private static void Wait(DesktopImportModel model, Func<DesktopImportModel, bool> isWaiting, TimeSpan limit)
        => _ = SpinWait.SpinUntil(() =>
        {
            model.Update();
            return !isWaiting(model);
        }, timeout: limit);

    private static void Finish(DesktopImportModel model)
    {
        bool isFinished = SpinWait.SpinUntil(() =>
        {
            model.Update();
            return (model.IsEnabled && model.Progress is null) || model.Chosen is not null;
        }, timeout: TimeSpan.FromSeconds(60));
        Assert.True(isFinished);
    }
}

/// <summary>Issue 821. The same screen in a window of SDL. The dialogs have a stand-in.</summary>
[Collection("SDL window")]
public sealed unsafe class DesktopImportWindowTests
{
    /// <summary>A computer without an installed copy shows the screen. AOW_LAYOUT_PICTURES names a folder for its pictures.</summary>
    [SdlWindowTheory]
    [InlineData(50)]
    [InlineData(100)]
    [InlineData(200)]
    public void TheScreenFollowsTheScaleOfTheDisplay(int percent)
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopImportWindowTests), methodName: nameof(TheScreenFollowsTheScaleOfTheDisplay), output: null, percent))
        {
            return;
        }

        foreach (GameSettings.Language language in new[] { GameSettings.Language.English, GameSettings.Language.German })
        {
            using SavedLanguage saved = new(language);
            using ImportScene scene = new();
            DesktopStart.Ask? asked = null;
            _ = DesktopGameFiles.Find(gameRoot: null, environmentRoot: null, chooses: false, userDirectory: scene.User, installedGames: static () => new(registry: null, steamFolders: []), show: (_, ask) =>
            {
                asked = ask;
                return null;
            });
            using DesktopImportScreen screen = new(scene.Files, ask: asked!, dialogs: scene.Dialogs, displayScale: percent / 100f);
            int plain = ColorCount(screen, pictureName: $"import-{language}-{percent}");

            // The display of this computer can be too small for the scale. Then the largest zoom that fits takes its place.
            int wanted = 2 * percent / 100;
            (int width, int height) = PixelSize(screen);
            Assert.Equal(Enumerable.Range(1, count: wanted).Last(zoom => zoom == 1 || new ImportLayout(screen.Model, width: width / zoom).Height * zoom <= height), screen.Zoom);

            screen.Model.Press(ImportAction.ChooseFolder);
            scene.Dialogs.Answer(scene.Root);
            Assert.Null(RunUntil(screen, static screen => screen.Model.Message is not null));
            int refused = ColorCount(screen, pictureName: $"import-{language}-{percent}-refused");
            Assert.True(plain >= 4 && refused > plain, userMessage: $"{plain} and {refused} colors");

            // The smallest window has one pixel for a point and cuts nothing off.
            SDL_Window* window = SDL_GetRenderWindow(screen.Renderer);
            Assert.True(SDL_SetWindowSize(window, w: 50, h: 50));
            _ = SDL_SyncWindow(window);
            _ = screen.Run(frameLimit: 1);
            (width, height) = PixelSize(screen);
            Assert.All(screen.Layout.Buttons, button => Assert.True((button.Area.X + button.Area.Width) * screen.Zoom <= width && (button.Area.Y + button.Area.Height) * screen.Zoom <= height));
        }
    }

    [SdlWindowFact]
    public void TheMouseAndTheKeyboardPressTheButtons()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopImportWindowTests), methodName: nameof(TheMouseAndTheKeyboardPressTheButtons), output: null))
        {
            return;
        }

        using ImportScene scene = new();
        using DesktopImportScreen screen = new(scene.Files, ask: new(MobileStart.Import), dialogs: scene.Dialogs, displayScale: 1);
        ImportArea folder = screen.Layout.Buttons[0].Area, file = screen.Layout.Buttons[1].Area;

        // A press that leaves the button is no click.
        Click(screen, from: file, to: folder);
        Assert.Empty(scene.Dialogs.Asked);
        Click(screen, from: file, to: file);
        Assert.Equal([false], scene.Dialogs.Asked);
        Cancel(screen, scene);
        Click(screen, from: folder, to: folder);
        Assert.Equal([false, true], scene.Dialogs.Asked);
        Cancel(screen, scene);

        Assert.Equal(ImportAction.ChooseFolder, screen.Model.Focused);
        Key(screen, key: SDL_Keycode.SDLK_TAB);
        Assert.Equal(ImportAction.ChooseFile, screen.Model.Focused);
        Key(screen, key: SDL_Keycode.SDLK_RETURN);
        Assert.Equal([false, true, false], scene.Dialogs.Asked);
        Cancel(screen, scene);
        Key(screen, key: SDL_Keycode.SDLK_LEFT);
        Key(screen, key: SDL_Keycode.SDLK_SPACE);
        Assert.Equal([false, true, false, true], scene.Dialogs.Asked);
        scene.Dialogs.Answer(scene.PutGame("game"));
        Assert.Equal(Path.Combine(scene.Root, "game"), screen.Run(frameLimit: 1_000)?.Folder);
    }

    /// <summary>SDL shows a box for a letter that it does not draw, such as the one after Latin-1.</summary>
    [SdlWindowFact]
    public void EachLetterHasAPicture()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopImportWindowTests), methodName: nameof(EachLetterHasAPicture), output: null))
        {
            return;
        }

        using ImportScene scene = new();
        using DesktopImportScreen screen = new(scene.Files, ask: new(MobileStart.Import), dialogs: scene.Dialogs, displayScale: 1);
        string box = Picture('\u0100');
        Assert.Contains('#', collection: box);
        for (char letter = '!'; letter <= '\u00FF'; letter++)
        {
            if (SmallFont.HasLetter(letter) && letter != '\u00A0')
            {
                string picture = Picture(letter);
                Assert.True(picture != box && picture.Contains('#'), userMessage: $"{letter}\n{picture}");
            }
        }

        Assert.Equal("##..##..|........|.####...|....##..|.#####..|##..##..|.######.|........", Picture('\u00E4'));

        string Picture(char letter)
        {
            SDL_Renderer* renderer = screen.Renderer;
            _ = SDL_SetRenderDrawColor(renderer, r: 0, g: 0, b: 0, a: 255);
            _ = SDL_RenderClear(renderer);
            _ = SDL_SetRenderDrawColor(renderer, r: 255, g: 255, b: 255, a: 255);
            SmallFont.Draw(renderer, text: letter.ToString(), x: 0, y: 0);
            SDL_Rect area = new() { w = ImportLayout.LetterSize, h = ImportLayout.LetterSize };
            SDL_Surface* surface = SDL_RenderReadPixels(renderer, rect: &area);
            string picture = "";
            for (int i = 0; i < 64; i++)
            {
                byte red, green, blue, alpha;
                Assert.True(SDL_ReadSurfacePixel(surface, x: i % 8, y: i / 8, r: &red, g: &green, b: &blue, a: &alpha));
                picture += (i > 0 && i % 8 == 0 ? "|" : "") + (red > 127 ? '#' : '.');
            }

            SDL_DestroySurface(surface);
            return picture;
        }
    }

    [SdlWindowFact]
    public void TheCloseButtonEndsTheScreenWithoutAChoice()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopImportWindowTests), methodName: nameof(TheCloseButtonEndsTheScreenWithoutAChoice), output: null))
        {
            return;
        }

        using ImportScene scene = new();
        foreach (bool isEscape in new[] { false, true })
        {
            using DesktopImportScreen screen = new(scene.Files, ask: new(MobileStart.Import), dialogs: scene.Dialogs, displayScale: 1);
            SDL_Event close = default;
            close.type = (uint)(isEscape ? SDL_EventType.SDL_EVENT_KEY_DOWN : SDL_EventType.SDL_EVENT_QUIT);
            if (isEscape)
            {
                close.key.key = SDL_Keycode.SDLK_ESCAPE;
            }

            Assert.True(SDL_PushEvent(&close));
            Assert.Null(screen.Run(frameLimit: 0));
            Assert.False(Directory.Exists(scene.User));
        }
    }

    /// <summary>A save or a map that the player opens while the screen is there goes on to the game. The last one wins.</summary>
    [SdlWindowFact]
    public void AFileOfTheGameWaitsBehindTheScreen()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopImportWindowTests), methodName: nameof(AFileOfTheGameWaitsBehindTheScreen), output: null))
        {
            return;
        }

        using ImportScene scene = new();
        using DesktopImportScreen screen = new(scene.Files, ask: new(MobileStart.Import), dialogs: scene.Dialogs, displayScale: 1);
        foreach (string file in new[] { "First.oasg", "Second.hsm", "Setup.exe" })
        {
            nint text = Marshal.StringToCoTaskMemUTF8(file);
            SDL_Event drop = new() { drop = new SDL_DropEvent { type = SDL_EventType.SDL_EVENT_DROP_FILE, data = (byte*)text } };
            screen.Take(drop);
            Marshal.FreeCoTaskMem(text);
        }

        screen.Model.Press(ImportAction.ChooseFolder);
        scene.Dialogs.Answer(scene.PutGame("Age of Wonders"));
        DesktopStart.Play? play = RunUntil(screen, isDone: static _ => false);
        Assert.Equal("Second.hsm", Assert.IsType<DesktopStart.Play>(play).OpenedFile);
    }

    /// <summary>Escape stops an import first, and the screen stays.</summary>
    [SdlWindowFact]
    public void EscapeDuringAnImportKeepsTheScreen()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopImportWindowTests), methodName: nameof(EscapeDuringAnImportKeepsTheScreen), output: null))
        {
            return;
        }

        using ImportScene scene = new();
        string zip = scene.PutZip();
        using DesktopImportScreen screen = new(scene.Files, ask: new(MobileStart.Import), dialogs: scene.Dialogs, displayScale: 1);
        screen.Model.Press(ImportAction.ChooseFile);
        scene.Dialogs.Answer(zip);
        screen.Model.Update();
        _ = Assert.NotNull(screen.Model.Progress);
        Key(screen, key: SDL_Keycode.SDLK_ESCAPE);
        Assert.Null(RunUntil(screen, isDone: static screen => screen.Model.IsEnabled));
        Assert.True(screen.Model.IsEnabled && screen.Model.Progress is null);
    }

    /// <summary>The longest translation with a long path fits into the smallest window, and the title has the path with its own letters.</summary>
    [SdlWindowFact]
    public void TheSmallestWindowHoldsALongMessage()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopImportWindowTests), methodName: nameof(TheSmallestWindowHoldsALongMessage), output: null))
        {
            return;
        }

        using SavedLanguage saved = new(GameSettings.Language.French);
        using ImportScene scene = new();
        string place = Path.Combine("Gry \u0141ukasza", string.Join("/", values: Enumerable.Repeat("Age of Wonders", count: 12)));
        using DesktopImportScreen screen = new(scene.Files, ask: new(MobileStart.ImportAfterDamage, Message: ImportScreenText.FolderIsGone(place), CanTryAgain: true, Place: place), dialogs: scene.Dialogs, displayScale: 2);
        SDL_Window* window = SDL_GetRenderWindow(screen.Renderer);
        Assert.Equal($"OpenAoW: {place}", SDL_GetWindowTitle(window));
        Assert.True(SDL_SetWindowSize(window, w: 50, h: 50));
        _ = SDL_SyncWindow(window);
        screen.Draw();
        (int width, int height) = PixelSize(screen);
        Assert.True(screen.Layout.Height * screen.Zoom <= height, userMessage: $"{screen.Layout.Height} x {screen.Zoom} in {height}");
        Assert.All(screen.Layout.Rows, row => Assert.True((row.X + (row.Text.Length * ImportLayout.LetterSize * (row.Kind == ImportRowKind.Title ? 2 : 1))) * screen.Zoom <= width));
        Assert.All(screen.Layout.Buttons, button => Assert.True((button.Area.X + button.Area.Width) * screen.Zoom <= width));
    }

    /// <summary>A terminal without a display gets the sentence that names --game-root, as before.</summary>
    [SdlWindowFact]
    public void WithoutADisplayTheErrorNamesTheOption()
    {
        if (SdlWindowTestHost.Dispatch(typeof(DesktopImportWindowTests), methodName: nameof(WithoutADisplayTheErrorNamesTheOption), output: null))
        {
            return;
        }

        using ImportScene scene = new();
        Assert.True(SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "no such driver"));
        ArgumentException error = Assert.Throws<ArgumentException>(() => DesktopImportScreen.Run(scene.Files, ask: new(MobileStart.Import), frameLimit: 1));
        Assert.Equal(ConfiguredPaths.MissingGameRootOptionMessage, error.Message);
    }

    private static DesktopStart.Play? RunUntil(DesktopImportScreen screen, Func<DesktopImportScreen, bool> isDone)
    {
        DesktopStart.Play? play = null;
        for (int i = 0; i < 1_000 && play is null && !isDone(screen); i++)
        {
            play = screen.Run(frameLimit: 1);
        }

        return play;
    }

    private static void Cancel(DesktopImportScreen screen, ImportScene scene)
    {
        scene.Dialogs.Answer(null);
        Assert.Null(RunUntil(screen, static screen => screen.Model.IsEnabled));
        Assert.True(screen.Model.IsEnabled);
    }

    private static void Click(DesktopImportScreen screen, ImportArea from, ImportArea to)
    {
        float density = SDL_GetWindowPixelDensity(SDL_GetRenderWindow(screen.Renderer));
        foreach ((ImportArea area, bool isDown) in new[] { (from, true), (to, false) })
        {
            SDL_Event sdlEvent = default;
            sdlEvent.button.type = isDown ? SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN : SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP;
            sdlEvent.button.button = SDL_BUTTON_LEFT;
            sdlEvent.button.x = (area.X + (area.Width / 2)) * screen.Zoom / density;
            sdlEvent.button.y = (area.Y + (area.Height / 2)) * screen.Zoom / density;
            screen.Take(sdlEvent);
        }
    }

    private static (int Width, int Height) PixelSize(DesktopImportScreen screen)
    {
        int width, height;
        Assert.True(SDL_GetWindowSizeInPixels(SDL_GetRenderWindow(screen.Renderer), w: &width, h: &height));
        return (width, height);
    }

    private static void Key(DesktopImportScreen screen, SDL_Keycode key)
    {
        SDL_Event sdlEvent = default;
        sdlEvent.key.type = SDL_EventType.SDL_EVENT_KEY_DOWN;
        sdlEvent.key.key = key;
        screen.Take(sdlEvent);
    }

    // The number of colors in the picture, which AOW_LAYOUT_PICTURES saves.
    private static int ColorCount(DesktopImportScreen screen, string pictureName)
    {
        screen.Draw();
        SDL_Surface* read = SDL_RenderReadPixels(screen.Renderer, rect: null);
        SDL_Surface* surface = SDL_ConvertSurface(read, format: SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888);
        try
        {
            Assert.True(surface is not null);
            if (Environment.GetEnvironmentVariable("AOW_LAYOUT_PICTURES") is { Length: > 0 } directory)
            {
                _ = Directory.CreateDirectory(directory);
                Assert.True(SDL_SavePNG(surface, file: Path.Combine(directory, $"{pictureName}.png")));
            }

            HashSet<uint> colors = [];
            for (int y = 0; y < surface->h; y++)
            {
                colors.UnionWith(new ReadOnlySpan<uint>((byte*)surface->pixels + (y * surface->pitch), length: surface->w).ToArray());
            }

            return colors.Count;
        }
        finally
        {
            SDL_DestroySurface(surface);
            SDL_DestroySurface(read);
        }
    }
}

/// <summary>A folder with a user directory, copies of the game and answers for the dialogs.</summary>
internal sealed class ImportScene : IDisposable
{
    public ImportScene()
    {
        Root = Directory.CreateTempSubdirectory("aow-desktop-screen-").FullName;
        Files = new(User, installedGames: new(registry: null, steamFolders: []));
    }

    public string Root { get; }

    public string User => Path.Combine(Root, "OpenAoW");

    public DesktopGameFiles Files { get; }

    public StandInDialogs Dialogs { get; } = new();

    public DesktopImportModel Model(DesktopStart.Ask? ask = null) => new(Files, ask: ask ?? new(MobileStart.Import), dialogs: Dialogs);

    public string PutGame(string name)
    {
        string folder = Path.Combine(Root, name);
        foreach ((string file, byte[] body) in MobileImportTests.RequiredEntries(MobileImportTests.ReleaseFile()))
        {
            string path = Path.Combine([folder, .. file.Split('/')]);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes: body);
        }

        return folder;
    }

    public string PutZip()
    {
        string path = Path.Combine(Root, "game.zip");
        using FileStream stream = File.Create(path);
        using ZipArchive zip = new(stream, mode: ZipArchiveMode.Create);
        foreach ((string name, byte[] body) in MobileImportTests.RequiredEntries(MobileImportTests.ReleaseFile()))
        {
            using Stream entry = zip.CreateEntry($"Age of Wonders/{name}").Open();
            entry.Write(body);
        }

        return path;
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);

    /// <summary>Keeps each question and answers it when the test says so.</summary>
    internal sealed class StandInDialogs : IFileDialogs
    {
        private TaskCompletionSource<string?> _answer = new();

        /// <summary>True for each question about a folder and false for each about a file.</summary>
        public List<bool> Asked { get; } = [];

        public Task<string?> ChooseAsync(bool folder)
        {
            Asked.Add(folder);
            _answer = new();
            return _answer.Task;
        }

        public void Answer(string? path) => _answer.SetResult(path);

        public void Fail() => _answer.SetException(new InvalidOperationException("SDL: no portal"));
    }
}
