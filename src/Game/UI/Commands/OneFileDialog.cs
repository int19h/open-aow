namespace Aow.Game.UI.Commands;

/// <summary>
/// The dialogs of the system for the commands of the game. One of them is open at a time, and its answer comes back between
/// two updates.
/// </summary>
internal sealed class OneFileDialog(ISaveFileDialogs dialogs, Action<Action> post)
{
    public bool IsOpen { get; private set; }

    public void ChooseFile(IReadOnlyList<string> extensions, Action<SaveFileAnswer> answer)
        => Show(given => dialogs.ChooseFile(extensions, answer: given), answer: answer);

    public void PutFile(string path, Action<SaveFileAnswer> answer)
        => Show(given => dialogs.PutFile(path, answer: given), answer: answer);

    /// <summary>Runs this between two updates.</summary>
    public void Post(Action action) => post(action);

    private void Show(Action<Action<SaveFileAnswer>> show, Action<SaveFileAnswer> answer)
    {
        IsOpen = true;
        try
        {
            show(given => post(() =>
            {
                IsOpen = false;
                answer(given);
            }));
        }
        catch
        {
            IsOpen = false;
            throw;
        }
    }
}
