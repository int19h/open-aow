using Aow.Rtl.Localize;

namespace Aow.ModTool.Texts;

/// <summary>A text that the running game looked up, with a line feed for each line break.</summary>
/// <param name="Map">The file name of the map or the campaign that was read, or null for a text of the game itself.</param>
internal readonly record struct AskedText(string Text, TextPlace Place, string? Map = null);
