
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

public sealed partial class EmailSettingsDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Edit LocalEmailAddressEdit { get; private set; } = null!;
    public Edit SmtpServerEdit { get; private set; } = null!;
    public Edit AttachmentDirectoryEdit { get; private set; } = null!;

    // AoWEmailSettingsDlg.pas:49
    public void OKBtnClick()
    {
        UI.Engine.Registry.WriteLocalEmailAddress(LocalEmailAddressEdit.Text);
        UI.Engine.Registry.WriteSmtpServer(SmtpServerEdit.Text);
        UI.Engine.Registry.WriteAttachmentDirectory(AttachmentDirectoryEdit.Text);
        Window.Visible = false;
    }

    // AoWEmailSettingsDlg.pas:57
    public void CancelBtnClick() => Window.Visible = false;

    // AoWEmailSettingsDlg.pas:60
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Escape)
        {
            Window.Visible = false;
        }
    }

    internal static void ShowEmailSettings(EmailSettingsDialog dialog)
    {
        string localEmailAddress = dialog.UI.Engine.Registry.ReadLocalEmailAddress();
        dialog.LocalEmailAddressEdit.Text = localEmailAddress;
        string smtpServer = dialog.UI.Engine.Registry.ReadSmtpServer();
        dialog.SmtpServerEdit.Text = smtpServer;
        string attachmentDirectory = dialog.UI.Engine.Registry.ReadAttachmentDirectory();
        dialog.AttachmentDirectoryEdit.Text = attachmentDirectory;
        dialog.Window.Visible = true;
    }
}
