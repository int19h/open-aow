namespace Aow.Game.UI.Commands;

/// <summary>The key that runs a command together with the Command key of an Apple keyboard.</summary>
/// <param name="Letter">A lower case letter.</param>
public readonly record struct CommandShortcut(char Letter, bool WithControl = false);
