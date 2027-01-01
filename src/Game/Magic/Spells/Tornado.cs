// Translated from GlobalTargetSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

public class Tornado : GlobalTargetSpell
{
    public override SpellPurpose Purpose => SpellPurpose.Strike;

    // GlobalTargetSpells.pas:1571. The search stops before this radius.
    private const int TornadoRadius = 15;

    // GlobalTargetSpells.pas:1798
    public Tornado(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Tornado)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: GameText.TornadoText);
        AboveGroundOnly = true;
    }

    // GlobalTargetSpells.pas:1885
    public override void SetupTargetSelection(Troop source, TargetSelectionControl targetSelection)
    {
        TargetSelectionControl target = targetSelection;
        base.SetupTargetSelection(source, targetSelection: target);
        target.HexNumbers.Clear();
    }

    // GlobalTargetSpells.pas:1865
    public override bool TargetSelected(Troop source, int x, int y, int mapLevel)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (!strategicMap.Players[source.Player].IsBusy)
        {
            TornadoTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
            tokenEvent.Initialize(SpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: CastingManaWithOriginalSlip);
            tokenEvent.SetLocation(x.TruncateToSByte(), y.TruncateToSByte(), layer: mapLevel.TruncateToSByte());
            ArmyHexSprite? armyHexSprite = strategicMap.MapContainer.GetField(x, y, mapLevel).FindArmyHexSprite();
            if (armyHexSprite is not null)
            {
                tokenEvent.ArmyId = armyHexSprite.Army.CreateId(TroopSelection.All(armyHexSprite.Army));
            }

            TokenControl tokenControl = strategicMap.TokenManager.GetTokenControl(source.Player);
            tokenControl.AddEvent(tokenEvent);
            // Original queues through AddEvent
            return true;
        }
        else
        {
            return false;
        }
    }

    // GlobalTargetSpells.pas:1806
    public bool ValidWarpLocation(ArmyHexSprite armyHexSprite, int x, int y, int mapLevel)
    {
        MapField mapField = Engine.StrategicMap.MapContainer.GetField(x, y, mapLevel);
        bool result = mapField.FindArmyHexSprite() is null && mapField.GetPlayer() is null;
        return result
            ? mapField.Ask<IFieldHazard, bool>((hazard, visit) => hazard.Endangers(armyHexSprite, visit: visit)) is null
                && armyHexSprite.Army.CanPlace(x, y, mapLevel: mapLevel)
            : result;
    }

    // GlobalTargetSpells.pas:1823
    public MapCoordinate CalculateWarpLocation(ArmyHexSprite armyHexSprite, TroopSelection units)
    {
        List<MapField> locations = [];
        MovePointTable table = armyHexSprite.Army.CreateMovePointTable(units);
        int hexY = armyHexSprite.HexY;
        int hexX = armyHexSprite.HexX;
        HexNumberWalkData walk = new(hexX, hexY, radius: 10);
        MapLevel mapLevel = Engine.StrategicMap.MapContainer.MapLevels[armyHexSprite.HexLevel];
        MapField mapField;
        while (walk.Radius < TornadoRadius)
        {
            int x = walk.X;
            if (x >= 0 && walk.Y >= 0 && x < mapLevel.Width && walk.Y < mapLevel.Height)
            {
                mapField = mapLevel.GetField(x, walk.Y);
                if (SpellTableCost(table, terrainType: mapField.TerrainNumber, overlayType: mapField.OverlayType.ToOriginal()) != MovePoints.Impassable)
                {
                    locations.Add(mapField);
                }
            }

            walk.Advance();
        }

        bool found = false;
        MapCoordinate result = MapCoordinate.None;
        while (locations.Count != 0 && !found)
        {
            int index = Engine.Random.Next(locations.Count);
            // The index is below the count, and the list holds no empty slot.
            mapField = locations[index];
            if (ValidWarpLocation(armyHexSprite, mapField.HexX, mapField.HexY, mapLevel: mapField.HexLevel.TruncateToSByte()))
            {
                found = true;
                result = mapField.Location;
            }
            else
            {
                locations.RemoveAt(index);
            }
        }
        return result;
    }

    // The original fills a TSpellMoveTable (a Flags byte, then Cost: array[0..15, 0..15]) through the
    // untyped table of TArmy.CreateMovePointTable, which writes 256 bytes from the start of the
    // record, and then reads Cost[TerrainType, OverlayType]. That entry is byte 1 + 16 t + o of the
    // army's table, one byte after where the Cost index points, which cancels the table's overlay base
    // of -1: overlays -1 to 14 read the army's own cost. Cost[15, 15] lies past the 256 written bytes
    // and reads 0 here (the original read whatever the stack held).
    internal static int SpellTableCost(in MovePointTable table, int terrainType, int overlayType)
    {
        // Issue 548 (docs/specs/deviations.md section 44): terrain -1 is byte offset -16, in front of the
        // local table. A blank field is not a warp candidate. An offset at or above the table still reads 0.
        if (terrainType < 0)
        {
            return MovePoints.Impassable;
        }

        int offset = 1 + (MovePointTable.OverlayCount * terrainType) + overlayType;
        return offset < MovePointTable.EntryCount ? table.AtOffset(offset) : 0;
    }
}
