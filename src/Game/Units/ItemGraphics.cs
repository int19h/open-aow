// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;

using Aow.Formats.Tree;

using Aow.Game.Draw.Images;

namespace Aow.Game.Units;

// library name, image index, item type, library, hidden
public sealed class ItemGraphics(CustomNode? owner) : EngineResource(owner)
{
    public new const int ClassId = 131_689;

    private readonly NamedImageLibrary _imageLibrary = new();

    public string ImageLibraryName { get => _imageLibrary.FileName; set => _imageLibrary.FileName = value; }
    public int ImageIndex { get; set; }
    public ItemType ItemType { get; set; }

    public bool Hidden { get; set; }

    // Army.PAS:5167
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        // The original leaves the library name out under the text-only mode of the translate stream.
        if (!persister.Translating())
        {
            ImageLibraryName = persister.String("ImageLibraryName", value: ImageLibraryName);
        }
        ImageIndex = persister.Int32("ImageIndex", value: ImageIndex);
        ItemType = persister.Enum("ItemType", value: ItemType);
        Hidden = persister.Boolean("Hidden", value: Hidden);
    }

    // Army.PAS:5161
    // Null for a resource without a library and for an index that the library does not have.
    public LibraryImage? ItemImage => _imageLibrary.Open(this)?.GetSafe(ImageIndex);
}
