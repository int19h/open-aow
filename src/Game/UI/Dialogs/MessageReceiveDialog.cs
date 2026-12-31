// Translated from AoWMsgReceiveDlg.pas.
using Aow.Game.Events;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// done callback, retained event
public sealed partial class MessageReceiveDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Memo MessageMemo { get; private set; } = null!;
    public Image LeftShield { get; private set; } = null!;
    public Image RightShield { get; private set; } = null!;
    public Memo HeaderMemo { get; private set; } = null!;

    private ExecuteDoneEvent? _done;
    private EventLog? _event;

    // AoWMsgReceiveDlg.pas:54
    public void FinishDialog()
    {
        ExecuteDoneEvent? done = _done;
        EventLog? log = _event;
        _done = null;
        _event = null;
        // The dialog stores the callback and its event together.
        done?.Invoke(log!);
    }

    // AoWMsgReceiveDlg.pas:40
    public void CloseClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Window.Visible = false;
    }

    // AoWMsgReceiveDlg.pas:47
    public void MsgReceiveWinHide() => FinishDialog();

    internal static void ShowReceivedMessage(MessageReceiveDialog dialog, GameOverEventLog eventValue, ExecuteDoneEvent? done)
    {
        EventWindows.CloseForNextLog(dialog.Window, holdsLog: () => dialog._event is not null, finish: dialog.FinishDialog);
        dialog._event = eventValue;
        dialog._done = done;
        string text = eventValue.GetText();
        dialog.HeaderMemo.Items.Text = text;
        string fMessageText = eventValue.Message.Text;
        dialog.MessageMemo.Items.Text = fMessageText;
        Player? player = dialog.UI.Engine.StrategicMap.Players[eventValue.Player];
        dialog.LeftShield.CurrentImage = RaceNumber.ToOriginal(player.PlayerRace) + UIGraphics.RaceShieldPictureBase;
        dialog.RightShield.CurrentImage = dialog.LeftShield.CurrentImage;
        dialog.Window.Visible = true;
    }
}
