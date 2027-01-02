// Translated from AoWSendEmailGameDlg.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Rtl;

using static Aow.Rtl.DelphiStrings;

namespace Aow.Game.UI.Dialogs;

// callback, send event
public sealed partial class SendEmailGameDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Edit EmailAddressEdit { get; private set; } = null!;
    public CheckBox ManualCheckBox { get; private set; } = null!;
    public CheckBox AutomatedCheckBox { get; private set; } = null!;
    public Label RecipientNameLabel { get; private set; } = null!;

    private ExecuteDoneEvent? _done;

    // The log that the open window shows. ShowSendDialog sets it and the hide clears it.
    [AllowNull]
    private SendEmailGameEventLog SendEvent { get; set; }

    private SendEmailGameEventLog? SendEventOrNull => SendEvent;

    // AoWSendEmailGameDlg.pas:63
    public void FinishDialog()
    {
        Window.Visible = false;
        ExecuteDoneEvent? done = _done;
        EventLog? eventLog = SendEventOrNull;
        _done = null;
        SendEvent = null;
        // The dialog stores the callback and its event together.
        done?.Invoke(eventLog!);
    }

    // AoWSendEmailGameDlg.pas:77
    public void ShowSendDialog(SendEmailGameEventLog eventLog, ExecuteDoneEvent? done)
    {
        EventWindows.CloseForNextLog(Window, holdsLog: () => SendEventOrNull is not null, finish: FinishDialog);
        _done = done;
        SendEvent = eventLog;
        SendEmailGameEventLog sendEmailGameEventLog = SendEvent;
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        Player? player = strategicMap.Players[SendEvent.SendPlayer];
        EmailAddressEdit.Text = player.PbemSettings.EmailGame.EmailAddress;
        // { Original reuses the resource-string temporary for the formatted text. }
        string playerName = strategicMap.Players[SendEvent.SendPlayer].GetNameWithRace();
        string recipientText = AbilityRules.Format(UI.Engine.TranslateResourceString(s_nextPlayerFormat), arguments: [playerName]);
        RecipientNameLabel.Text = recipientText;
        if (sendEmailGameEventLog.Mode == SendEmailGameMode.None)
        {
            string smtpServer = UI.Engine.Registry.ReadSmtpServer();
            AutomatedCheckBox.Checked = !IsEmpty(smtpServer);
            string manualSmtpServer = UI.Engine.Registry.ReadSmtpServer();
            ManualCheckBox.Checked = IsEmpty(manualSmtpServer);
        }
        else
        {
            AutomatedCheckBox.Checked = sendEmailGameEventLog.Mode == SendEmailGameMode.Automated;
            ManualCheckBox.Checked = sendEmailGameEventLog.Mode == SendEmailGameMode.Manual;
        }

        Window.Visible = true;
    }

    // AoWSendEmailGameDlg.pas:102
    public void DlgHide() => FinishDialog();

    // AoWSendEmailGameDlg.pas:107
    public void OKBtnClick()
    {
        if (AutomatedCheckBox.Checked)
        {
            SendEvent.Mode = SendEmailGameMode.Automated;
        }

        if (ManualCheckBox.Checked)
        {
            SendEvent.Mode = SendEmailGameMode.Manual;
        }

        Window.Visible = false;
    }

    // AoWSendEmailGameDlg.pas:114
    public void ExitBtnClick()
    {
        // The window is open only while it holds its event.
        if (SendEventOrNull is not null)
        {
            SendEvent.Mode = SendEmailGameMode.None;
        }

        Window.Visible = false;
    }

    // AoWSendEmailGameDlg.pas:120. The window is open only while it holds its event.
    public void EmailAddressEditChange() => UI.Engine.StrategicMap.Players[SendEvent.SendPlayer].PbemSettings.EmailGame.EmailAddress = EmailAddressEdit.Text;

    // AoWSendEmailGameDlg.pas:125
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Escape)
        {
            Window.Visible = false;
        }
    }

    private static readonly string s_nextPlayerFormat = "Next Player: %s";
}
