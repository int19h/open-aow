namespace Aow.Game.Saves;

/// <summary>
/// The value a file operation read, or the <see cref="FileLogRecord"/> it logged.
/// This is that record leaving the call. It is not a second failure type.
/// GameFileResult stays the format-layer result.
/// </summary>
public abstract record FileOutcome<T>
{
    private FileOutcome()
    {
    }

    // GetHashCode throws so a hash of this record cannot take an identity hash of its Type
    // through EqualityContract on the game thread (issue 417). Equals stays.
    public override int GetHashCode()
        => throw new NotSupportedException("FileOutcome does not support identity hashing on the game thread (issue 417).");

    /// <summary>The refusal, or null when the operation worked.</summary>
    public FileLogRecord? Refusal => this is Refused refused ? refused.Record : null;

    /// <summary>The operation read <paramref name="Value"/>.</summary>
    public sealed record Worked(T Value) : FileOutcome<T>;

    /// <summary>The operation logged <paramref name="Record"/> and read nothing.</summary>
    public sealed record Refused(FileLogRecord Record) : FileOutcome<T>;
}
