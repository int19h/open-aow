// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Engine.Storage;
using Aow.Formats.Tree;
using Aow.Game.Catalog;
using Aow.Game.Magic;

using Aow.Rtl;

namespace Aow.Game.World.Map;

// ID, Text, Name
public sealed class TextControlItem(CustomNode? owner) : EngineObject(owner), IStableOrdered<CatalogKey>, ICatalogText
{

    public new const int ClassId = 131_738;

    public int Id { get; set; }

    public DelphiStringCollection Text { get; } = new DelphiStringList();

    public string Name { get; set; } = "";

    string? ICatalogText.TextEntry => Owner is TextControl && CatalogMaps.Text.NameOf(Id) is { } name ? $"text.{name}" : null;

    public CatalogKey StableKey => Owner is TextControl catalog
        ? catalog.KeyOf(this)
        : throw new InvalidOperationException("A text item must have its place in the text catalog before its key is read.");

    // Structur.PAS:4411
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Id = persister.Int32("Id", value: Id);
        persister.Lines(name: "Text", lines: Text);
        // The original leaves the name out under text only, which the translate stream's mode holds.
        if (!persister.Translating())
        {
            Name = persister.String("Name", value: Name);
        }
    }
}
