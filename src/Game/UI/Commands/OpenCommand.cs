using Aow.Formats;
using Aow.Game.Text;
using Aow.Game.UI.Dialogs;
using Aow.Rtl.Localize;

namespace Aow.Game.UI.Commands;

/// <summary>Opens a save or a map from any folder. The system asks for the file.</summary>
internal sealed class OpenCommand(UIContext ui, OneFileDialog dialog, ArrivingFile file) : GameCommand(ui)
{
    public override string Text => PortMessage.Translate(PortText.MenuOpen);

    public override bool IsPossible => !dialog.IsBusy && !file.IsWaiting && CommandReach.Files(UI);

    public override CommandShortcut? Shortcut => new('o');

    protected override void Execute()
        => dialog.ChooseFile(
            [
                DocumentKind.Save.OwnExtension, DocumentKind.CampaignSave.OwnExtension, DocumentKind.Map.OwnExtension,
                DocumentKind.Save.OriginalExtension, DocumentKind.CampaignSave.OriginalExtension, DocumentKind.Map.OriginalExtension,
            ],
            answer: Take);

    private void Take(SaveFileAnswer answer)
    {
        switch (answer)
        {
            case SaveFileAnswer.Chosen chosen:
                file.Open(chosen.Path);
                break;
            case SaveFileAnswer.Failed failed:
                UI.FileDialogWindow.PresentNotOpened(failed.Path);
                break;
            default:
                break;
        }
    }
}
