using Aow.Formats;
using Aow.Game.Commands;
using Aow.Game.Host;
using Aow.Game.Magic.Abilities;
using Aow.Game.Saves;
using Aow.Game.Text;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
using Aow.Rtl;
using Aow.Rtl.Localize;

namespace Aow.Game.UI.Commands;

/// <summary>
/// Saves to any folder. The game writes the file into a folder of its own, as it writes each save, and the system takes it
/// to the place that the player picks. The game keeps its own file name, so the next exit does not write outside.
/// </summary>
internal sealed class SaveCommand : GameCommand
{
    private readonly OneFileDialog _dialog;
    private bool _wasModified;
    private StrategicMap? _namedMap;
    private string? _name;

    public SaveCommand(UIContext ui, OneFileDialog dialog) : base(ui)
    {
        _dialog = dialog;
        UI.Engine.Hooks.GameSaved += GameSaved;
    }

    public override string Text => PortMessage.Translate(PortText.MenuSave);

    public override bool IsPossible => !_dialog.IsOpen && CommandReach.DragonMenu(UI) && SeatedCommand.CanSave(UI);

    public override CommandShortcut? Shortcut => new('s');

    protected override void Execute()
    {
        StrategicMap map = UI.Engine.StrategicMap;
        DocumentKind kind = UI.Engine.Campaign is null ? DocumentKind.Save : DocumentKind.CampaignSave;
        string name = ReferenceEquals(map, objB: _namedMap) && _name is not null ? _name : FileDialogWindow.ProposedName(UI.Engine, kind);
        _wasModified = map.Status.Contains(HexSpriteMapStatuses.Modified);
        _ = map.SaveGame(OutgoingSave.PathFor(UI.Engine, name: name + FileBoundary.WriteExtension(kind)));
    }

    // The game tells it inside an update. The dialog opens before the next one.
    private void GameSaved(object? sender, GameSavedEventArgs e)
    {
        if (OutgoingSave.Is(UI.Engine, path: e.FileName))
        {
            StrategicMap map = UI.Engine.StrategicMap;
            _dialog.Post(() => Put(e.FileName, map));
        }
    }

    private void Put(string file, StrategicMap map)
    {
        if (_dialog.IsOpen)
        {
            Finish(file, map, answer: new SaveFileAnswer.Cancelled());
            return;
        }

        try
        {
            _dialog.PutFile(RtlHost.Files.HostPath(file), answer: answer => Finish(file, map, answer));
        }
        catch (Exception error)
        {
            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
            Finish(file, map, answer: new SaveFileAnswer.Failed(file));
        }
    }

    private void Finish(string file, StrategicMap map, SaveFileAnswer answer)
    {
        OutgoingSave.Remove(file);
        StrategicMap? shown = UI.Engine.StrategicMapOrNull;
        bool isSameMap = ReferenceEquals(map, objB: shown);
        if (answer is SaveFileAnswer.Chosen chosen)
        {
            string name = FileDialogWindow.BareFileName(chosen.Path);
            _namedMap = map;
            _name = FileDialogWindow.RemoveFinalExtension(name);
            shown?.ShowMessage(AbilityRules.Format(AbilityRules.TranslateResourceString(UI.Engine, text: GameText.GameSavedFormat), arguments: [name]));
            return;
        }

        // The player has no file, so the next exit asks about the game.
        if (isSameMap && _wasModified)
        {
            map.RestoreModified(modified: true);
        }

        if (answer is SaveFileAnswer.Failed failed)
        {
            string name = FileDialogWindow.BareFileName(failed.Path);
            shown?.ShowMessage(AbilityRules.Format(AbilityRules.TranslateResourceString(UI.Engine, text: SaveGameTokenEvent.ErrorSavingFormat), arguments: [name]));
        }
    }
}
