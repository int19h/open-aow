// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Collections;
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

    // The sheet holds one sequence for each facing, band after band. Facing 1 is the first cell of a band.
    // A stored facing of 0 draws the fourth facing. UnitHS.PAS lines 836, 868 and 876.
    internal const int DirectionsPerAnimation = 6;
    internal const int MoveSequenceBand = DirectionsPerAnimation;
    internal const int MeleeSequenceBand = DirectionsPerAnimation * 2;
    internal const int HitSequenceBand = DirectionsPerAnimation * 3;
    internal const int ShadowSequenceBand = DirectionsPerAnimation * 4;
    internal const int DeathSequence = DirectionsPerAnimation * 5;
    internal const int UnfacedDirection = 4;

    internal const int SelectSound = 0;
    internal const int MoveSound = 1;
    internal const int MeleeSound = 2;
    internal const int HitSound = 3;
    internal const int DeathSound = 4;

    // UnitHS.PAS:1
    public UnitGraphicsResource(CustomNode? owner) : base(owner)
    {
        SfxLibrary sfxLibrary = new(null) { Holder = CreationHolder(), NameSource = () => SoundName("select sound") };
        SfxLibraries[SelectSound] = sfxLibrary;
        SfxLibrary moveSound = new(null) { Holder = CreationHolder(), NameSource = () => SoundName("move sound") };
        SfxLibraries[MoveSound] = moveSound;
        SfxLibrary meleeSound = new(null) { Holder = CreationHolder(), NameSource = () => SoundName("melee sound") };
        SfxLibraries[MeleeSound] = meleeSound;
        SfxLibrary hitSound = new(null) { Holder = CreationHolder(), NameSource = () => SoundName("hit sound") };
        SfxLibraries[HitSound] = hitSound;
        SfxLibrary deathSound = new(null) { Holder = CreationHolder(), NameSource = () => SoundName("death sound") };
        SfxLibraries[DeathSound] = deathSound;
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

    public SfxLibrary[] SfxLibraries { get; } = new SfxLibrary[DeathSound + 1];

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
        persister.Object("SelectSfxLibrary", objectValue: SfxLibraries[SelectSound]);
        persister.Object("MoveSfxLibrary", objectValue: SfxLibraries[MoveSound]);
        persister.Object("MeleeSfxLibrary", objectValue: SfxLibraries[MeleeSound]);
        persister.Object("HitSfxLibrary", objectValue: SfxLibraries[HitSound]);
        persister.Object("DeathSfxLibrary", objectValue: SfxLibraries[DeathSound]);
    }

    // UnitHS.PAS:31
    public void AttachToEngineAfterChildren(GameEngine engine) => _sequences.ImageLibraryManager = engine.GamePack.ImageLibraryManager;

    // UnitHS.PAS:88
    public LibraryImage? GetCellImage() => Sequences.ItemOrNull(2)?.GetPreviewImage() ?? Sequences.GetPreviewImage();

    // UnitHS.PAS:80
    public LibraryImage? GetFaceImage() => _faceImageLibrary.Open(this)?.GetSafe(_faceIndex);

    // UnitHS.PAS:97
    public void Show(int direction, int x, int y, in LockedSurface lockedSurface)
    {
        ImageSequence? sequence = Sequences.ItemOrNull(direction - 1);
        while (sequence is not null)
        {
            int index = sequence.GetFrameIndex(1, offset: 0);
            if (index != -1)
            {
                ImageDraw.Required(sequence.ImageLibrary, index: index).Show(x, y, lockedSurface);
            }

            sequence = sequence.Next;
        }
    }

    // UnitHS.PAS:112
    public int Index => EditIndex;
}
