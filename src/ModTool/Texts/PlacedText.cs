using System.Collections.Immutable;

namespace Aow.ModTool.Texts;

/// <summary>An English text at one place of the game.</summary>
/// <param name="References">The place as the files name it. A text of the code has two, its dictionary and its name in the code.</param>
/// <param name="Official">The German, French, Italian and Spanish text that the game shows today, or empty for a text that has none.</param>
/// <param name="Notes">Notes for the translator.</param>
/// <param name="IsOfAddedMap">Whether only maps that the player added to the game have the text at this place.</param>
internal sealed record PlacedText(string Text, ImmutableArray<string> References, ImmutableArray<string> Official, ImmutableArray<string> Notes = default, bool IsOfAddedMap = false)
{
    /// <summary>The first part of the place.</summary>
    public string Domain { get; } = References[0].Split('/', count: 2)[0];
}
