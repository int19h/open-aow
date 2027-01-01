namespace Aow.Game.Host;

/// <summary>The file that the game wrote a save to.</summary>
public sealed class GameSavedEventArgs(string fileName) : EventArgs
{
    public string FileName => fileName;
}
