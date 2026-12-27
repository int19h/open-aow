// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

using Aow.Game.Draw.Images;

namespace Aow.Game.Units;

// { Interface declaration run owned by P1. }
public sealed class FaceResource(CustomNode? owner) : EngineResource(owner)
{
    public new const int ClassId = 131_696;
    private readonly NamedImageLibrary _imageLibrary = new();
    private int _imageIndex;

    public bool DeveloperOnly { get; private set; }

    // Ability.PAS:512
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        // The original leaves the library name out under the text-only mode of the translate stream.
        if (!persister.Translating())
        {
            _imageLibrary.FileName = persister.String("ImageLibraryName", value: _imageLibrary.FileName);
        }
        _imageIndex = persister.Int32("ImageIndex", value: _imageIndex);
        DeveloperOnly = persister.Boolean("DeveloperOnly", value: DeveloperOnly);
    }

    // Ability.PAS:503. Null for a resource without a library and for an index that the library does not have.
    public LibraryImage? FaceImage => _imageLibrary.Open(this)?.GetSafe(_imageIndex);
}
