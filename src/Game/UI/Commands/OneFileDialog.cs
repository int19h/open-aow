using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;

namespace Aow.Game.UI.Commands;

/// <summary>
/// The dialogs of the system for the commands of the game. One of them is open at a time, and its answer comes back between
/// two updates. A save belongs to its dialog from the pick in the menu on, because the game writes the file first.
/// </summary>
internal sealed class OneFileDialog(UIContext ui, ISaveFileDialogs dialogs, Action<Action> post)
{
    /// <summary>A dialog is open, or the game writes the file for one. A game that ended writes nothing more.</summary>
    public bool IsBusy
    {
        get => field || (WrittenMap is not null && ReferenceEquals(WrittenMap, objB: ui.Engine.StrategicMapOrNull));
        private set;
    }

    /// <summary>The game that writes a file for the dialog now.</summary>
    public StrategicMap? WrittenMap { private get; set; }

    public void ChooseFile(IReadOnlyList<string> extensions, Action<SaveFileAnswer> answer)
        => Show(given => dialogs.ChooseFile(extensions, answer: given), answer: answer);

    public void PutFile(string path, Action<SaveFileAnswer> answer)
        => Show(given => dialogs.PutFile(path, answer: given), answer: answer);

    // The answer can come inside of the call, for example when the system has no dialog.
    private void Show(Action<Action<SaveFileAnswer>> show, Action<SaveFileAnswer> answer)
    {
        IsBusy = true;
        try
        {
            show(given => post(() =>
            {
                IsBusy = false;
                answer(given);
            }));
        }
        catch
        {
            IsBusy = false;
            throw;
        }
    }
}
