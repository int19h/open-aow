// Translated from AoWSMTPDlg.pas.
using Aow.Game.Text;
using Aow.Rtl;

namespace Aow.Game.Net;

// Declaration-only field type from ims.dpl. The port has no mail service yet (design.md open
// question 7), so this stand-in keeps the component's settings and fails every send.
public sealed partial class SmtpSender(Component owner) : Component(owner)
{
    public string Host { get; set; } = "";
    // The layout of the dialog sets it.
    public MailMessage Message { get; set; } = null!;

    // AoWSMTPDlg.pas:29, TagSocket.SetWinsockLoaded. .NET sockets need no Winsock loading, so the
    // setting does nothing.
    public bool WinsockLoaded
    {
        set { }
    }

    // AoWSMTPDlg.pas:30. The dialogs tell the player in the language of the game and do not call this.
    public void Send() => throw new NotSupportedException(PortText.EmailNotAvailable);
}
