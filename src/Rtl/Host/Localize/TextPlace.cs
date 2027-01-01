namespace Aow.Rtl.Localize;

/// <summary>Where the game uses a text (docs/specs/texts.md).</summary>
/// <param name="Domain">The dictionary of the text, or <see cref="PortDomain"/>.</param>
/// <param name="Form">The form of a text of the screens.</param>
/// <param name="Component">The component of a form, or the member of a catalog entry.</param>
/// <param name="Entry">The permanent name of the catalog entry of a rules text. The dictionaries of the original do not know it.</param>
public readonly record struct TextPlace(string Domain, string? Form = null, string Component = "", string? Entry = null)
{
    /// <summary>The domain of the texts that the port added.</summary>
    public const string PortDomain = "OpenAoW";

    internal string Reference => Entry is not null ? $"{Domain}/{Entry}/{Component}"
        : Component.Length != 0 ? $"{Domain}/{Form}/{Component}"
        : Form is { Length: > 0 } ? $"{Domain}/{Form}" : Domain;
}
