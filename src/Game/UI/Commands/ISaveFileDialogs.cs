namespace Aow.Game.UI.Commands;

/// <summary>The file dialogs of the system for the saves. Each answer comes once, later and on any thread.</summary>
public interface ISaveFileDialogs
{
    /// <summary>Asks for a file to open.</summary>
    /// <param name="extensions">The extensions of the files, each with its dot.</param>
    void ChooseFile(IReadOnlyList<string> extensions, Action<SaveFileAnswer> answer);

    /// <summary>
    /// Takes a file that the game finished to the place that the player picks. The dialog offers the name of the file. The
    /// system asks before it replaces another file.
    /// </summary>
    void PutFile(string path, Action<SaveFileAnswer> answer);
}
