namespace Aow.Game.UI.Commands;

/// <summary>What the player did in a file dialog of the system.</summary>
public abstract record class SaveFileAnswer
{
    private SaveFileAnswer()
    {
    }

    // A hash of this record takes an identity hash of its type (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SaveFileAnswer does not support identity hashing on the game thread (issue 417).");

    /// <summary>The place of the file, as the host names it.</summary>
    public sealed record class Chosen(string Path) : SaveFileAnswer;

    public sealed record class Cancelled : SaveFileAnswer;

    /// <summary>The system did not do it. The log has the reason.</summary>
    /// <param name="Path">The file, or nothing when the dialog did not open.</param>
    public sealed record class Failed(string Path) : SaveFileAnswer;
}
