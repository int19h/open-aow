using Aow.Engine;
using Aow.Engine.Storage;
using Aow.Formats.Tree;
using Aow.Game.Draw.Images;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game;

/// <summary>
/// The persistence helpers of game records: players, map coordinates, unit index lists, image
/// sequences, terrain lists and image libraries. The engine's helpers are in
/// <see cref="PersistSupport"/>.
/// </summary>
public static class GamePersistence
{
    public static PlayerId? OptionalPlayer(this IPersister persister, string name, PlayerId? value, IdWidth width, int? fallback = null)
        => persister.OptionalId(name, value: value, width, fallback: fallback);

    /// <summary>
    /// The overlay that a ground spell keeps for the field, null for none, stored as a signed byte with -1 for null.
    /// A load refuses a number that is no overlay.
    /// </summary>
    internal static OverlayType? KeptOverlay(this IPersister persister, string name, OverlayType? value, string objectName)
        => OverlayType.FromOriginal(CountDomain.RequireLoaded(
            persister,
            field: name,
            value: persister.SByte(name, value: value.ToOriginal(), fallback: OverlayType.StoredNone),
            minimum: OverlayType.StoredNone,
            maximum: OverlayType.StoredMaximum,
            objectName: objectName));

    /// <summary>
    /// A map coordinate stored as X, Y and MapLevel. Byte width is an unsigned byte.
    /// Int32 width is a signed 32-bit integer, and a loaded value outside -128 to 127 is refused.
    /// </summary>
    public static MapCoordinate Coordinate(this IPersister persister, string name, MapCoordinate value, CoordinateWidth width)
    {
        if (persister is TranslatePersister visit)
        {
            return visit.Moved(name, place: value);
        }

        MapCoordinate loaded = value;
        persister.Record(name, body =>
        {
            if (width == CoordinateWidth.Byte)
            {
                int x = body.UnsignedByte("X", value.X);
                int y = body.UnsignedByte("Y", value.Y);
                int mapLevel = body.UnsignedByte("MapLevel", value.MapLevel);
                if (body.Loading)
                {
                    loaded = new MapCoordinate(x, y, mapLevel);
                }
            }
            else
            {
                int x = body.Int32("X", value.X);
                int y = body.Int32("Y", value.Y);
                int mapLevel = body.Int32("MapLevel", value.MapLevel);
                if (body.Loading)
                {
                    loaded = new MapCoordinate(x, y, mapLevel);
                }
            }
        });
        return persister.Loading ? loaded : value;
    }

    /// <summary>The place that a visit gives for the one of a member.</summary>
    internal static MapCoordinate Moved(this TranslatePersister visit, string name, MapCoordinate place)
    {
        (int x, int y, int level) = visit.Place(name, place: (place.X, place.Y, place.MapLevel));
        return new MapCoordinate(x, y, level);
    }

    /// <summary>
    /// A map coordinate stored in one integer: x, y and the level from the low byte up. A number
    /// with a value in its high byte is refused, in an original only with <paramref name="refuseOriginal"/>.
    /// </summary>
    internal static MapCoordinate PackedCoordinate(this IPersister persister, string name, MapCoordinate value, bool refuseOriginal = false)
    {
        if (persister is TranslatePersister visit)
        {
            return visit.Moved(name, place: value);
        }

        int stored = persister.Int32(name, value: StoredCoordinateImage.From(value).ToInt32());
        return persister.Loading ? StoredCoordinateImage.FromInt32(stored).ReadCheckedLocation(name, ownDocument: persister.OwnDocument(), refuseOriginal) : value;
    }

    /// <summary>A map coordinate in one integer that refuses a value in its high byte. -1 is null.</summary>
    internal static MapCoordinate? ClearedOrPackedCoordinate(this IPersister persister, string name, MapCoordinate? value)
    {
        if (persister is TranslatePersister visit)
        {
            return value is { } place ? visit.Moved(name, place) : null;
        }

        int stored = persister.Int32(name, value: value is { } location ? StoredCoordinateImage.From(location).ToInt32() : -1);
        return !persister.Loading ? value
            : stored == -1 ? null
            : StoredCoordinateImage.FromInt32(stored).ReadCheckedLocation(name, ownDocument: persister.OwnDocument());
    }

    /// <summary>
    /// A TUnitIndexList stream. The image is the TIntegerList image, and the constructor's default
    /// is -1. A stored default that differs from it is kept.
    /// </summary>
    public static void UnitIndexList(this IPersister persister, string name, UnitIndexList list)
        => list.Default = persister.Int32List(name, list: list.Items, defaultValue: list.Default);

