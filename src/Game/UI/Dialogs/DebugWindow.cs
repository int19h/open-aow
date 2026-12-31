using System.Globalization;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// The debug message window of the DWin form (AOWDialogWin.pas): the frame rate and the last 100
// debug messages of the window manager. The form lays it out beside the confirmation dialog, and
// the layout hands its components and its UI context to this type.
public sealed class DebugWindow(UIContext ui, Window window, Label frameRateLabel, Memo memo, VerticalScrollBar memoScrollBar)
{
    /// <summary>AddMessage deletes the oldest line once the memo is past this many lines.</summary>
    private const int DebugMessageLimit = 99;

    public void Show() => window.Visible = true;

    public void ShowFrameRate(int frameRate) => frameRateLabel.Text = frameRate.ToString(CultureInfo.InvariantCulture);

    // AOWDialogWin.pas:113
    public void AddMessage(string text)
    {
        _ = memo.Items.Add(text);
        // The class comment says the last 100 lines. This check keeps 99. The original does the same.
        if (memo.Items.Count > DebugMessageLimit)
        {
            memo.Items.Delete(0);
        }

        memo.Sized = false;
        memoScrollBar.Position = memoScrollBar.Max;
    }

    // AOWDialogWin.pas:67, the Close button.
    public void Close()
    {
        ui.General.PlayButtonSound(ButtonSound.Click);
        window.Visible = false;
    }
}
