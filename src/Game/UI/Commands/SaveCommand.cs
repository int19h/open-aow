using Aow.Formats;
using Aow.Game.Commands;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.Text;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Localize;

namespace Aow.Game.UI.Commands;

/// <summary>
/// Saves to any folder. The game writes the file into a folder of its own, as it writes each save, and the system takes it
/// to the place that the player picks. The game keeps its own file name, so the next exit does not write outside. It counts
/// as saved only when the player has the file.
/// </summary>
internal sealed class SaveCommand : GameCommand
{
    private readonly OneFileDialog _dialog;
    private readonly Action<Action> _post;
    private StrategicMap? _namedMap;
    private string? _name;

    /// <param name="post">Runs an action between two updates.</param>
    public SaveCommand(UIContext ui, OneFileDialog dialog, Action<Action> post) : base(ui)
    {
        _dialog = dialog;
        _post = post;
        UI.Engine.Hooks.TokenEventExecuted += TokenEventExecuted;
    }

    public override string Text => PortMessage.Translate(PortText.MenuSave);

    public override bool IsPossible => !_dialog.IsBusy && CommandReach.DragonMenu(UI) && SeatedCommand.CanSave(UI);

    public override CommandShortcut? Shortcut => new('s');

    protected override void Execute()
    {
        StrategicMap map = UI.Engine.StrategicMap;
        DocumentKind kind = UI.Engine.Campaign is null ? DocumentKind.Save : DocumentKind.CampaignSave;
        string name = ReferenceEquals(map, objB: _namedMap) && _name is not null ? _name : FileDialogWindow.ProposedName(UI.Engine, kind);
        string file = OutgoingSave.PathFor(UI.Engine, name: name + FileBoundary.WriteExtension(kind));
        bool isQueued = false;
        _dialog.WrittenMap = map;
        try
        {
            isQueued = map.SaveGame(file);
        }
        finally
        {
            if (!isQueued)
            {
                _dialog.WrittenMap = null;
            }
        }
    }

    // The game tells it inside an update. The dialog opens before the next one.
    private void TokenEventExecuted(object? sender, TokenEventExecutedEventArgs e)
    {
        if (e.TokenEvent is not SaveGameTokenEvent { IsOutgoing: true } save)
        {
            return;
        }

        if (!save.IsWritten)
        {
            // The player has the message of the game.
            _dialog.WrittenMap = null;
            return;
        }

        StrategicMap map = UI.Engine.StrategicMap;
        long changeCount = map.ChangeCount;
        _post(() => Put(save.FileName, map, changeCount));
    }

    private void Put(string file, StrategicMap map, long changeCount)
    {
        _dialog.WrittenMap = null;
        try
        {
            _dialog.PutFile(RtlHost.Files.HostPath(file), answer: answer => Finish(file, map, changeCount, answer));
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            Finish(file, map, changeCount, answer: new SaveFileAnswer.Failed(file));
        }
    }

    private void Finish(string file, StrategicMap map, long changeCount, SaveFileAnswer answer)
    {
        OutgoingSave.Remove(file);
        StrategicMap? shown = UI.Engine.StrategicMapOrNull;
        switch (answer)
        {
            case SaveFileAnswer.Chosen chosen:
                string name = FileDialogWindow.BareFileName(chosen.Path);
                _namedMap = map;
                _name = FileDialogWindow.RemoveFinalExtension(name);
                // The game goes on behind the dialog, so the file can be older than the game.
                if (map.ChangeCount == changeCount)
                {
                    map.ResetModified();
                }

                Show(GameText.GameSavedFormat, name: name);
                break;
            case SaveFileAnswer.Failed failed:
                Show(SaveGameTokenEvent.ErrorSavingFormat, name: FileDialogWindow.BareFileName(failed.Path.Length == 0 ? file : failed.Path));
                break;
            default:
                break;
        }

        void Show(string format, string name)
            => shown?.ShowMessage(AbilityRules.Format(AbilityRules.TranslateResourceString(UI.Engine, text: format), arguments: [name]));
    }
}
