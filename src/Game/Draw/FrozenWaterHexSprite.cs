// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;

using Aow.Formats.Tree;
using Aow.Game.Session;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Draw;

// signed days remaining, caster player
public class FrozenWaterHexSprite(CustomNode? owner) : SingleHexSprite(owner), ITurnCycle
{
    public new const int ClassId = 131_436;

    // Storms.pas:395 and GlobalTargetSpells.pas:547. The roll covers eleven values, and the division makes one day less
    // or one day more of the two ends.
    private const int SpellFreezeDays = 3;
    private const int FreezeRollSpan = 11;
    private const int FreezeRollCenter = 5;
    private const int FreezeDayBand = 5;

    public int DaysRemaining { get; set; }
    public PlayerId? CasterPlayer { get; set; } = PlayerId.Independent;

    // Structur.PAS:4280
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        DaysRemaining = CountDomain.RequireLoaded(
            persister,
            field: "DaysRemaining",
            value: persister.SByte("DaysRemaining", value: DaysRemaining.TruncateToSByte()),
            minimum: CountDomain.SteppingSignedMinimum,
            maximum: CountDomain.SteppingSignedMaximum,
            objectName: "FrozenWaterHexSprite");
        CasterPlayer = persister.OptionalPlayer("CasterPlayer", value: CasterPlayer, width: IdWidth.SByte, fallback: 0);
    }

    // Structur.PAS:4518
    public virtual void StartTurnAfterChildren(PlayerId? player) => NewTurn(player ?? PlayerId.FromInt32(PlayerId.NoneValue));

    // Structur.PAS:4279. $1C is one level in front of the foreground sprites.
    public override int Level => MapObject.AboveForegroundSpriteLevel;

    // Structur.PAS:4503. A notice with no terrain reads as -1, which is outside ice, and the sprite disposes.
    public override void TerrainChanged(in HexSpriteTerrainInfo info)
    {
        base.TerrainChanged(info);
        if (info.HexNumber == 0 && !info.TryGetTerrain().IsFrozenWater)
        {
            Dispose();
        }
    }

    // Structur.PAS:4524
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        int hexY = HexY;
        (int x, int y) = HexGeometry.HexToPixel(HexX, hexY);
        x = x - pixelXSurface + 16;
        y = y - pixelYSurface + 16;
        int hexX = HexX;
        int hexY2 = HexY;
        int hexY3 = HexY;
        GameEngine engine = Engine;
        engine.GamePack.ImageSequences.ShowLooped(70, x, y, engine.StrategicMap.Frame, offset: hexX + hexY2 + (hexY3 * 2), lockedSurface);
    }

    /// <summary>
    /// The timer of a field that has just frozen: the one that the field still has, or a new one. Null when the field
    /// is no ice, or was ice before. The path of frost, the spell and the storm all ask here.
    /// </summary>
    internal static FrozenWaterHexSprite? OfNewIce(MapField field, TerrainType? originalTerrain, EngineObject creator)
    {
        if (!field.TryGetTerrain().IsFrozenWater || originalTerrain.IsFrozenWater)
        {
            return null;
        }

        if (field.FindOwnedHexSprite<FrozenWaterHexSprite>() is { } left)
        {
            return left;
        }

        FrozenWaterHexSprite ice = new(null) { Holder = creator.CreationHolder() };
        _ = creator.Engine.StrategicMap.PlaceHex(ice, field.HexX, field.HexY, mapLevel: field.HexLevel);
        return ice;
    }

    /// <summary>The days that the ice of a spell or of a storm lasts. It takes one random number.</summary>
    internal static int RollSpellDays(StrategicMap map)
        => CountDomain.FitSignedDuration(SpellFreezeDays + ((map.Random(FreezeRollSpan) - FreezeRollCenter) / FreezeDayBand));

    /// <summary>The ice lasts the days from now on, and the turns of the player count them.</summary>
    internal void Renew(int days, PlayerId? caster)
    {
        DaysRemaining = days;
        CasterPlayer = caster;
    }

    // Structur.PAS:4494
    public void MeltIce()
    {
        GameEngine engine = Engine;
        if (Owner.TerrainNumber == TerrainType.Ice.ToOriginal())
        {
            int hexY = HexY;
            int hexX = HexX;
            _ = engine.StrategicMap.ChangeTerrain(this, hexX, hexY, mapLevel: HexLevel, radius: 0, terrainType: TerrainType.Water);
        }
        else
        {
            if (Owner.TerrainNumber == TerrainType.UndergroundIce.ToOriginal())
            {
                int hexY = HexY;
                int hexX = HexX;
                _ = engine.StrategicMap.ChangeTerrain(this, hexX, hexY, mapLevel: HexLevel, radius: 0, terrainType: TerrainType.UndergroundWater);
            }
            else
            {
                Dispose();
            }
        }
    }

    // Structur.PAS:4299
    public void NewTurn(PlayerId player)
    {
        if (player == CasterPlayer)
        {
            DaysRemaining = CountDomain.FitSteppingSigned(DaysRemaining - 1);
            if (DaysRemaining <= 0)
            {
                MeltIce();
            }
        }
    }
}
