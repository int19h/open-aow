// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

using Aow.Game.Audio;

using Aow.Game.Draw;

using Aow.Game.Draw.Images;

using Aow.Rtl;

namespace Aow.Game.Units;

// { Interface declaration run owned by P2. }
// Name. FaceIndex. FaceImageLibrary. FaceImageLibraryName. Sequences. flags.
// SfxLibraries
public sealed class UnitGraphicsResource : EngineResource, IEngineAttachment
{
    public new const int ClassId = 131_600;

    // UnitHS.PAS:1
    public UnitGraphicsResource(CustomNode? owner) : base(owner)
    {
        SfxLibrary sfxLibrary = new(null) { Holder = CreationHolder(), NameSource = () => SoundName("select sound") };
        SfxLibraries[0] = sfxLibrary;
        SfxLibrary sfxLibrary2 = new(null) { Holder = CreationHolder(), NameSource = () => SoundName("move sound") };
        SfxLibraries[1] = sfxLibrary2;
        SfxLibrary sfxLibrary3 = new(null) { Holder = CreationHolder(), NameSource = () => SoundName("melee sound") };
        SfxLibraries[2] = sfxLibrary3;
        SfxLibrary sfxLibrary4 = new(null) { Holder = CreationHolder(), NameSource = () => SoundName("hit sound") };
        SfxLibraries[3] = sfxLibrary4;
        SfxLibrary sfxLibrary5 = new(null) { Holder = CreationHolder(), NameSource = () => SoundName("death sound") };
        SfxLibraries[4] = sfxLibrary5;
    }

    public string Name { get; set; } = "";

    private string SoundName(string role) => (Name.Length == 0 ? "unit" : Name) + " " + role;

    private int _faceIndex;
    private readonly NamedImageLibrary _faceImageLibrary = new();
    private readonly ImageSequenceList _sequences = new(null, imageLibrary: null);

    // The first reader opens the libraries of the sequences, and they stay open until the engine ends.
    public ImageSequenceList Sequences
    {
        get
        {
            _sequences.LinkToImageLibrary();
            return _sequences;
        }
    }

    public int MoveAnimationSpeed { get; set; }

    public SfxLibrary[] SfxLibraries { get; } = new SfxLibrary[5];

    // UnitHS.PAS:12
    public override void Dispose()
    {
        _sequences.Dispose();
        SfxLibraries[0].Dispose();
        SfxLibraries[1].Dispose();
        SfxLibraries[2].Dispose();
        SfxLibraries[3].Dispose();
        SfxLibraries[4].Dispose();
        base.Dispose();
    }

    // UnitHS.PAS:116
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        persister.ImageSequences(name: "Sequences", list: _sequences);
        // The original leaves both names out under the text-only mode of the translate stream.
        if (!persister.Translating())
        {
            _faceImageLibrary.FileName = persister.String("FaceImageLibraryName", value: _faceImageLibrary.FileName);
            Name = persister.String("Name", value: Name);
        }

        _faceIndex = persister.Int32("FaceIndex", value: _faceIndex);
        MoveAnimationSpeed = persister.RawByte("MoveAnimationSpeed", value: MoveAnimationSpeed.TruncateToByte());
        persister.Object("SelectSfxLibrary", objectValue: SfxLibraries[0]);
        persister.Object("MoveSfxLibrary", objectValue: SfxLibraries[1]);
        persister.Object("MeleeSfxLibrary", objectValue: SfxLibraries[2]);
        persister.Object("HitSfxLibrary", objectValue: SfxLibraries[3]);
        persister.Object("DeathSfxLibrary", objectValue: SfxLibraries[4]);
    }

    // UnitHS.PAS:31
    public void AttachToEngineAfterChildren(GameEngine engine) => _sequences.ImageLibraryManager = engine.GamePack.ImageLibraryManager;

    // UnitHS.PAS:88
    public LibraryImage? GetCellImage() => Sequences.GetImageSequence(2)?.GetPreviewImage() ?? Sequences.GetPreviewImage();

    // UnitHS.PAS:80
    public LibraryImage? GetFaceImage() => _faceImageLibrary.Open(this)?.GetSafe(_faceIndex);

    // UnitHS.PAS:97
    public void Show(int direction, int X, int Y, in LockedSurface lockedSurface)
    {
        ImageSequence? sequence = Sequences.List[direction - 1];
        while (sequence is not null)
        {
            int index = sequence.GetFrameIndex(1, offset: 0);
            if (index != -1)
            {
                ImageDraw.Required(sequence.ImageLibrary, index: index).Show(X, Y, lockedSurface);
            }

            sequence = sequence.Next;
        }
    }

    // UnitHS.PAS:112
    public int Index => EditIndex;
}
