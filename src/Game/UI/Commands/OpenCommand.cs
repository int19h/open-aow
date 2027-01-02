using Aow.Formats;
using Aow.Game.Text;
using Aow.Game.UI.Dialogs;
using Aow.Rtl.Localize;

namespace Aow.Game.UI.Commands;

/// <summary>Opens a save from any folder. The system asks for the file, or has one already.</summary>
internal sealed class OpenCommand(UIContext ui, OneFileDialog dialog) : GameCommand(ui)
{
    private string? _waitingFile;

    public override string Text => PortMessage.Translate(PortText.MenuOpen);

    public override bool IsPossible => !dialog.IsOpen && _waitingFile is null && CommandReach.Everywhere(UI);

    public override CommandShortcut? Shortcut => new('o');

    protected override void Execute()
        => dialog.ChooseFile([DocumentKind.Save.OwnExtension, DocumentKind.CampaignSave.OwnExtension, DocumentKind.Save.OriginalExtension, DocumentKind.CampaignSave.OriginalExtension], answer: Take);

    private void Take(SaveFileAnswer answer)
    {
        switch (answer)
        {
            case SaveFileAnswer.Chosen chosen:
                Open(chosen.Path);
                break;
            case SaveFileAnswer.Failed failed:
                UI.FileDialogWindow.PresentNotOpened(failed.Path);
                break;
            default:
                break;
        }
    }

    /// <summary>Opens this file of the host as soon as the game can. The last one wins.</summary>
    public void Open(string path) => _waitingFile = path;

    /// <summary>Opens the file that waits, where the command is possible. It waits behind a dialog, a film and a scene without the dragon menu.</summary>
    public void OpenWaitingFile()
    {
        if (_waitingFile is { } path && CommandReach.Everywhere(UI))
        {
            _waitingFile = null;
            UI.FileDialogWindow.OpenFromHost(path);
        }
    }
}
