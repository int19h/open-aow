using System.Collections.Immutable;

namespace Aow.ModTool.Texts;

/// <summary>An English text at one place of the game.</summary>
/// <param name="References">The place as the files name it. A text of the code has two, its dictionary and its name in the code.</param>
/// <param name="Official">The German, French, Italian and Spanish text that the game shows today, or empty for a text that has none.</param>
/// <param name="Plural">The English text for several things, when the text has a form for each kind of number.</param>
/// <param name="OfficialPlural">The four texts for several things, like <paramref name="Official"/>.</param>
/// <param name="Notes">Notes for the translator.</param>
/// <param name="IsOfAddedMap">Whether only maps that the player added to the game have the text at this place.</param>
/// <param name="IsReached">Whether the tool found a lookup of the port for the text. A dictionary has rows that no window of the port shows.</param>
internal sealed record PlacedText(string Text, ImmutableArray<string> References, ImmutableArray<string> Official, ImmutableArray<string> Notes = default, bool IsOfAddedMap = false, bool IsReached = true,
    string? Plural = null, ImmutableArray<string> OfficialPlural = default)
{
    /// <summary>The first part of the place.</summary>
    public string Domain { get; } = References[0].Split('/', count: 2)[0];

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("PlacedText does not support identity hashing on the game thread (issue 417).");
}
