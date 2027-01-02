// Translated from AOWMultiWin.pas.
using Aow.Game.Magic.Abilities;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Rtl;
using Aow.Rtl.Localize;
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.LegacyApplication;

namespace Aow.Game.UI.Dialogs;

// pending map, menu animation height
public sealed partial class MultiWindow(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Panel JoinPanel { get; private set; } = null!;
    public ListBox GamesList { get; private set; } = null!;
    public Button JoinButton { get; private set; } = null!;
    public Panel MultiPanel { get; private set; } = null!;
    public Panel GamePanel { get; private set; } = null!;
    public Button TcpButton { get; private set; } = null!;
    public Button IpxButton { get; private set; } = null!;
    public Panel TcpPanel { get; private set; } = null!;
    public Edit TcpNameEdit { get; private set; } = null!;
    public Edit IPAddressEdit { get; private set; } = null!;
    public Panel LanPanel { get; private set; } = null!;
    public Panel BottomPanel { get; private set; } = null!;
    public Edit IpxNameEdit { get; private set; } = null!;
    public Panel EmailPanel { get; private set; } = null!;

    private string _pendingMap = "";
    private int _menuHeight;

    // AOWMultiWin.pas:362
    public int ConnectProvider(ConnectionType kind)
    {
        // No slot of the connection list is empty.
        int connectionIndex = UI.SetupEvents.DirectPlay.ConnectionItems.FindIndex(
            kind,
            match: static (sought, connection) => connection.FType == sought);
        int connectStatus = 0;

        if (connectionIndex > -1)
        {
            UI.SetupEvents.DirectPlay.TCPPort = IPAddressEdit.Text;
            connectStatus = UI.SetupEvents.DirectPlay.Connect(connectionIndex);
            // The port's own message. The offline component never connects, and the caller
            // leaves the window as it is when the connection fails.
            if (connectStatus != 0)
            {
                ShowMessage(PortMessage.Translate(PortText.NetworkPlayNotAvailable));
            }
        }

        return connectStatus;
    }

    // AOWMultiWin.pas:385
    public bool ValidateEmail()
    {
        if (IsEmpty(UI.Engine.Registry.ReadLocalEmailAddress()))
        {
            MessageDialog.ResetMessageDialog(UI.MessageDialog);
            _ = UI.MessageDialog.MessageMemo.Items.Add("");
            string pleaseSetupEmailSettingsFirst = UI.Engine.TranslateResourceString(s_pleaseSetupEmailSettingsFirstText);
            _ = UI.MessageDialog.MessageMemo.Items.Add(pleaseSetupEmailSettingsFirst);
            UI.MessageDialog.OKPanel.Visible = true;
            UI.MessageDialog.Window.Visible = true;
            return false;
        }
        else
        {
            return true;
        }
    }

    // AOWMultiWin.pas:103
    public void BackButtonClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (UI.SetupEvents.DirectPlay.Connected)
        {
            UI.SetupEvents.DirectPlay.DisConnect();
        }

        ShowTitle();
    }

    private void ShowTitle()
    {
        UI.TitleWindow.MainWindow.Visible = false;
        MultiPanel.Visible = false;
        UI.TitleScene.ShowScene(true);
    }

    /// <summary>Opens the page that starts a single player game, with this map (deviations.md section 383).</summary>
    /// <param name="mapName">The name from the folder of the game on, or the whole path of a map in another folder.</param>
    internal void OpenMap(string mapName)
    {
        Execute(mapName);
        MultiPanel.Visible = false;
        _ = UI.SetupEvents.SetupControl.BeginHosting(name: "", mode: PlayerConnectionType.Local, remoteId: 0);
        PickPendingMap();
        if (IsEmpty(UI.SetupEvents.SetupControl.Settings.MapName))
        {
            // The file read well a moment ago, and the player has the message. A page without a map shows nothing.
            ShowTitle();
            return;
        }

        UI.ScenarioSetup.Execute(UI.SetupEvents.SetupControl);
    }

    // AOWMultiWin.pas:142
    public void JoinBtnClick()
        /* TODO: Implement aowDPlayComp.JoinSession in the platform or editor service. */
        => throw new NotImplementedException();

    // AOWMultiWin.pas:157
    public void GamesLBChange() => JoinButton.Visible = GamesList.Selected > -1;

    // AOWMultiWin.pas:163
    public void BackBtnClick()
        /* TODO: Implement aowDPlayComp.GetSessions in the platform or editor service. */
        => throw new NotImplementedException();

    // AOWMultiWin.pas:175
    public void TCPBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        GamePanel.Visible = false;
        TcpPanel.Visible = true;
    }

    // AOWMultiWin.pas:183
    public void IPXBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        GamePanel.Visible = false;
        LanPanel.Visible = true;
    }

    // AOWMultiWin.pas:191
    public void CancelTCPClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        GamePanel.Visible = true;
        TcpPanel.Visible = false;
        LanPanel.Visible = false;
    }

    // AOWMultiWin.pas:200
    public void FindClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (ConnectProvider(ConnectionType.TCP) == 0)
        {
            UI.SetupEvents.DirectPlay.PlayerName = TcpNameEdit.Text;
            TcpPanel.Visible = false;
            JoinPanel.Visible = true;
            GamesList.Items.Clear();
            GamesList.Sized = false;
        }
    }

    // A file failure is shown before the scenario dialog opens. A false result that is not a file
    // failure leaves the failure record as it was.
    private void PickPendingMap()
    {
        if (IsEmpty(_pendingMap))
        {
            return;
        }

        FileLogRecord? recorded = null;
        bool picked = false;
        try
        {
            picked = UI.SetupEvents.SetupControl.PickMap(_pendingMap, stored: seen => recorded = seen);
        }
        finally
        {
            // The drop is told to this method before the host branch. A throw in that branch still shows it.
            UI.FileDialogWindow.PresentIfNewFailure(_pendingMap, recorded: recorded, picked: picked);
        }
    }

    // The scenario setup takes the place of this panel. When it does not open, the panel comes back, or the
    // screen has no button left. A setup that is half open has a button that leads back here.
    private void OpenSetup(string playerName, PlayerConnectionType mode, int remoteId)
    {
        MultiPanel.Visible = false;
        try
        {
            _ = UI.SetupEvents.SetupControl.BeginHosting(playerName, mode: mode, remoteId: remoteId);
            PickPendingMap();
            UI.ScenarioSetup.Execute(UI.SetupEvents.SetupControl);
        }
        catch
        {
            MultiPanel.Visible = UI.Find<ScenarioSetup>()?.ScenarioSetupPanel is not { Visible: true };
            throw;
        }
    }

    // AOWMultiWin.pas:215
    public void HostClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (ConnectProvider(ConnectionType.TCP) == 0)
        {
            UI.SetupEvents.DirectPlay.PlayerName = TcpNameEdit.Text;
            UI.SetupEvents.DirectPlay.SessionName = AbilityRules.Format(UI.Engine.TranslateResourceString(s_playerGameFormat), arguments: [TcpNameEdit.Text]);
            if (UI.SetupEvents.DirectPlay.CreateSession() == 0)
            {
                OpenSetup(UI.SetupEvents.DirectPlay.PlayerName, mode: PlayerConnectionType.Network, remoteId: UI.SetupEvents.DirectPlay.PlayerID);
            }
        }
    }

    // AOWMultiWin.pas:232
    public void IPXNameChange() => TcpNameEdit.Text = IpxNameEdit.Text;

    // AOWMultiWin.pas:238
    public void TCPNameChange() => IpxNameEdit.Text = TcpNameEdit.Text;

    // AOWMultiWin.pas:244
    public void LANFindClick()
        /* TODO: Implement aowDPlayComp.PlayerName in the platform or editor service. */
        => throw new NotImplementedException();

    // AOWMultiWin.pas:259
    public void LANHostClick()
        /* TODO: Implement aowDPlayComp.PlayerName in the platform or editor service. */
        => throw new NotImplementedException();

    // AOWMultiWin.pas:276
    public void SingleBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        OpenSetup(playerName: "", mode: PlayerConnectionType.Local, remoteId: 0);
    }

    // AOWMultiWin.pas:297
    public void EmailBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        GamePanel.Visible = false;
        EmailPanel.Visible = true;
    }

    // AOWMultiWin.pas:305
    public void CancelOKButClick() => UI.General.PlayButtonSound(ButtonSound.Click);

    // AOWMultiWin.pas:311
    public void CancelPBEMBtnClick()
    {
        GamePanel.Visible = true;
        EmailPanel.Visible = false;
    }

    // AOWMultiWin.pas:318
    public void CheckEmailBtnClick()
    {
        if (ValidateEmail())
        {
            UI.Pop3Dialog.ShowDialog();
        }
    }

    // AOWMultiWin.pas:323
    public void NewPBEMGameBtnClick()
    {
        if (ValidateEmail())
        {
            OpenSetup(playerName: "", mode: PlayerConnectionType.Email, remoteId: 0);
        }
    }

    // AOWMultiWin.pas:334
    public void LoadPBEMGameBtnClick()
    {
        UI.FileDialogWindow.Mode = FileDialogMode.Load;
        UI.FileDialogWindow.Window.Visible = true;
        if (FileDialogWindow.OpenAskedFolder($"{UI.Engine.StartupDirectory}EmailIn\\"))
        {
            UI.FileDialogWindow.FindFiles();
        }
        else
        {
            UI.FileDialogWindow.ShowClosedFolder();
        }
    }

    // AOWMultiWin.pas:343
    public void EmailSettingsBtnClick() => EmailSettingsDialog.ShowEmailSettings(UI.EmailSettingsDialog);

    // AOWMultiWin.pas:349
    public void HeatNetBtnClick()
    {
        // The full version starts GOTOHEAT.EXE from the game folder and ends the game when it
        // starts. The installed game has no GOTOHEAT.EXE, so the original does nothing there.
        if (UI.Engine.Demo)
        {
            UI.MessageDialog.ShowDemoMessage();
        }
    }

    private static readonly string s_pleaseSetupEmailSettingsFirstText = "Please setup email settings first!";

    private static readonly string s_playerGameFormat = "%s's Game";
}
