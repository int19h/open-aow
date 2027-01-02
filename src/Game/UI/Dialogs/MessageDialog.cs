// Translated from AoWMessageDlg.pas.
using Aow.Game.Events;

using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// completion event, retained message event
public sealed partial class MessageDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Label TitleLabel { get; private set; } = null!;
    public Panel YesNoPanel { get; private set; } = null!;
    public Panel OKPanel { get; private set; } = null!;
    public Panel OKCancelPanel { get; private set; } = null!;
    public Memo MessageMemo { get; private set; } = null!;
    public Panel YesNoCancelPanel { get; private set; } = null!;
    public Panel MemoPanel { get; private set; } = null!;
    public Panel HeaderMemoPanel { get; private set; } = null!;
    public Memo HeaderMemo { get; private set; } = null!;
    public Label HeaderLabel { get; private set; } = null!;

    /// <summary>A message shorter than this many characters gets a blank line in front.</summary>
    private const int ShortMessagePadLength = 80;

    private ExecuteDoneEvent? _done;

    /// <summary>The question this window shows. A notice has none.</summary>
    internal MessageEventLog? ShownEvent { get; private set; }

    private ExecuteDoneEvent? _heldDone;
    private MessageEventLog? _heldEvent;
    private bool _finishing;

    // A message that waited opens when the close hides the one before it. A notice with no event stays.
    internal override void ForgetWorld()
    {
        _heldEvent = null;
        _heldDone = null;
        if (ShownEvent is not null)
        {
            ShownEvent = null;
            _done = null;
            Window.Visible = false;
        }
    }

    // AoWMessageDlg.pas:68
    // Hiding the window raises this method again. The second call returns. After the current
    // event's done call, a message that arrived while a notice was up is shown
    // (deviations.md section 133).
    public void FinishDialog()
    {
        if (_finishing)
        {
            return;
        }

        if (ShownEvent is null)
        {
            if (_heldEvent is not null)
            {
                ShowHeldMessage();
            }

            return;
        }

        _finishing = true;
        try
        {
            ExecuteDoneEvent? done = _done;
            MessageEventLog log = ShownEvent;
            _done = null;
            ShownEvent = null;
            Window.Visible = false;
            done?.Invoke(log);
            if (ShownEvent is null && _heldEvent is not null)
            {
                ShowHeldMessage();
            }
        }
        finally
        {
            _finishing = false;
        }
    }

    // AoWMessageDlg.pas:83
    public void DlgHide() => FinishDialog();

    // AoWMessageDlg.pas:88
    public void YesBtnClick()
    {
        // Only a message with an event shows this button.
        if (ShownEvent!.Yes())
        {
            Window.Visible = false;
        }
    }

    // AoWMessageDlg.pas:93
    public void NoBtnClick()
    {
        // Only a message with an event shows this button.
        if (ShownEvent!.No())
        {
            Window.Visible = false;
        }
    }

    // AoWMessageDlg.pas:98
    public void OKBtnClick()
    {
        if (ShownEvent is not null)
        {
            if (!ShownEvent.Ok())
            {
                return;
            }

            Window.Visible = false;
            return;
        }

        if (_heldEvent is not null)
        {
            ShowHeldMessage();
            return;
        }

        Window.Visible = false;
    }

    // AoWMessageDlg.pas:105
    public void OKBtn2Click()
    {
        // Only a message with an event shows this button.
        if (ShownEvent!.Ok())
        {
            Window.Visible = false;
        }
    }

    // AoWMessageDlg.pas:110
    public void CancelBtnClick()
    {
        // Only a message with an event shows this button.
        if (ShownEvent!.Cancel())
        {
            Window.Visible = false;
        }
    }

    internal void ShowDemoMessage()
    {
        ResetMessageDialog(UI.MessageDialog);
        _ = UI.MessageDialog.MessageMemo.Items.Add("");
        string demoVersionMessage = UI.Engine.TranslateResourceString(GameText.DemoVersionMessageText);
        _ = UI.MessageDialog.MessageMemo.Items.Add(demoVersionMessage);
        UI.MessageDialog.OKPanel.Visible = true;
        UI.MessageDialog.Window.Visible = true;
    }

    /// <summary>Shows lines with the button OK. No event waits for it, so OK only hides the dialog.</summary>
    internal static void ShowNotice(MessageDialog dialog, params ReadOnlySpan<string> lines)
    {
        ResetMessageDialog(dialog);
        foreach (string line in lines)
        {
            _ = dialog.MessageMemo.Items.Add(line);
        }

        dialog.OKPanel.Visible = true;
        dialog.Window.Visible = true;
    }

    internal static void ResetMessageDialog(MessageDialog dialog)
    {
        dialog.YesNoPanel.Visible = false;
        dialog.YesNoCancelPanel.Visible = false;
        dialog.OKPanel.Visible = false;
        dialog.OKCancelPanel.Visible = false;
        dialog.MessageMemo.Items.Clear();
        dialog.MemoPanel.Visible = true;
        dialog.HeaderMemoPanel.Visible = false;
        string message = dialog.UI.Engine.TranslateResourceString(GameText.MessageText);
        dialog.TitleLabel.Text = message;
    }

    internal static void ShowMessageEvent(MessageDialog dialog, MessageEventLog eventLog, ExecuteDoneEvent? done)
    {
        // A notice with no event, such as the dropped-object list, stays until the player dismisses it.
        if (dialog.Window.Visible && dialog.ShownEvent is null && dialog._heldEvent is null && dialog.MessageMemo.Items.Count > 0)
        {
            dialog._heldDone = done;
            dialog._heldEvent = eventLog;
            return;
        }

        PresentMessageEvent(dialog, eventLog, done);
    }

    /// <summary>True when this dialog is showing <paramref name="log"/> or holding it behind a notice.</summary>
    internal bool Holds(MessageEventLog log) => ReferenceEquals(ShownEvent, log) || ReferenceEquals(_heldEvent, log);

    /// <summary>Answers No for a question that is waiting behind a notice, and leaves the notice up.</summary>
    internal void DeclineHeld(MessageEventLog log)
    {
        if (!ReferenceEquals(_heldEvent, log))
        {
            return;
        }

        ExecuteDoneEvent? done = _heldDone;
        _heldEvent = null;
        _heldDone = null;
        if (log.No())
        {
            done?.Invoke(log);
        }
    }

    private void ShowHeldMessage()
    {
        // Each caller tested that a message waits.
        MessageEventLog held = _heldEvent!;
        ExecuteDoneEvent? heldDone = _heldDone;
        _heldEvent = null;
        _heldDone = null;
        PresentMessageEvent(this, eventLog: held, done: heldDone);
    }

    private static void PresentMessageEvent(MessageDialog dialog, MessageEventLog eventLog, ExecuteDoneEvent? done)
    {
        EventWindows.CloseForNextLog(dialog.Window, holdsLog: () => dialog.ShownEvent is not null, finish: dialog.FinishDialog);
        ResetMessageDialog(dialog);
        dialog._done = done;
        dialog.ShownEvent = eventLog;
        MessageEventLog log = dialog.ShownEvent;
        dialog.TitleLabel.Text = log.Title;
        switch (log.Layout)
        {
            case MessageEventLogLayout.Normal:
                string text = log.Message.Text;
                dialog.MessageMemo.Items.Text = text;
                if (dialog.MessageMemo.Items.Text.Length < ShortMessagePadLength)
                {
                    dialog.MessageMemo.Items.Insert(0, value: "");
                }

                break;
            case MessageEventLogLayout.Header:
                dialog.MemoPanel.Visible = false;
                dialog.HeaderMemoPanel.Visible = true;
                dialog.HeaderLabel.Text = log.Header;
                string messageText = log.Message.Text;
                dialog.HeaderMemo.Items.Text = messageText;
                break;
            default:
                break;
        }

        switch (log.Buttons)
        {
            case MessageEventLogButtons.Ok:
                dialog.OKPanel.Visible = true;
                break;
            case MessageEventLogButtons.OkCancel:
                dialog.OKCancelPanel.Visible = true;
                break;
            case MessageEventLogButtons.YesNo:
                dialog.YesNoPanel.Visible = true;
                break;
            case MessageEventLogButtons.YesNoCancel:
                dialog.YesNoCancelPanel.Visible = true;
                break;
            default:
                break;
        }

        dialog.Window.Visible = true;
    }
}
