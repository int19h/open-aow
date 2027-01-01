namespace Aow.Rtl.Localize;

public readonly record struct TextPlace(string Domain, string? Form = null, string Component = "")
{
    internal string Reference => Component.Length != 0 ? $"{Domain}/{Form}/{Component}"
        : Form is { Length: > 0 } ? $"{Domain}/{Form}" : Domain;
}
