namespace Aow.Engine.Storage;

/// <summary>An object of the rules whose texts a translation names by a permanent name (docs/specs/texts.md).</summary>
internal interface ICatalogText
{
    /// <summary>The table and the name, such as <c>units.Human.Archer</c>, or null for an object without a permanent name.</summary>
    string? TextEntry { get; }
}
