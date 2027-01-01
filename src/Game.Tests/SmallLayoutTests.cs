using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 778. The rules that every window shares on an image lower than 480 rows.</summary>
public sealed class SmallLayoutTests
{
    private const int TaskBarHeight = 48;

    [InstalledFact]
    public void AModalWindowCoversTheBottomBarAndTheOthersDoNot()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            const int fullHeight = 343;
            Window window = OpenTurnStart(form);
            Assert.Equal((fullHeight, ((480 - TaskBarHeight) / 2) - (fullHeight / 2)), (window.WinHeight, window.WinTop));
            WindowLayoutCheck.Check(form, window: window, pictureName: "turn-start");
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                // The winged frame ends above the lower edge of the window. A very low image shows none of the rows below it.
                int emptyRowCount = height < fullHeight ? UIGraphics.WingedFrameEmptyRows : 0;
                Assert.Equal((fullHeight, (height + emptyRowCount - fullHeight + 1) / 2), (window.WinHeight, window.WinTop));
                WindowLayoutCheck.Check(form, window: window, pictureName: "turn-start");
            }

            window.Visible = false;
            Window realm = form.UI.RealmWindow.Window;
            realm.Visible = true;
            TitleSceneSizeTests.Step(form);
            Assert.False(realm.Modal);
            Assert.True(realm.WinTop + realm.WinHeight <= form.UI.General.Manager.WinHeight - TaskBarHeight);
        });

    [InstalledFact]
    public void TheSecondLayoutComesAndGoesWithTheSizeOfTheImage()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            Window window = OpenTurnStart(form);
            NewTurnDialog dialog = form.UI.NewTurnDialog;
            Label label = dialog.TurnLabel;
            string[] full = WindowLayoutCheck.Layout(window);
            int fullLeft = label.WinLeft;
            int switchCount = 0;
            window.LayoutSwitched += (_, _) => switchCount++;
            window.SmallLayout = () =>
            {
                window.WinWidth -= 20;
                window.WinHeight = 400;
                label.Alignment.AlignWidth = AlignWidth.Left;
                label.Alignment.LeftOffset = form.UI.General.Manager.WinHeight - 350;
                dialog.LeftShield.Visible = false;
            };

            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                Assert.True(window.Visible);
                Assert.Equal((460, Math.Min(400, val2: height)), (window.WinWidth, window.WinHeight));
                Assert.Equal(height - 350, label.WinLeft);
                Assert.False(dialog.LeftShield.Visible);
            }

            int smallImageCount = WindowLayoutCheck.SmallImages.Length;
            Assert.Equal(smallImageCount, switchCount);
            WindowLayoutCheck.Resize(form, 640, 480);
            Assert.Equal(smallImageCount + 1, switchCount);
            Assert.Equal(fullLeft, label.WinLeft);
            WindowLayoutCheck.AssertSameLayout(full, actual: WindowLayoutCheck.Layout(window));

            // A value that the game sets on the small image stays.
            WindowLayoutCheck.Resize(form, 734, 372);
            window.WinHeight = 300;
            WindowLayoutCheck.Resize(form, 640, 480);
            Assert.Equal((480, 300), (window.WinWidth, window.WinHeight));
        });

    [InstalledFact]
    public void AWindowAndAPageThatASmallImageShortensGetTheirHeightBack()
        => WindowLayoutCheck.Boot(640, 480, body: static (form, _) =>
        {
            TitleSceneSizeTests.Step(form);
            form.UI.MultiWindow.Execute("");
            for (int i = 0; i < 60; i++)
            {
                TitleSceneSizeTests.Step(form);
            }

            Panel page = form.UI.MultiWindow.MultiPanel;
            // The minimum height of a page is 480. Without it the page gets the height of the image.
            Assert.Equal(480, page.MinHeight);
            page.SmallLayout = () => page.MinHeight = 0;
            Window sound = form.UI.SoundDialog.Window;
            sound.Visible = true;
            TitleSceneSizeTests.Step(form);
            string[] full = [.. WindowLayoutCheck.Layout(page), .. WindowLayoutCheck.Layout(sound)];
            Assert.Equal((480, 400), (page.WinHeight, sound.WinHeight));

            WindowLayoutCheck.Resize(form, 734, 372);
            Assert.Equal((372, 372), (page.WinHeight, sound.WinHeight));

            WindowLayoutCheck.Resize(form, 640, 480);
            string[] again = [.. WindowLayoutCheck.Layout(page), .. WindowLayoutCheck.Layout(sound)];
            WindowLayoutCheck.AssertSameLayout(full, actual: again);
            Assert.Equal(480, page.MinHeight);
        });

    [Fact]
    public void AWindowThatIsSetUpKeepsItsDrawingAtItsFirstImage()
    {
        using WindowManager manager = new(null);
        Assert.False(manager.IsSmallImage);
        using Window window = new(null);
        window.SetOwner(manager);
        (manager.WinWidth, manager.WinHeight) = (734, 372);
        (window.WinWidth, window.WinHeight) = (100, 50);
        window.Valid = window.Sized = window.Aligned = window.IsDrawn = true;
        int switchCount = 0;
        window.LayoutSwitched += (_, _) => switchCount++;

        window.Setup();
        Assert.True(window.IsDrawn);
        Assert.Equal(1, switchCount);

        window.Setup();
        Assert.Equal(1, switchCount);

        manager.WinHeight = 360;
        window.Sized = window.Aligned = window.IsDrawn = true;
        window.Setup();
        Assert.False(window.IsDrawn);
        Assert.Equal(2, switchCount);
    }

    /// <summary>Issue 788. The smallest height is for a whole window. One that lost its lower rows is as high as it was told.</summary>
    [Fact]
    public void ACutWindowIsLowerThanItsSmallestHeight()
    {
        using WindowManager manager = new(null);
        using Window window = new(null);
        window.SetOwner(manager);
        window.MinHeight = 170;
        foreach (int openHeight in (ReadOnlySpan<int>)[300, 187, 171, 170, 169, 100])
        {
            SetUp(height: 17, cutRows: openHeight - 17);
            Assert.Equal(17, window.WinHeight);
            SetUp(height: openHeight, cutRows: 0);
            Assert.Equal(Math.Max(170, val2: openHeight), window.WinHeight);
        }

        void SetUp(int height, int cutRows)
        {
            window.CutRows = cutRows;
            window.WinHeight = height;
            window.Sized = false;
            window.Setup();
        }
    }

    [InstalledFact]
    public void ThePressesComeFromAFingerWhileTheHostShowsNoCursor()
        => WindowLayoutCheck.Boot(640, 480, body: static (_, displayHost) =>
        {
            Assert.False(General.IsTouch);
            displayHost.CursorShown = false;
            Assert.True(General.IsTouch);
        });

    [InstalledFact]
    public void TheCheckNamesAControlThatIsOutsideAndOneThatIsCovered()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            Window window = OpenTurnStart(form);
            Image left = form.UI.NewTurnDialog.LeftShield;
            Image right = form.UI.NewTurnDialog.RightShield;
            left.CaptureInput = right.CaptureInput = true;
            left.Alignment.AlignWidth = AlignWidth.None;
            Assert.Empty(WindowLayoutCheck.Faults(form, window));

            left.WinLeft = right.WinLeft;
            Assert.Contains("is covered by", Assert.Single(WindowLayoutCheck.Faults(form, window)), comparisonType: StringComparison.Ordinal);

            left.WinLeft = 1 - left.WinWidth;
            Assert.Contains("is outside", Assert.Single(WindowLayoutCheck.Faults(form, window)), comparisonType: StringComparison.Ordinal);
        });

    private static Window OpenTurnStart(MainForm form)
    {
        for (int i = 0; i < 60 && form.UI.Engine.StrategicMapOrNull is null; i++)
        {
            TitleSceneSizeTests.Step(form);
        }

        Window window = form.UI.NewTurnDialog.Window;
        window.Visible = true;
        TitleSceneSizeTests.Step(form);
        return window;
    }
}
