namespace Aow.Game;

/// <summary>
/// The answer of a rule that allows an order or refuses it. The answer can carry a text for the player.
/// </summary>
public abstract record Verdict
{
    private Verdict()
    {
    }

    // GetHashCode throws so a hash of this record cannot take an identity hash of its Type
    // through EqualityContract on the game thread (issue 417). Equals stays.
    public override int GetHashCode()
        => throw new NotSupportedException("Verdict does not support identity hashing on the game thread (issue 417).");

    public static Verdict Allow { get; } = new Allowed();

    public bool IsAllowed => this is Allowed or AllowedWithNote;

    /// <summary>The text for the player, or null.</summary>
    public string? Text => this switch
    {
        AllowedWithNote { Note: string note } => note,
        Refused { Reason: string reason } => reason,
        _ => null,
    };

    /// <summary>
    /// Whether the order is allowed, for a caller that still hands on the text by reference. A verdict
    /// without a text leaves <paramref name="reason"/> as it is.
    /// </summary>
    internal bool IsAllowedElse(ref string reason)
    {
        if (Text is { } text)
        {
            reason = text;
        }

        return IsAllowed;
    }

    /// <summary>The rules allow the order.</summary>
    public sealed record Allowed : Verdict;

    /// <summary>The rules allow the order, and the player still gets a text.</summary>
    public sealed record AllowedWithNote(string Note) : Verdict;

    /// <summary>The rules refuse the order. <paramref name="Reason"/> is null when the player gets no text.</summary>
    public sealed record Refused(string? Reason = null) : Verdict;
}
