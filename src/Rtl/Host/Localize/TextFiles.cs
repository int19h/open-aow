using System.Collections.Immutable;

namespace Aow.Rtl.Localize;

/// <summary>What the text files of one language gave.</summary>
/// <param name="Entries">The entries of all files. A later entry wins over an earlier one.</param>
/// <param name="HasFolder">Whether a file came from a language folder of the player or of the game.</param>
/// <param name="Faults">One sentence for the player for each file that was left out.</param>
public readonly record struct TextFiles(ImmutableArray<TextEntry> Entries, bool HasFolder, ImmutableArray<string> Faults);
