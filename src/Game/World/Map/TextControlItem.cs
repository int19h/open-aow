// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

using Aow.Game.Catalog;
using Aow.Game.Magic;

using Aow.Rtl;

namespace Aow.Game.World.Map;

// ID, Text, Name
public sealed class TextControlItem(CustomNode? owner) : EngineObject(owner), IStableOrdered<CatalogKey>
{

    public new const int ClassId = 131_738;

    public int Id { get; set; }

    public DelphiStringCollection Text { get; } = new DelphiStringList();

    public string Name { get; set; } = "";

    internal CatalogKey? AssignedStableKey { get; private set; }

    public CatalogKey StableKey
    {
        get
        {
            if (AssignedStableKey is not { } key)
            {
                string name = CatalogMaps.Text.NameOf(Id) ?? CatalogName.ForText(this);
                key = new(CatalogKey.BaseModId, Name: name);
                AssignedStableKey = key;
            }

            return key;
        }
    }

    internal void AssignStableKey(CatalogKey key) => AssignedStableKey ??= key;

    // Structur.PAS:4400
    public override void Dispose() => base.Dispose();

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
