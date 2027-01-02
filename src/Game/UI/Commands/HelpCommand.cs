using Aow.Game.UI.Dialogs;

namespace Aow.Game.UI.Commands;

/// <summary>Opens the help window of the game with one of its texts. The first line of the text is the name of the topic.</summary>
internal sealed class HelpCommand(UIContext ui, int helpId) : GameCommand(ui)
{
    private string? _title;

    public override string Text => _title ??= HelpWindow.TitleOf(UI.Engine, helpId);

    public override bool IsPossible => CommandReach.DragonMenu(UI, open: UI.HelpWindow.MainWindow) || CommandReach.Title(UI, open: UI.HelpWindow.MainWindow);

    protected override void Execute() => UI.HelpWindow.ShowHelp(helpId);
}
