using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 814. Two fingers on a trackpad and a finger on the glass turn the pages of the books, one for each gesture.</summary>
public sealed class BookSwipeTests
{
    [InstalledFact]
    public void ASwipeTurnsOnePageOfTheSpellBook()
        => WindowLayoutCheck.Boot(1_212, 480, loadSave: true, body: static (form, host) =>
        {
            SpellBook dialog = BookSmallLayoutTests.OpenSpellBook(form);
            TitleSceneSizeTests.Step(form);
            while (dialog.NextButton.Visible)
            {
                dialog.NextBtnClick();
                FinishAnimation(form, dialog.Book);
            }

            CheckSwipes(form, host, dialog.Book, page: () => dialog.Page);

            // The title page of the book has no page beside it, and its bookmark opens it.
            dialog.InfoBtnClick();
            FinishAnimation(form, dialog.Book);
            (int x, int y) = EmptyPlace(dialog.Book);
            Scroll(form, host, x, y, strength: 0.5f, startTime: 1_000_000);
            Assert.Equal((SpellBook.BookPageKind.Information, 0), (dialog.PageKind, dialog.Page));
            Assert.False(dialog.Book.Animating);
        });

    [InstalledFact]
    public void ASwipeTurnsOnePageOfTheBriefing()
        => WindowLayoutCheck.Boot(1_212, 480, body: static (form, host) =>
        {
            WorldMap worldMap = BookSmallLayoutTests.OpenCampaignBook(form);
            // A page number of the campaign counts both pages that lie open.
            CheckSwipes(form, host, worldMap.Book, page: () => worldMap.Campaign.Page / 2);

            // The bar beside the text has a grip, so a movement there turns no page.
            VerticalScrollBar bar = worldMap.LeftPageScrollBar;
            bar.Visible = true;
            bar.CaptureInput = true;
            Assert.False(form.DragAt(bar.AbsoluteLeft + (bar.WinWidth / 2), bar.AbsoluteTop + (bar.WinHeight / 2)).TurnsPages);
        });

    // The screen between two campaign scenarios is a book of one page. Its rows have arrows of their own.
    [InstalledFact]
    public void TheBookOfTheCampaignTransferHasNoPageToTurn()
        => WindowLayoutCheck.Boot(1_212, 480, body: static (form, _) =>
        {
            CampaignTransferDialog dialog = BookSmallLayoutTests.OpenTransferScreen(form);
            (int x, int y) = EmptyPlace(dialog.Book);
            Assert.Same(dialog.Book, form.UI.General.Manager.WindowUnder(x, y));
            Assert.False(form.DragAt(x, y).TurnsPages);
        });

    // The book is open at its last page.
    private static void CheckSwipes(MainForm form, HeadlessDisplayHost host, BookWindow book, Func<int> page)
    {
        FinishAnimation(form, book);
        (int x, int y) = EmptyPlace(book);
        Assert.True(form.DragAt(x, y).TurnsPages);
        int lastPage = page();
        Assert.True(lastPage > 0);

        ulong time = 10_000;
        Trackpad(0.5f);
        Assert.False(book.Animating);
        Assert.Equal(lastPage, page());

        // Each next scroll comes while the page before it still turns.
        for (int expected = lastPage - 1; expected >= 0; expected--)
        {
            Trackpad(-0.5f);
            Assert.True(book.Animating);
            Assert.Equal(expected, page());
        }

        FinishAnimation(form, book);
        Trackpad(-0.5f);
        Assert.False(book.Animating);
        Assert.Equal(0, page());

        TouchInput touch = new(form);
        touch.Drag((x + 50, y), (x - 50, y + 4), (x - 90, y));
        FinishAnimation(form, book);
        Assert.Equal(1, page());
        touch.Drag((x - 50, y), (x + 50, y + 4));
        FinishAnimation(form, book);
        Assert.Equal(0, page());
        touch.Drag((x - 50, y), (x + 50, y + 4));
        TitleSceneSizeTests.Step(form);
        Assert.False(book.Animating);
        Assert.Equal(0, page());

        void Trackpad(float strength)
        {
            time += 1_000;
            Scroll(form, host, x, y, strength, startTime: time);
        }
    }

    // One scroll of 80 pixels in eight frames, with natural scrolling.
    private static void Scroll(MainForm form, HeadlessDisplayHost host, int x, int y, float strength, ulong startTime)
    {
        for (int i = 0; i < 16; i++)
        {
            host.Wheel(0, x, y, sink: form, sideways: strength, milliseconds: startTime + ((ulong)i * 8));
            if (i % 2 == 1)
            {
                TitleSceneSizeTests.Step(form);
            }
        }
    }

    // Above the text of both pages, in the middle between them.
    private static (int X, int Y) EmptyPlace(BookWindow book) => (book.WinLeft + (book.WinWidth / 2), book.WinTop + 30);

    private static void FinishAnimation(MainForm form, BookWindow book)
    {
        // The briefing waits two frames before its page turns.
        for (int i = 0; i < 5 && !book.Animating; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        for (int i = 0; i < 400 && book.Animating; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        Assert.False(book.Animating);
    }
}
