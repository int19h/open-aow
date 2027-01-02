using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 778. The four books on a small image: the spell book, the research book, the book of a campaign and the transfer
/// screen. The bookmarks are at the sides, and the pages keep everything that was on them.
/// </summary>
public sealed class BookSmallLayoutTests
{
    private static ReadOnlySpan<(int Width, int Height)> Images => new[] { (640, 480) }.Concat(WindowLayoutCheck.SmallImages).ToArray();

    [InstalledFact]
    public void TheSpellBookAndTheResearchBookFit()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            SpellBook dialog = OpenSpellBook(form);
            CheckPages(form, dialog, name: "spells");
            foreach (Label label in (ReadOnlySpan<Label>)[dialog.CurrentPointsLabel, dialog.SlashLabel, dialog.CastingPointsMaxLabel])
            {
                Assert.True(IsInside(label, area: dialog.InfoButton), userMessage: $"{label.Name} is beside the bookmark");
            }

            dialog.Book.Visible = false;
            dialog.ShowResearch();
            CheckPages(form, dialog, name: "research");
        });

    private static void CheckPages(MainForm form, SpellBook dialog, string name)
    {
        BookWindow book = dialog.Book;
        foreach (SpellBook.BookPageKind kind in Enum.GetValues<SpellBook.BookPageKind>())
        {
            WindowLayoutCheck.Resize(form, 640, 480);
            dialog.SetPageKind(kind);
            HashSet<string> covered = Fit(form, book, name: $"{name}-{kind}", covered: null);
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                _ = Fit(form, book, name: $"{name}-{kind}", covered: covered);
                Assert.Equal(((width / 2) - (BookWidth(width) / 2), 0, BookWidth(width), height), (book.WinLeft, book.WinTop, book.WinWidth, book.WinHeight));
                Assert.Equal((0, 40, 61, 39), Place(dialog.InfoButton));
                Assert.Equal((0, 100, 61, 39), Place(dialog.GlobalButton));
                Assert.Equal((0, 146, 61, 39), Place(dialog.UnitButton));
                Assert.Equal((0, 192, 61, 39), Place(dialog.CombatButton));
                Assert.Equal((RightBookmarkLeft(width), 40, 61, 39), Place(Child(book, name: "Cancel")));
                if (kind == SpellBook.BookPageKind.SpellList)
                {
                    Assert.False(dialog.Spell4Panel.Visible);
                    Assert.False(dialog.Spell8Panel.Visible);
                    // The last text of a page ends above the corner that turns the page.
                    int textBottom = dialog.Spell3Memo.AbsoluteTop + dialog.Spell3Memo.WinHeight;
                    Assert.True(textBottom <= dialog.PreviousButton.AbsoluteTop + 1, userMessage: $"The text ends at {textBottom}, the corner starts at {dialog.PreviousButton.AbsoluteTop}");
                }
            }
        }
    }

    /// <summary>The lowest image of the desktop has less room beside the book, so the bookmarks lie on the edges of the pages.</summary>
    [InstalledFact]
    public void TheBooksFitOnTheSmallestImage()
    {
        WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) => CheckSmallestImage(form, OpenSpellBook(form).Book, name: "smallest-spells"));
        WindowLayoutCheck.Boot(640, 480, body: static (form, _) => CheckSmallestImage(form, OpenCampaignBook(form).Book, name: "smallest-campaign"));
        WindowLayoutCheck.Boot(640, 480, body: static (form, _) => CheckSmallestImage(form, OpenTransferScreen(form).Book, name: "smallest-transfer"));
    }

    private static void CheckSmallestImage(MainForm form, BookWindow book, string name)
    {
        HashSet<string> covered = Fit(form, book, name: name, covered: null);
        WindowLayoutCheck.Resize(form, 640, 350);
        _ = Fit(form, book, name: name, covered: covered);
        Assert.Equal((1, 0, 639, 350), Place(book));
    }

    [InstalledFact]
    public void TheBookmarksAtTheSidesWork()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            SpellBook dialog = OpenSpellBook(form);
            foreach ((int width, int height) in Images)
            {
                WindowLayoutCheck.Resize(form, width, height);
                PressBookmark(form, dialog.Book, bookmark: dialog.InfoButton);
                Assert.Equal(SpellBook.BookPageKind.Information, dialog.PageKind);
                PressBookmark(form, dialog.Book, bookmark: dialog.UnitButton);
                Assert.Equal(SpellBook.BookPageKind.SpellList, dialog.PageKind);
                string header = dialog.LeftHeaderLabel.Text;
                PressBookmark(form, dialog.Book, bookmark: dialog.CombatButton);
                Assert.NotEqual(header, dialog.LeftHeaderLabel.Text);
                PressBookmark(form, dialog.Book, bookmark: dialog.GlobalButton);
                PressBookmark(form, dialog.Book, bookmark: dialog.NextButton);
                Assert.Equal(1, dialog.Page);
                PressBookmark(form, dialog.Book, bookmark: dialog.PreviousButton);
                Assert.Equal(0, dialog.Page);
            }

            PressBookmark(form, dialog.Book, bookmark: Child(dialog.Book, name: "Cancel"));
            Assert.False(dialog.Book.Visible);
        });

    [InstalledFact]
    public void ThePageThatAPlayerLeftIsFoundAtEverySize()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            SpellBook dialog = OpenSpellBook(form);
            WindowLayoutCheck.Resize(form, 734, 372);
            dialog.NextBtnClick();
            dialog.NextBtnClick();
            Assert.Equal(2, dialog.Page);
            string first = dialog.Spell1SpellLabel.Text;

            // Spell 12 is on the second page of eight.
            WindowLayoutCheck.Resize(form, 640, 480);
            Assert.Equal(1, dialog.Page);
            Assert.Contains(first, collection: ShownSpells(dialog));
            WindowLayoutCheck.Resize(form, 734, 372);
            Assert.Equal((2, first), (dialog.Page, dialog.Spell1SpellLabel.Text));

            dialog.Book.Visible = false;
            WindowLayoutCheck.Resize(form, 640, 480);
            ShowSpellBook(form);
            Assert.Equal(1, dialog.Page);
            Assert.Contains(first, collection: ShownSpells(dialog));

            // The last page of eight, then the same spell with six to a page, and the other way.
            while (dialog.NextButton.Visible)
            {
                dialog.NextBtnClick();
            }

            first = dialog.Spell1SpellLabel.Text;
            dialog.Book.Visible = false;
            WindowLayoutCheck.Resize(form, 720, 360);
            ShowSpellBook(form);
            Assert.Contains(first, collection: ShownSpells(dialog));
            while (dialog.NextButton.Visible)
            {
                dialog.NextBtnClick();
            }

            first = dialog.Spell1SpellLabel.Text;
            Assert.NotEqual("", first);
            WindowLayoutCheck.Resize(form, 640, 480);
            Assert.True(dialog.Book.Visible);
            Assert.Contains(first, collection: ShownSpells(dialog));
        });

    [InstalledFact]
    public void TheCampaignBookFits()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, displayHost) =>
        {
            WorldMap worldMap = OpenCampaignBook(form);
            HashSet<string>? covered = null;
            foreach ((int width, int height) in Images)
            {
                WindowLayoutCheck.Resize(form, width, height);
                covered = Fit(form, worldMap.Book, name: "campaign", covered: covered);
                if (height < 480)
                {
                    Assert.Equal((RightBookmarkLeft(width), 86, 61, 39), Place(worldMap.BookStartButton));
                }

                // The book of a new scenario has long texts with a bar beside them, and both bookmarks.
                worldMap.CancelButton.Visible = true;
                worldMap.LeftPageScrollBar.Visible = true;
                worldMap.RightPageScrollBar.Visible = true;
                _ = Fit(form, worldMap.Book, name: "campaign-bars", covered: covered);
                Assert.True(height == 480 || Place(worldMap.CancelButton) == (RightBookmarkLeft(width), 40, 61, 39));
                // A page keeps its 16 lines. A very low image has room for 13, and the bar shows the others.
                Assert.Equal((height < 350 ? 13 : 16) * worldMap.LeftPageMemo.ItemHeight, worldMap.LeftPageMemo.WinHeight);
                worldMap.CancelButton.Visible = false;
                worldMap.LeftPageScrollBar.Visible = false;
                worldMap.RightPageScrollBar.Visible = false;
            }
        });

    [InstalledFact]
    public void ThePagesTurnInsideTheBookAtEverySize()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            WorldMap worldMap = OpenCampaignBook(form);
            BookWindow book = worldMap.Book;
            int lastPage = worldMap.Campaign.Page;
            foreach ((int width, int height) in Images)
            {
                WindowLayoutCheck.Resize(form, width, height);
                worldMap.BackClick();
                Turn(form, book, name: "campaign-back");
                Assert.True(worldMap.Campaign.Page < lastPage);
                worldMap.NextStartClick();
                Turn(form, book, name: "campaign-next");
                Assert.Equal(lastPage, worldMap.Campaign.Page);
            }

            // The image gets another size while the page turns.
            foreach ((int width, int height) in (ReadOnlySpan<(int, int)>)[(640, 480), (734, 372), (852, 393), (640, 480)])
            {
                worldMap.BackClick();
                StartTurn(form, book);
                WindowLayoutCheck.Resize(form, width, height);
                Turn(form, book, name: "campaign-resized");
                worldMap.NextStartClick();
                StartTurn(form, book);
                WindowLayoutCheck.Resize(form, 720, 360);
                Turn(form, book, name: "campaign-resized");
                Assert.Equal(lastPage, worldMap.Campaign.Page);
            }
        });

    /// <summary>
    /// A page turn leaves nothing behind. When it has ended, the whole image is the one that the same page has when the
    /// book opens on it, also below the book and beside it.
    /// </summary>
    [InstalledFact]
    public void ATurnedPageLooksLikeAPageOpenedDirectly()
    {
        WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            SpellBook dialog = OpenSpellBook(form);
            CheckTurns(form, dialog.Book, name: "turned-spells", (dialog.NextBtnClick, "forward"), (dialog.PrevBtnClick, "back"), (dialog.InfoBtnClick, "title"), (dialog.UnitBtnClick, "unit"), (dialog.GlobalBtnClick, "global"));
        });
        WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            SpellBook dialog = OpenSpellBook(form);
            dialog.Book.Visible = false;
            dialog.ShowResearch();
            CheckTurns(form, dialog.Book, name: "turned-research", (dialog.GlobalBtnClick, "list"), (dialog.InfoBtnClick, "title"));
        });
        WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            WorldMap worldMap = OpenCampaignBook(form);
            CheckTurns(form, worldMap.Book, name: "turned-campaign", (worldMap.BackClick, "back"), (worldMap.NextStartClick, "forward"));
        });
    }

    // The turns lead back to the page that the book opened with, so each size starts with the same one.
    private static void CheckTurns(MainForm form, BookWindow book, string name, params ReadOnlySpan<(Action Start, string Name)> turns)
    {
        // The flags on the map move, so the image is compared without the map.
        form.UI.MapWindow.MainWindow.Visible = false;
        foreach ((int width, int height) in Images)
        {
            WindowLayoutCheck.Resize(form, width, height);
            HashSet<int> edges = ShadedEdges(form, book);
            // A press on the book ends a turn early, and that leaves nothing behind either.
            foreach (bool endsEarly in (ReadOnlySpan<bool>)[false, true])
            {
                foreach ((Action start, string turnName) in turns)
                {
                    start();
                    if (endsEarly)
                    {
                        StartTurn(form, book);
                        for (int i = 0; i < 5; i++)
                        {
                            TitleSceneSizeTests.Step(form);
                        }

                        Assert.True(book.Animating);
                        Press(form, book.WinLeft + 200, book.WinTop + 200);
                        Assert.False(book.Animating);
                    }
                    else
                    {
                        Turn(form, book, name: $"{name}-{turnName}-turn");
                    }

                    WindowLayoutCheck.Draw(form, pictureName: $"{name}-{turnName}-after");
                    byte[] turned = Pixels(form.Display.ActiveDisplayController!.GetSurface(1)!);
                    byte[] opened = OpenAgain(form, book, pictureName: $"{name}-{turnName}-direct");
                    HashSet<int> left = [.. DifferentPixels(turned, second: opened).Except(edges)];
                    // An animation, such as the timer of the turn, shows the same pixels again. What a turn leaves behind does not.
                    for (int i = 0; i < 600 && left.Count > 0; i++)
                    {
                        TitleSceneSizeTests.Step(form);
                        left.IntersectWith(DifferentPixels(turned, second: Pixels(form.Display.ActiveDisplayController!.GetSurface(1)!)));
                    }

                    (int X, int Y)[] different = [.. left.Select(pixel => (pixel % width, pixel / width))];
                    Assert.True(different.Length == 0, userMessage: $"{name} {turnName} {width}x{height}, early {endsEarly}: {different.Length} pixels, {string.Join(' ', values: different.Take(20))}");
                }
            }
        }
    }

    // The image is drawn anew without the book, and then the book opens on the page that it had.
    private static byte[] OpenAgain(MainForm form, BookWindow book, string pictureName)
    {
        WindowManager manager = form.UI.General.Manager;
        int shadedPriority = manager.OverlayPriority;
        book.Visible = false;
        manager.IsDrawn = false;
        TitleSceneSizeTests.Step(form);
        book.Visible = true;
        manager.OverlayPriority = shadedPriority;
        // The shade behind a dialog comes one frame after the dialog.
        TitleSceneSizeTests.Step(form);
        WindowLayoutCheck.Draw(form, pictureName);
        return Pixels(form.Display.ActiveDisplayController!.GetSurface(1)!);
    }

    // The edge of a shaded window behind the book depends on the order of drawing, also when no page turns.
    private static HashSet<int> ShadedEdges(MainForm form, BookWindow book)
    {
        byte[] first = Pixels(form.Display.ActiveDisplayController!.GetSurface(1)!);
        HashSet<int> edges = [.. DifferentPixels(first, second: OpenAgain(form, book, pictureName: "opened-again"))];
        Assert.InRange(edges.Count, low: 0, high: 200);
        return edges;
    }

    private static IEnumerable<int> DifferentPixels(byte[] first, byte[] second)
        => Enumerable.Range(0, count: first.Length / 2).Where(pixel => first[2 * pixel] != second[2 * pixel] || first[(2 * pixel) + 1] != second[(2 * pixel) + 1]);

    [InstalledFact]
    public void TheTransferScreenFits()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            CampaignTransferDialog dialog = OpenTransferScreen(form);
            HashSet<string>? covered = null;
            foreach ((int width, int height) in Images)
            {
                WindowLayoutCheck.Resize(form, width, height);
                covered = Fit(form, dialog.Book, name: "transfer", covered: covered);
                if (height < 480)
                {
                    Assert.Equal((RightBookmarkLeft(width), 40, 61, 39), Place(Child(dialog.Book, name: "Cancel")));
                    Assert.Equal((RightBookmarkLeft(width), 86, 61, 39), Place(Child(dialog.Book, name: "BookStart")));
                    // Nothing on the pages moves to or from the other controls, except on a very low image.
                    (int unitTop, int buttonTop) = height < 350 ? (219, 293) : (256, 333);
                    Assert.Equal((4, unitTop, 257, 72), Place(dialog.TransferUnitPanel));
                    Assert.Equal(buttonTop, Child(dialog.TransferPanel, name: "removeBtn").WinTop);
                }
            }
        });

    [InstalledFact]
    public void EveryBookGetsItsFullLayoutBack()
    {
        WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) => CheckRoundTrip(form, OpenSpellBook(form).Book));
        WindowLayoutCheck.Boot(640, 480, body: static (form, _) => CheckRoundTrip(form, OpenCampaignBook(form).Book));
        WindowLayoutCheck.Boot(640, 480, body: static (form, _) => CheckRoundTrip(form, OpenTransferScreen(form).Book));
    }

    private static void CheckRoundTrip(MainForm form, BookWindow book)
    {
        TitleSceneSizeTests.Step(form);
        TitleSceneSizeTests.Step(form);
        string[] layout = WindowLayoutCheck.Layout(book);
        byte[] picture = Pixels(book.BackSurface!);
        foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
        {
            WindowLayoutCheck.Resize(form, width, height);
            Assert.NotEqual(layout, WindowLayoutCheck.Layout(book));
        }

        WindowLayoutCheck.Resize(form, 640, 480);
        TitleSceneSizeTests.Step(form);
        WindowLayoutCheck.AssertSameLayout(layout, actual: WindowLayoutCheck.Layout(book));
        Assert.True(picture.AsSpan().SequenceEqual(Pixels(book.BackSurface!)), userMessage: $"{book.Name} has another picture");
    }

    [InstalledFact]
    public void AFingerHasLargerAreasOnTheTransferScreenAndTheMouseHasNot()
    {
        CheckTouchAreas(640, 480);
        CheckTouchAreas(734, 372);
    }

    private static void CheckTouchAreas(int width, int height)
        => WindowLayoutCheck.Boot(640, 480, body: (form, host) =>
        {
            CampaignTransferDialog dialog = OpenTransferScreen(form);
            WindowLayoutCheck.Resize(form, width, height);
            HorizontalScrollBar gold = dialog.GoldSlider;
            HorizontalScrollBar mana = dialog.ManaSlider;
            Button arrow = dialog.AvailableItemNextButton;
            Assert.True(arrow.Visible);
            Assert.False(dialog.AvailableItemPreviousButton.Visible);
            int right = gold.AbsoluteLeft + gold.WinWidth - 5;

            Press(form, right, gold.AbsoluteTop - 15);
            Press(form, right, mana.AbsoluteTop - 3);
            Press(form, arrow.AbsoluteLeft + arrow.WinWidth + 15, arrow.AbsoluteTop + 10);
            Assert.Equal((0, 0), (gold.Position, mana.Position));
            Assert.False(dialog.AvailableItemPreviousButton.Visible);

            host.CursorShown = false;
            Press(form, right, gold.AbsoluteTop - 15);
            int goldPosition = gold.Position;
            Assert.True(goldPosition > 0);
            // Between the two sliders the nearest one has the press.
            Press(form, right, mana.AbsoluteTop - 3);
            Assert.Equal(goldPosition, gold.Position);
            Assert.True(mana.Position > 0);

            // The slot beside the arrow keeps its own press.
            CheckBox slot = dialog.AvailableItem4CheckBox;
            Press(form, slot.AbsoluteLeft + slot.WinWidth - 2, slot.AbsoluteTop + 20);
            Assert.True(slot.Checked);
            Assert.False(dialog.AvailableItemPreviousButton.Visible);
            Press(form, arrow.AbsoluteLeft + arrow.WinWidth + 15, arrow.AbsoluteTop + 10);
            Assert.True(dialog.AvailableItemPreviousButton.Visible);

            // A finger that leaves the area before it goes up does not press the arrow.
            Button back = dialog.AvailableItemPreviousButton;
            form.MouseDown(MouseButton.Left, shift: ShiftStates.Left, back.AbsoluteLeft - 3, back.AbsoluteTop + 10);
            TitleSceneSizeTests.Step(form);
            form.MouseUp(MouseButton.Left, shift: ShiftStates.None, back.AbsoluteLeft - 40, back.AbsoluteTop + 10);
            TitleSceneSizeTests.Step(form);
            Assert.True(back.Visible);
        });

    /// <summary>The dark end of a bookmark goes to the pages, and the symbols that read in one way only stay upright.</summary>
    [Fact]
    public void ABookmarkTurnsAndItsSymbolStaysUpright()
    {
        const int background = 0x8410;
        const int dark = 0x0010;
        const int symbol = 0xFFE0;
        InterfaceImageLibrary upright = new(null);
        foreach (int index in (ReadOnlySpan<int>)[7, 10])
        {
            DataSurface surface = new(39, 61, pixelFormatId: PixelFormat.Rgb565, palette: null);
            LockedSurface locked = surface.Lock().SurfaceOrDefault;
            for (int y = 0; y < 61; y++)
            {
                for (int x = 0; x < 39; x++)
                {
                    int pixel = y == 0 ? dark : (x, y) == (21, 36) ? symbol : background;
                    locked.View().UInt16((y * locked.Pitch) + (x * 2), value: pixel);
                }
            }

            Sprite16 picture = new(null);
            Assert.True(picture.GrabImage(locked, rectangle: new Rect(0, 0, 39, 61), grabInfo: new GrabInfo { TransparentPixel = 0xF81F }));
            upright.SetImage(index, image: picture);
        }

        BookmarkPictures pictures = new(upright);
        // The symbol pixel is six rows above the middle of the symbol. It turns with the first bookmark only.
        Assert.Equal([(dark, 60, 5), (symbol, 24, 21)], Marks(pictures.Left, index: 7));
        Assert.Equal([(dark, 60, 5), (symbol, 18, 15)], Marks(pictures.Left, index: 10));
        Assert.Equal([(dark, 0, 5), (symbol, 36, 17)], Marks(pictures.Right, index: 7));
        Assert.Equal([(dark, 0, 5), (symbol, 42, 11)], Marks(pictures.Right, index: 10));

        // One pixel of the dark end, and every pixel of the symbol.
        static (int Pixel, int X, int Y)[] Marks(InterfaceImageLibrary library, int index)
        {
            DataSurface surface = new(61, 39, pixelFormatId: PixelFormat.Rgb565, palette: null);
            LockedSurface locked = surface.Lock().SurfaceOrDefault;
            LibraryImage picture = ImageDraw.Required(library, index: index);
            Assert.Equal((61, 39), (picture.Width, picture.Height));
            picture.Show(0, 0, lockedSurface: locked);
            return [.. from y in Enumerable.Range(0, count: 39)
                       from x in Enumerable.Range(0, count: 61)
                       let pixel = locked.View().UInt16((y * locked.Pitch) + (x * 2))
                       where pixel == symbol || (pixel == dark && y == 5)
                       orderby pixel
                       select ((int)pixel, x, y)];
        }
    }

    // Draws the book and returns the controls that lie under another one. The full layout has some of them, such as the
    // texts of a spell under its button. A small image adds none.
    private static HashSet<string> Fit(MainForm form, BookWindow book, string name, HashSet<string>? covered)
    {
        WindowLayoutCheck.Draw(form, pictureName: name);
        IReadOnlyList<string> faults = WindowLayoutCheck.Faults(form, window: book);
        string[] news = [.. faults.Where(fault => fault.Contains(" is outside ", comparisonType: StringComparison.Ordinal) || covered?.Contains(Control(fault)) == false)];
        Assert.True(news.Length == 0, userMessage: string.Join('\n', values: news));
        return covered ?? [.. faults.Select(Control)];

        static string Control(string fault) => fault[..fault.IndexOf(" at ", comparisonType: StringComparison.Ordinal)];
    }

    // The book has up to 34 columns for the bookmarks at each side.
    private static int BookWidth(int imageWidth) => 599 + (2 * Math.Min(34, val2: (imageWidth - 599) / 2));

    private static int RightBookmarkLeft(int imageWidth) => BookWidth(imageWidth) - 61;

    private static (int Left, int Top, int Width, int Height) Place(UIComponent control) => (control.WinLeft, control.WinTop, control.WinWidth, control.WinHeight);

    private static UIComponent Child(BaseWindow window, string name) => window.Children.Single(child => string.Equals(child.Name, name, comparisonType: StringComparison.OrdinalIgnoreCase));

    private static bool IsInside(UIComponent control, UIComponent area)
        => control.WinLeft >= area.WinLeft && control.WinTop >= area.WinTop
            && control.WinLeft + control.WinWidth <= area.WinLeft + area.WinWidth && control.WinTop + control.WinHeight <= area.WinTop + area.WinHeight;

    private static IEnumerable<string> ShownSpells(SpellBook dialog)
        => new[]
        {
            (dialog.Spell1Panel, dialog.Spell1SpellLabel), (dialog.Spell2Panel, dialog.Spell2SpellLabel), (dialog.Spell3Panel, dialog.Spell3SpellLabel), (dialog.Spell4Panel, dialog.Spell4SpellLabel),
            (dialog.Spell5Panel, dialog.Spell5SpellLabel), (dialog.Spell6Panel, dialog.Spell6SpellLabel), (dialog.Spell7Panel, dialog.Spell7SpellLabel), (dialog.Spell8Panel, dialog.Spell8SpellLabel),
        }.Where(entry => entry.Item1.Visible).Select(entry => entry.Item2.Text);

    private static void Press(MainForm form, int x, int y)
    {
        form.MouseDown(MouseButton.Left, shift: ShiftStates.Left, x, y);
        TitleSceneSizeTests.Step(form);
        form.MouseUp(MouseButton.Left, shift: ShiftStates.None, x, y);
        TitleSceneSizeTests.Step(form);
    }

    private static void PressBookmark(MainForm form, BookWindow book, UIComponent bookmark)
    {
        Press(form, bookmark.AbsoluteLeft + (bookmark.WinWidth / 2), bookmark.AbsoluteTop + (bookmark.WinHeight / 2));
        for (int i = 0; i < 400 && book.Animating; i++)
        {
            TitleSceneSizeTests.Step(form);
        }
    }

    // The buttons of the campaign book only ask for the turn. The next update starts it.
    private static void StartTurn(MainForm form, BookWindow book)
    {
        for (int i = 0; i < 10 && !book.Animating; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        Assert.True(book.Animating);
    }

    // Follows a turn to its end. No picture shows the color that marks the outside of the book.
    private static void Turn(MainForm form, BookWindow book, string name)
    {
        StartTurn(form, book);
        for (int i = 0; i < 400 && book.Animating; i++)
        {
            TitleSceneSizeTests.Step(form);
            if (i == 10)
            {
                WindowLayoutCheck.Draw(form, pictureName: name);
            }

            Assert.Equal(0, MaskPixels(form, book));
        }

        Assert.False(book.Animating);
    }

    private static int MaskPixels(MainForm form, BookWindow book)
    {
        Surface surface = form.Display.ActiveDisplayController!.GetSurface(1)!;
        LockedSurface locked = surface.Lock().SurfaceOrDefault;
        int mask = PixelFormats.Color2PixelInfo(book.MaskColor, pixelFormatId: locked.PixelFormatId, palette: null);
        int count = 0;
        for (int y = book.WinTop; y < Math.Min(locked.Height, book.WinTop + book.WinHeight); y++)
        {
            for (int x = Math.Max(0, book.WinLeft); x < Math.Min(locked.Width, book.WinLeft + book.WinWidth); x++)
            {
                count += locked.View().UInt16((y * locked.Pitch) + (x * 2)) == mask ? 1 : 0;
            }
        }

        _ = surface.Unlock();
        return count;
    }

    private static byte[] Pixels(Surface surface)
    {
        LockedSurface locked = surface.Lock().SurfaceOrDefault;
        // A row can have bytes behind its last pixel.
        byte[] pixels = [.. Enumerable.Range(0, count: locked.Height).SelectMany(y => locked.Data.AsSpan(locked.DataIndex + (y * locked.Pitch), length: locked.Width * 2).ToArray())];
        _ = surface.Unlock();
        return pixels;
    }

    internal static SpellBook OpenSpellBook(MainForm form)
    {
        for (int i = 0; i < 60 && form.UI.Engine.StrategicMapOrNull is null; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        form.UI.NewTurnDialog.Window.Visible = false;
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[map.SeatedPlayer];
        foreach (Spell spell in form.UI.Engine.GamePack.SpellControl.RegisteredSpells.OfType<Spell>())
        {
            player.MagicControl.Spells.Add(spell.SpellId);
        }

        ShowSpellBook(form);
        Assert.True(form.UI.SpellBook.Book.Visible);
        return form.UI.SpellBook;
    }

    private static void ShowSpellBook(MainForm form)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[map.SeatedPlayer];
        AbilityActivation activation = new(null) { Holder = form.UI.Engine, Unit = player.Leader, AbilityId = AbilityId.SpellCasting };
        form.UI.SpellBook.ShowCasting(activation);
    }

    internal static WorldMap OpenCampaignBook(MainForm form)
    {
        TitleSceneSizeTests.Step(form);
        form.UI.TitleScene.HideScene();
        WorldMap worldMap = form.UI.WorldMap;
        Assert.Null(form.UI.Engine.LoadCampaign(Path.Combine(InstalledSave.Root, "Scenario", "Campaign", "Keepers.CAM")));
        WorldMapCampaign campaign = worldMap.Campaign;
        // A briefing with more than one spread has a page to turn.
        campaign.CurrentScenarioId = Enumerable.Range(0, campaign.Scenarios.Count)
            .First(id => campaign.Scenarios.GetScenario<WorldMapCampaignScenario>(id) is { } scenario && scenario.IntroPages[2].Text.Count > 0);
        worldMap.ShowCampaignHistory();
        Assert.True(worldMap.Campaign.Page > 0);
        return worldMap;
    }

    internal static CampaignTransferDialog OpenTransferScreen(MainForm form)
    {
        WorldMap worldMap = OpenCampaignBook(form);
        worldMap.Book.Visible = false;
        CampaignTransferSettings settings = worldMap.Campaign.TransferSettings;
        foreach (string name in (ReadOnlySpan<string>)[nameof(CampaignTransferSettings.TransferPointsMax), nameof(CampaignTransferSettings.TransferGoldMax), nameof(CampaignTransferSettings.TransferManaMax)])
        {
            typeof(CampaignTransferSettings).GetProperty(name)!.SetValue(obj: settings, value: 1_000);
        }

        // More items than slots, so the row has arrows.
        for (int i = 0; i < 6; i++)
        {
            new Item(null) { Holder = form.UI.Engine }.SetOwner(settings.Items);
        }

        CampaignTransferDialog dialog = form.UI.CampaignTransferDialog;
        settings.ClearSelection();
        dialog.ResetSelection();
        dialog.GoldSlider.Max = settings.TransferGoldMax;
        dialog.ManaSlider.Max = settings.TransferManaMax;
        dialog.UpdateControls();
        dialog.Book.Visible = true;
        TitleSceneSizeTests.Step(form);
        return dialog;
    }
}