    /// <summary>
    /// A summon unit list. The document retains original indices while play holds unit resources.
    /// Unknown indices remain raw and resolve to a null resource.
    /// </summary>
    public static void UnitReferenceList(this IPersister persister, string name, UnitReferenceList list, GameEngine engine)
    {
        if (persister.Loading && !persister.Has(name))
        {
            return;
        }

        List<int> stored = persister.Loading ? [] : [.. list.Items.Select(static reference => reference.OriginalIndex)];
        list.Default = persister.Int32List(name, list: stored, defaultValue: list.Default);
        if (!persister.Loading)
        {
            return;
        }

        list.Items.Clear();
        foreach (int originalIndex in stored)
        {
            UnitResource? resource = engine.GamePack.UnitResources.GetUnitResourceOrNull(originalIndex);
            list.Items.Add(new UnitReference(originalIndex, resource: resource));
        }
    }

    /// <summary>Selected unit ids with a live all-units state or a snapshot, including an empty snapshot.</summary>
    public static bool SelectedUnits(this IPersister persister, IReadOnlyList<int> offered, IList<int> selected, bool all)
        => persister.UnitSelection("SelectedUnits", offered, selected, all, allWhenAbsent: persister.OwnDocument());

    /// <summary>
    /// A TUnitIndexListCollection stream: the flat TUnitIndexList of its groups. The document
    /// cuts it into groups of the schema's size.
    /// </summary>
    public static void UnitIndexListCollection(this IPersister persister, string name, UnitIndexListCollection collection)
        => persister.UnitIndexList(name, list: collection.Units);

    /// <summary>
    /// A TImageSequenceList stream (Delphi <c>rwStreamProc</c> with <c>LoadFromStream</c> and
    /// <c>SaveToStream</c>). The save reduces the count first, as <c>SaveToStream</c> does. A
    /// present member replaces the sequences, and each frame-table layer draws its image index
    /// from <c>Random</c> in entry and layer order, at the point of the load where
    /// <c>LoadFromStream</c> draws it. An absent member leaves the list as it was. The translate
    /// stream visits no payload (the original stream procedure does nothing there), so the
    /// list is not reduced either.
    /// </summary>
    public static void ImageSequences(this IPersister persister, string name, ImageSequenceList? list)
    {
        if (persister.Translating())
        {
            return;
        }

        if (!persister.Loading)
        {
            persister.ImageSequences(name, entries: list!.SaveLayers());
            return;
        }
        if (!persister.Has(name))
        {
            return;
        }

        List<IReadOnlyList<SequenceLayer>?> entries = [];
        persister.ImageSequences(name, entries: entries);
        PersistSupport.LoadPayload(() => list!.LoadLayers(entries));
    }

    /// <summary>
    /// A TTerrainList stream. The save packs the trailing pairs of none first, as
    /// <c>SaveToStream</c> does. A present member replaces the pairs, an absent member leaves them.
    /// The translate stream visits no payload, so it packs nothing.
    /// </summary>
    public static void TerrainList(this IPersister persister, string name, TerrainList list)
    {
        if (persister.Translating())
        {
            return;
        }

        List<(sbyte First, sbyte Second)> pairs = [];
        if (!persister.Loading)
        {
            list.Pack();
            for (int i = 0; i < list.Count; i++)
            {
                pairs.Add(list.GetStoredPair(i));
            }

            persister.SBytePairs(name, pairs: pairs);
            return;
        }
        if (!persister.Has(name))
        {
            return;
        }

        persister.SBytePairs(name, pairs: pairs);
        PersistSupport.LoadPayload(() =>
        {
            list.Count = pairs.Count;
            for (int i = 0; i < pairs.Count; i++)
            {
                list.SetStoredPair(i, pair: pairs[i]);
            }
        });
    }

    /// <summary>
    /// An ILB library stream. The save writes the library as <c>SaveToStream</c> writes it, and a
    /// present member loads through <c>LoadFromStream</c>. An absent member leaves the library.
    /// The translate stream visits no payload.
    /// </summary>
    public static void ImageLibrary(this IPersister persister, string name, CustomImageLibrary library)
    {
        if (persister.Translating())
        {
            return;
        }

        if (!persister.Loading)
        {
            using MemoryStream output = new();
            library.SaveToStream(output);
            _ = persister.Blob(name, data: output.ToArray());
            return;
        }
        if (persister.Blob(name, data: []) is not { } stored)
        {
            return;
        }

        using MemoryStream input = new(stored, writable: false);
        PersistSupport.LoadPayload(() => library.LoadFromStream(input));
    }
}
