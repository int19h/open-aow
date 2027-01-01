// Translated from AoWIntroScene.pas.
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

public sealed partial class IntroScene(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public UserWindow Window { get; private set; } = null!;

    // AoWIntroScene.pas:173
    public void Finish()
    {
        Window.Visible = false;
        UI.TitleScene.ShowScene(true);
    }

    // AoWIntroScene.pas:192
    public void WindowMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (shift.AllowsCommand)
        {
            Finish();
        }
    }

    // AoWIntroScene.pas:197
    public void WindowKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key.DismissesReport)
        {
            Finish();
        }
    }
}
