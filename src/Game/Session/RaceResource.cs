// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Engine.Storage;
using Aow.Formats.Tree;
using Aow.Game.Catalog;
using Aow.Game.Draw.Images;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;

using Aow.Game.Units;

using Aow.Rtl;

namespace Aow.Game.Session;

// { Interface declaration run owned by P1. }
// face library, city library, library name, name, race name, description, alignments,
// units, hero unit, special units, hero names
public sealed class RaceResource(CustomNode? owner) : EngineResource(owner), IEngineAttachment, IStableOrdered<CatalogKey>, ICatalogText
{

    public new const int ClassId = 131_585;

    private readonly NamedImageLibrary _faceLibrary = new() { FileName = "FACES\\R_FACES.ILB" };
    private readonly NamedImageLibrary _imageLibrary = new();

    // The city, the flags and the signs of the race. Every race of the game set names its library.
    public CustomImageLibrary ImageLibrary => _imageLibrary.Open(this)!;

    public string Name { get; private set; } = "";

    string? ICatalogText.TextEntry => Owner is RaceResourceList catalog && CatalogMaps.Races.NameOf(catalog.FindChildIndex(this)) is { } name ? $"races.{name}" : null;

    public CatalogKey StableKey => Owner is RaceResourceList catalog
        ? catalog.KeyOf(this)
        : throw new InvalidOperationException("A race resource must have its place in the race catalog before its key is read.");

    public string RaceName { get; private set; } = "";

    private string _description = "";

    public Alignments Alignments { get; private set; }

    public UnitIndexList UnitIndexes { get; } = new();

    private int _heroUnitIndex;

    public UnitIndexList SpecialUnitIndexes { get; } = new();

    private readonly DelphiStringList _heroNames = [];

    // PlayerC.PAS:1861
    // A load and a save store the image library name. Only the translate stream sets the text-only
    // mode.
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Name = persister.String("Name", value: Name);
        RaceName = persister.String("RaceName", value: RaceName);
        _description = persister.String("Description", value: _description);
        // The original ReadWrite leaves out the image library name under text only (the translate
        // stream).
        if (!persister.Translating())
        {
            _imageLibrary.FileName = persister.String("ImageLibraryName", value: _imageLibrary.FileName);
        }

        Alignments = persister.Set("Alignments", value: Alignments);
        persister.UnitIndexList(name: "UnitIndexes", list: UnitIndexes);
        persister.UnitIndexList(name: "SpecialUnitIndexes", list: SpecialUnitIndexes);
        _heroUnitIndex = persister.Int32("HeroUnitIndex", value: _heroUnitIndex);
        persister.Lines(name: "HeroNames", lines: _heroNames);
    }

    // PlayerC.PAS:1855
    public void AttachToEngineAfterChildren(GameEngine engine) => UnitIndexes.VerifyUnits(true, engine: engine);

    // PlayerC.PAS:1752
    public LibraryImage? GetFace() => _faceLibrary.Open(this)?.GetSafe(RaceIndex);

    // PlayerC.PAS:1763
    public int RaceIndex => EditIndex;

    // PlayerC.PAS:1839
    public LibraryImage? GetCityImage(int citySize, int terrainNumber, int mapLevel)
    {
        // PlayerC.PAS:1839 probes both slots with ImageExist and returns nil when both are empty.
        // City.pas:1914 draws the structure image in that case, and that later read records a miss.
        CustomImageLibrary library = ImageLibrary;
        int index = terrainNumber == 5 ? citySize + 60 - 1 : (terrainNumber * 10) + 70 + (citySize - 1);
        LibraryImage? result = library.GetSafe(index);
        if (result is not null)
        {
            return result;
        }

        index = mapLevel == 0 ? citySize + 50 - 1 : citySize + 60 - 1;
        return library.GetSafe(index);
    }

    // PlayerC.PAS:1875
    public Alignment Alignment => Alignments == AlignmentTables.PureGoodAlignments
        ? Alignment.PureGood
        : Alignments == AlignmentTables.GoodAlignments
        ? Alignment.Good
        : Alignments == AlignmentTables.NeutralAlignments
            ? Alignment.Neutral
            : Alignments == AlignmentTables.EvilAlignments
                ? Alignment.Evil
                : Alignments == AlignmentTables.PureEvilAlignments
                    ? Alignment.PureEvil
                    : Alignments == s_pureNeutralAlignments ? Alignment.PureNeutral : Alignment.Unaligned;

    // PlayerC.PAS:1815
    public override string ResourceEditName() => "Race";

    private static readonly Alignments s_pureNeutralAlignments = Alignments.Neutral | Alignments.Unaligned;

}
