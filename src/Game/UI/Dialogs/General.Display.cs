using Aow.Game.Draw;
using Aow.Game.Host;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

public sealed partial class General
{
    /// <summary>
    /// True while the presses come from a finger, on an image of any size. A mouse makes it false, also one that is
    /// connected to a phone or a tablet, so it can change while a window is open.
    /// </summary>
    public static bool IsTouch => GameHost.MainFormOrNull?.Display.HostOrNull is { CursorShown: false };

    public void ManagerChangeCursor()
    {
        if (GameHost.MainFormOrNull is { } form)
        {
            form.FCursor = Math.Abs(Manager.Cursor).TruncateToInt16();
        }
    }

    public void ManagerUpdate()
    {
        Menu unit = UI.UnitBanner.BannerMenu;
        if (unit.ShowPending && !unit.Visible)
        {
            unit.WinLeft = unit.MenuLeft;
            unit.WinTop = unit.MenuTop;
            unit.Visible = true;
        }
        Menu info = UI.InfoBanner.BannerMenu;
        if (info.ShowPending && !info.Visible)
        {
            info.WinLeft = info.MenuLeft;
            info.WinTop = info.MenuTop;
            info.Visible = true;
        }
        UI.MapWindow.MainWindow.DoubleBuffered = Manager.OverlayPriority > UI.MapWindow.MainWindow.Priority;
        if (GameHost.MainFormOrNull is { FCursorChanged: true } form)
        {
            _ = Manager.AddDrawRectangle(form.FLastCursorRectangle, sender: null);
        }
    }

    public void MapProgress(string message, int progression)
    {
        ProgressDialog progress = UI.ProgressDialog;
        progress.StatusLabel.Text = message;
        progress.ProgressBar.Position = progression;
        progress.Window.SurfaceValid = false;
        Display? display = GameHost.MainFormOrNull?.Display;
        if (display?.ActiveDisplayController is { } displayController)
        {
            Manager.DrawSurface(displayController.GetSurface(1));
            _ = displayController.BlitSurface(display.SurfaceIndex);
        }
    }
}
