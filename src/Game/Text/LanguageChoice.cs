namespace Aow.Game.Text;

/// <summary>A language that the player can pick.</summary>
/// <param name="Tag">The name that the settings hold.</param>
/// <param name="Name">The name of the language in the language itself.</param>
internal readonly record struct LanguageChoice(string Tag, string Name);
