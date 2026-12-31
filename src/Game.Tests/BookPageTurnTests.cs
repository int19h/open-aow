using Aow.Game.Draw;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Grids;
using Aow.Game.UI.Windows;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 774. A book turns its page on an image that cuts the book off. The page that turns ends
/// where the window ends. The headless host reports no draw fault, so a fault fails the test.
/// </summary>
public sealed class BookPageTurnTests
{
    private const int PageWidth = 271;
    private const int PageHeight = 368;
    private const int Left = 30;
    private const int Top = 14;
    private const int BookWidth = 599;

    /// <summary>The original size, 720 by 360, the size of each device preset, and one image that is
    /// also narrower than the book.</summary>
    private static IEnumerable<(int Width, int Height)> ImageSizes => new[] { (640, 480), (720, 360), (320, 200) }
        .Concat(TargetDevice.All.Select(static device => (device.MinimumWidth, device.MinimumHeight)))
        .Distinct();

    [InstalledFact]
    public void TheSpellBookTurnsBothWays()
    {
        foreach ((int width, int height) in ImageSizes)
        {
            TurnSpellBook(width, height);
        }
    }

    private static void TurnSpellBook(int width, int height)
        => Boot(width, height, loadSave: true, body: static form =>
        {
            for (int i = 0; i < 60 && form.UI.Engine.StrategicMapOrNull is null; i++)
            {
                TitleSceneSizeTests.Step(form);
            }

            form.UI.NewTurnDialog.Window.Visible = false;
            form.UI.SpellBook.ShowResearch();
            BookWindow book = form.UI.SpellBook.Book;
            TitleSceneSizeTests.Step(form);
            TitleSceneSizeTests.Step(form);
            book.StartAnimation(PageTurnMode.Left);
            FinishTurn(form, book);
            book.StartAnimation(PageTurnMode.Right);
            FinishTurn(form, book);
        });

    [InstalledFact]
    public void TheBriefingBookOfTheWorldMapTurnsBothWays()
    {
        foreach ((int width, int height) in ImageSizes)
        {
            TurnBriefingBook(width, height);
        }
    }

    private static void TurnBriefingBook(int width, int height)
        => Boot(width, height, loadSave: false, body: static form =>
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
            int lastPage = worldMap.Campaign.Page;
            Assert.True(lastPage > 0);
            TitleSceneSizeTests.Step(form);
            TitleSceneSizeTests.Step(form);
            worldMap.BackClick();
            FinishTurn(form, worldMap.Book);
            Assert.True(worldMap.Campaign.Page < lastPage);
            worldMap.NextStartClick();
            FinishTurn(form, worldMap.Book);
            Assert.Equal(lastPage, worldMap.Campaign.Page);
        });

    /// <summary>The turn draws the same picture from sources that end below the page, whatever lies
    /// there, and the size can change while the page turns.</summary>
    [Theory]
    [InlineData(PageTurnMode.Left)]
    [InlineData(PageTurnMode.Right)]
    [InlineData(PageTurnMode.Open)]
    [InlineData(PageTurnMode.Close)]
    public void ATurnReadsOnlyWhatTheSourcesHold(PageTurnMode mode)
    {
        foreach ((int width, int height) in new[] { (BookWidth, 382), (BookWidth, 372), (BookWidth, 360), (320, 200), (Left, 40), (BookWidth, Top), (BookWidth, 5) })
        {
            PageTurnControl turn = NewTurn(mode);
            Surface tallOldPage = Page(BookWidth, 465, firstPixel: 1);
            Surface tallNewPage = Page(BookWidth, 465, firstPixel: 7);
            Surface oldPage = Page(width, height, firstPixel: 1);
            Surface newPage = Page(width, height, firstPixel: 7);
            Surface image = Page(734, 480, firstPixel: 0);
            bool isTall = true;
            int count = 0;
            do
            {
                Render(turn, image, oldPage: isTall ? tallOldPage : oldPage, newPage: isTall ? tallNewPage : newPage);
                isTall = false;
                count++;
            }
            while (turn.UpdateScene() && count < 400);
            Assert.InRange(count, 2, 399);
        }
    }

    /// <summary>A page that the window cuts off turns as a page of that height, so its curl has a lower edge.</summary>
    [Theory]
    [InlineData(PageTurnMode.Left)]
    [InlineData(PageTurnMode.Right)]
    public void ACutPageTurnsAsAPageOfItsHeight(PageTurnMode mode)
    {
        const int height = 358;
        PageTurnControl cutTurn = NewTurn(mode);
        PageTurnControl shortTurn = NewTurn(mode);
        shortTurn.SetPageDimensions(PageWidth, height);
        Surface oldPage = Page(BookWidth, Top + height, firstPixel: 1);
        Surface newPage = Page(BookWidth, Top + height, firstPixel: 7);
        DataSurface cutImage = Page(734, 480, firstPixel: 0);
        DataSurface shortImage = Page(734, 480, firstPixel: 0);
        bool isTurning = true;
        while (isTurning)
        {
            Render(cutTurn, image: cutImage, oldPage, newPage);
            Render(shortTurn, image: shortImage, oldPage, newPage);
            Assert.Equal(shortImage.Data, cutImage.Data);
            isTurning = cutTurn.UpdateScene();
            _ = shortTurn.UpdateScene();
        }
    }

    private static PageTurnControl NewTurn(PageTurnMode mode)
    {
        PageTurnControl turn = new();
        turn.SetPageDimensions(PageWidth, PageHeight);
        turn.Speed = 15;
        turn.Start(mode);
        return turn;
    }

    private static void Render(PageTurnControl turn, Surface image, Surface oldPage, Surface newPage)
        => _ = turn.RenderScene(Left + 67, Top, destination: image.Lock().Surface,
            firstSourceX: Left, firstSourceY: Top, firstSource: oldPage.Lock().Surface,
            secondSourceX: Left, secondSourceY: Top, secondSource: newPage.Lock().Surface);

    // Each pixel has its own value near it, so a row or a column that is off by one shows.
    private static DataSurface Page(int width, int height, int firstPixel)
    {
        DataSurface surface = new(width, height, pixelFormatId: PixelFormat.Rgb555, palette: null);
        for (int i = 0; firstPixel != 0 && i < surface.Data!.Length; i++)
        {
            surface.Data[i] = ((i * 31) + (i / surface.Pitch * 17) + firstPixel).TruncateToByte();
        }

        return surface;
    }

    private static void FinishTurn(MainForm form, BookWindow book)
    {
        Assert.True(book.Visible);
        for (int i = 0; i < 4 && !book.Animating; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        Assert.True(book.Animating);
        int stepsCount = 0;
        for (; book.Animating && stepsCount < 400; stepsCount++)
        {
            TitleSceneSizeTests.Step(form);
        }

        // The page takes many frames, and a fault does not cut the turn short.
        Assert.InRange(stepsCount, 20, 399);
        TitleSceneSizeTests.Step(form);
    }

    private static void Boot(int width, int height, bool loadSave, Action<MainForm> body)
        => TitleSceneSizeTests.Boot(fullscreen: false, allowSwitches: false, displayWidth: 640, displayHeight: 480, desktopWidth: 1_920, desktopHeight: 1_080, windowWidth: width, windowHeight: height,
            body: (form, _) => body(form),
            loadSave: loadSave,
            minimumImage: (width, height));
}
