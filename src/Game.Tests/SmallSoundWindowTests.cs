using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 778. The settings of the sound on an image lower than 400 rows: the two lists of songs are shorter.</summary>
public sealed class SmallSoundWindowTests
{
    private const int FullHeight = 400;
    private const int SongCount = 12;
    private static readonly string[] s_songButtons = ["AddBtn", "RemoveBtn", "PlayBtn"];

    [InstalledFact]
    public void BothTabsFit()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, _) =>
        {
            Assert.NotNull(SmallWindowTests.Map(form));
            SoundDialog dialog = Open(form);
            CheckTabs(form, dialog);
            string[] full = WindowLayoutCheck.Layout(dialog.Window);
            foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
            {
                WindowLayoutCheck.Resize(form, width, height);
                CheckTabs(form, dialog);
            }

            WindowLayoutCheck.Resize(form, 640, 480);
            TitleSceneSizeTests.Step(form);
            Assert.Equal(full, WindowLayoutCheck.Layout(dialog.Window));
        });

    [InstalledFact]
    public void AWindowThatOpensOnASmallImageWorksByTapAlone()
        => WindowLayoutCheck.Boot(720, 360, loadSave: true, body: static (form, host) =>
        {
            host.CursorShown = false;
            Assert.NotNull(SmallWindowTests.Map(form));
            SoundDialog dialog = Open(form);
            CheckTabs(form, dialog);

            // The bar goes to the end of the list, and the full window shows more of it.
            VerticalScrollBar bar = dialog.SongScrollBar;
            for (int i = 0; i < SongCount; i++)
            {
                SmallWindowTests.Click(form, bar.AbsoluteLeft + (bar.WinWidth / 2), bar.AbsoluteTop + bar.WinHeight - 5);
            }

            ListBox songs = dialog.SongList;
            Assert.Equal(SongCount, songs.ListOffset + songs.VisibleRows);
            int smallRowCount = songs.VisibleRows;
            WindowLayoutCheck.Resize(form, 640, 480);
            TitleSceneSizeTests.Step(form);
            Assert.True(songs.VisibleRows > smallRowCount);
            Assert.Equal((SongCount, songs.ListOffset), (songs.ListOffset + songs.VisibleRows, bar.Position));

            WindowLayoutCheck.Resize(form, 720, 360);
            SmallWindowTests.Tap(form, control: Child(dialog, name: "CloseBut"));
            Assert.False(dialog.Window.Visible);
        });

    internal static SoundDialog Open(MainForm form)
    {
        SoundDialog dialog = form.UI.SoundDialog;
        dialog.SoundSetup();
        dialog.FindFiles();
        dialog.SongList.Items.Clear();
        dialog.PlayList.Items.Clear();
        for (int i = 1; i <= SongCount; i++)
        {
            _ = dialog.SongList.Items.Add($"Song {i}");
            _ = dialog.PlayList.Items.Add($"Song {i}");
        }

        dialog.Window.Visible = true;
        TitleSceneSizeTests.Step(form);
        return dialog;
    }

    private static UIComponent Child(SoundDialog dialog, string name)
        => WindowLayoutCheck.Walk(dialog.Window).Single(control => control.Name == name);

    private static void CheckTabs(MainForm form, SoundDialog dialog)
    {
        int height = Math.Min(FullHeight, val2: form.UI.General.Manager.WinHeight);
        int cut = FullHeight - height;
        // From 40 missing rows on the ornament goes away, so that the lists and the options keep their rows (issue 788).
        int lift = Math.Max(0, val2: cut - 40);
        cut -= lift;
        ShowTab(form, dialog, index: 0);
        Assert.Equal((420, height), (dialog.Window.WinWidth, dialog.Window.WinHeight));
        SmallWindowTests.Click(form, dialog.SongList.AbsoluteLeft + 40, dialog.SongList.AbsoluteTop + 25);
        SmallWindowTests.Click(form, dialog.PlayList.AbsoluteLeft + 40, dialog.PlayList.AbsoluteTop + 25);
        WindowLayoutCheck.Check(form, window: dialog.Window, pictureName: "sound-songs");
        Assert.All(s_songButtons, name => Assert.True(Child(dialog, name).Visible, userMessage: name));
        Assert.Equal((170 - lift, 180 - cut), (dialog.PlayListPanel.WinTop, dialog.PlayListPanel.WinHeight));
        Assert.Equal((6 * 17) - cut, dialog.SongList.VisibleRows * 17, tolerance: 17);

        ShowTab(form, dialog, index: 1);
        WindowLayoutCheck.Check(form, window: dialog.Window, pictureName: "sound-options");
        UIComponent options = Child(dialog, name: "SettingsPnl");
        Assert.Equal((180 - lift, 170 - cut), (options.WinTop, options.WinHeight));
        // The frame of the sound qualities keeps the row below its last box.
        Assert.Equal(100, Child(dialog, name: "SQPnl").WinHeight);
        Assert.Equal(100, Child(dialog, name: "SFXPnl").WinHeight);
        ShowTab(form, dialog, index: 0);
    }

    internal static void ShowTab(MainForm form, SoundDialog dialog, int index)
    {
        UIComponent tabs = Child(dialog, name: "SoundTab");
        SmallWindowTests.Click(form, tabs.AbsoluteLeft + (tabs.WinWidth * ((2 * index) + 1) / 4), tabs.AbsoluteTop + 10);
    }
}
