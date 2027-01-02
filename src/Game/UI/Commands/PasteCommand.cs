using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Rtl;
using Aow.Rtl.Localize;

namespace Aow.Game.UI.Commands;

/// <summary>Puts the text of the clipboard into the text field that takes the keys.</summary>
internal sealed class PasteCommand(UIContext ui) : GameCommand(ui)
{
    public override string Text => PortMessage.Translate(PortText.MenuPaste);

    public override bool IsPossible => UI.General.Manager.FocusedTextField() is not null;

    public override CommandShortcut? Shortcut => new('v');

    public override bool IsPaste => true;

    protected override void Execute() => _ = UI.General.Manager.CheckKeyDown(VirtualKey.V, shift: ShiftStates.Control);
}
