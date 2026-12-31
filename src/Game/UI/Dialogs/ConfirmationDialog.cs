using System.Diagnostics.CodeAnalysis;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// The DWin form (AOWDialogWin.pas): a Yes/No confirmation and the debug message window. The
// confirmation runs the caller's callback on Yes and knows nothing of what it confirms. The debug
// window is its own DebugWindow over the form's components.
public sealed partial class ConfirmationDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Label TitleLabel { get; private set; } = null!;
    public Label MessageLabel { get; private set; } = null!;
    public Panel OKPanel { get; private set; } = null!;
    public Panel YesNoPanel { get; private set; } = null!;

    // The original stored an action code that yesBtnClick switched on.
    private Action? _onConfirmed;

    public bool SkipCombatChoice { get; }

    public DebugWindow Debug { get; private set; } = null!;

    // AOWDialogWin.pas:121
    public void Confirm(string title, string text, Action onConfirmed)
    {
        _onConfirmed = onConfirmed;
        TitleLabel.Text = title;
        MessageLabel.Text = text;
        YesNoPanel.Visible = true;
        OKPanel.Visible = false;
        Window.Visible = true;
    }

    // AOWDialogWin.pas:60
    public void DButtonClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Window.Visible = false;
    }

    // AOWDialogWin.pas:67
    public void DebugDOkBtnClick() => Debug.Close();

    // AOWDialogWin.pas:73
    public void yesBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _onConfirmed?.Invoke();
        Window.Visible = false;
    }

    // AOWDialogWin.pas:104
    [SuppressMessage("Style", "IDE0010:Populate switch", Justification = "A key this method does not read does nothing.")]
    public void DialogKeyDown(in VirtualKey key, ShiftStates shift)
    {
        switch (key)
        {
            case VirtualKey.Escape:
                DButtonClick();
                break;
            case VirtualKey.Enter:
                if (YesNoPanel.Visible)
                {
                    yesBtnClick();
                }
                else
                {
                    DButtonClick();
                }

                break;
            default:
                break;
        }
    }
}
