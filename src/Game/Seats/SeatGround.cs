using Aow.Game.Magic.Abilities;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Terrain;

namespace Aow.Game.Seats;

/// <summary>
/// One field as a seat saw it last: the terrain, the overlay and what harms units there. The default value is a
/// field that the seat never saw.
/// </summary>
/// <param name="Terrain">The terrain as the index of a move point table.</param>
/// <param name="OverlayIndex">The overlay as the index of a move point table.</param>
internal readonly record struct SeatGround(byte Terrain, byte OverlayIndex, FieldHazards Hazards, bool IsKnown)
{
    private const int StoredSize = 4;

    public static SeatGround Of(MapField field) => new(
        Terrain: checked((byte)(field.TryGetTerrain() ?? TerrainType.Border).ToOriginal()),
        OverlayIndex: checked((byte)(field.OverlayType.ToOriginal() - MovementTables.FirstOverlay)),
        Hazards: (field.FieldFlags & MapField.MoveOverFlag) == 0
            ? FieldHazards.None
            : field.Fold<IFieldHazard, FieldHazards>(FieldHazards.None, fold: static (hazards, hazard, visit) => hazards | hazard.HazardsOn(visit)),
        IsKnown: true);

    /// <summary>Whether a unit takes harm from these. It is the rule of the path search of the game for each of the sprites.</summary>
    public static bool Harms(FieldHazards hazards, Troop troop)
        => (hazards.Contains(FieldHazards.Poison) && PoisonCloud.Harms(troop))
        || (hazards.Contains(FieldHazards.Fire) && Fire.Harms(troop))
        || (hazards.Contains(FieldHazards.HolyGround) && HolyGround.Harms(troop))
        || (hazards.Contains(FieldHazards.UnholyGround) && UnholyGround.Harms(troop));

    /// <summary>The fields as base64 of four bytes each, in the order of the properties.</summary>
    public static string ToText(ReadOnlySpan<SeatGround> fields)
    {
        using MemoryStream stream = new(fields.Length * StoredSize);
        foreach (SeatGround ground in fields)
        {
            ground.Write(stream);
        }

        return Convert.ToBase64String(stream.GetBuffer().AsSpan(0, length: fields.Length * StoredSize));
    }

    public static SeatGround[] FromText(string text)
    {
        using MemoryStream stream = new(Convert.FromBase64String(text));
        SeatGround[] fields = new SeatGround[stream.Length / StoredSize];
        for (int i = 0; i < fields.Length; i++)
        {
            fields[i] = Read(stream);
        }

        return fields;
    }

    private static SeatGround Read(Stream stream)
    {
        Span<byte> bytes = stackalloc byte[StoredSize];
        stream.ReadExactly(bytes);
        return new SeatGround(bytes[0], OverlayIndex: bytes[1], Hazards: (FieldHazards)bytes[2], IsKnown: bytes[3] != 0);
    }

    private void Write(Stream stream) => stream.Write([Terrain, OverlayIndex, (byte)Hazards, IsKnown ? (byte)1 : (byte)0]);
}
