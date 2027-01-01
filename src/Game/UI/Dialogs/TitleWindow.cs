// Translated from AOWTitleWindow.pas.
using Aow.Game.Audio;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// splash timer, splash stage
public sealed partial class TitleWindow(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window MainWindow { get; private set; } = null!;
    public Panel TitlePanel { get; private set; } = null!;
    public Panel SplashPanel { get; private set; } = null!;
    public InterfaceImageLibrary DemoImages { get; private set; } = null!;

    private int _splashTimer;

    // AOWTitleWindow.pas:66
    public void HideSplash()
    {
        DemoImages.ReleaseDiscardableImageData();
        SplashPanel.Visible = false;
        MainWindow.Visible = false;
    }

    /// <summary>The demo shows its splash pictures this many updates.</summary>
    private const int SplashFrames = 450;
    private const int ExitSplashFrames = 300;

    // AOWTitleWindow.pas:73
    public void InitializeSplash()
    {
        UI.VideoDialog.SetSceneSize(WindowManager.FullImageWidth, height: WindowManager.FullImageHeight);
        VideoDialog.SetVideoMode(UI.VideoDialog, fullScreen: VideoDialog.ScreenMode.Title);
        UI.VideoDialog.ApplyMode();
        MainWindow.Visible = true;
        TitlePanel.Visible = false;
        SplashPanel.ImageLibraryTexture = DemoImages;
        SplashPanel.ImageLibraryIndexTexture = 0;
        SplashPanel.Visible = true;
        _splashTimer = SplashFrames;
    }

    // AOWTitleWindow.pas:97
    public void ShowExitSplash()
    {
        InitializeSplash();
        SplashPanel.ImageLibraryIndexTexture = 2;
        _splashTimer = ExitSplashFrames;
    }

    // AOWTitleWindow.pas:105
    public void NextSplash()
        /* TODO: Implement Forms.Close in the platform or editor service. */
        => throw new NotImplementedException();

    // AOWTitleWindow.pas:87
    public void ShowSplash()
    {
        InitializeSplash();
        AudioHost.SongPlayer.Songs.Clear();
        _ = AudioHost.SongPlayer.Songs.Add("SONGS\\TITLE.IT");
        _ = AudioHost.SongPlayer.Play(0);
        SplashPanel.ImageLibraryIndexTexture = 0;
        _splashTimer = SplashFrames;
    }

    // AOWTitleWindow.pas:42
    public void TitleWinDrawSurface(Surface? surface, int x, int y)
    {
        if (UI.FactionSelectionWindow.FactionPanel.Visible && UI.FactionSelectionWindow.Fade >= 0)
        {
            // The window passes the display's surface.
            LockedSurface lockedSurface = surface!.Lock().SurfaceOrDefault;
            if (UI.FactionSelectionWindow.FadeDirection == 0)
            {
                ImageDraw.Required(UI.Graphics.FactionWindow, index: UI.FactionSelectionWindow.FadeImage).ShowBlended(UI.FactionSelectionWindow.PictureLeft, UI.FactionSelectionWindow.FactionPanel.AbsoluteTop, lockedSurface, table: GraphicsState.AlphaBlendTable.LookupTables[Percent.Whole - UI.FactionSelectionWindow.Fade]);
            }
            else
            {
                ImageDraw.Required(UI.Graphics.FactionWindow, index: UI.FactionSelectionWindow.FadeImage).ShowBlended(UI.FactionSelectionWindow.PictureLeft, UI.FactionSelectionWindow.FactionPanel.AbsoluteTop, lockedSurface, table: GraphicsState.AlphaBlendTable.LookupTables[UI.FactionSelectionWindow.Fade]);
            }

            _ = surface.Unlock();
        }
    }

    // AOWTitleWindow.pas:61
    public void TitlePnlDrawBack(LockedSurface lockedSurface) => ImageDraw.Required(UI.Graphics.FactionWindow, index: 0).Show(UI.FactionSelectionWindow.PictureLeft, UI.FactionSelectionWindow.FactionPanel.AbsoluteTop, lockedSurface);

    // AOWTitleWindow.pas:115
    public void SplashPnlUpdate()
    {
        _splashTimer -= 1;
        if (_splashTimer == 0)
        {
            NextSplash();
        }
    }

    // AOWTitleWindow.pas:121
    public void SplashPnlKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Escape)
        {
            HideSplash();
            UI.TitleScene.ShowScene(false);
        }
        else
        {
            if (!shift.Contains(ShiftStates.Alt))
            {
                NextSplash();
            }
        }
    }

    // AOWTitleWindow.pas:131
    public void SplashPnlMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (shift.AllowsCommand)
        {
            NextSplash();
        }
    }
}
