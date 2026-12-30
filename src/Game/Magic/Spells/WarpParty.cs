// Translated from GlobalSpells.pas.

using Aow.Engine.Nodes;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Magic.Spells;

// inherited name, ID, mana, sphere, level, spell type
public class WarpParty : Spell
{
    // GlobalSpells.pas:690. The same layer is searched out to this radius. Another layer stops sooner.
    private const int SameLayerWarpRadius = 20;

    // GlobalSpells.pas:704.
    private const int OtherLayerWarpRadius = 10;

    // GlobalSpells.pas:632
    public WarpParty(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.WarpParty)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_warpPartyText);
        SpellType = SpellType.Global;
        BaseManaCost = 1;
        SpellLevel = 2;
        MagicSphere = MagicSphere.Fire;
    }

    // GlobalSpells.pas:719
    public override bool Activate(Troop source)
    {
        _ = base.Activate(source);
        if (CanActivate(source).IsAllowed && !Engine.StrategicMap.Players[source.Player].IsBusy)
        {
            // Without an army the source has no party to move.
            if (source.ArmyOwner is not Army armyOwner)
            {
                return false;
            }

            WarpPartyTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
            tokenEvent.Initialize(SpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: CastingManaWithOriginalSlip);
            tokenEvent.ArmyId = armyOwner.CreateId(TroopSelection.All(armyOwner));
            // The army of a unit that casts on the map has its sprite there.
            MapCoordinate warpLocation = CalculateWarpLocation(armyOwner.FindArmyHexSprite()!);
            tokenEvent.WarpLocation = warpLocation;
            Engine.StrategicMap.SelectedArmy.Unselect();
            if (tokenEvent.WarpLocation != MapCoordinate.None)
            {
                Engine.StrategicMap.TokenManager.GetTokenControl(source.Player).AddEvent(tokenEvent);
                return true;
            }
        }

        return false;
    }

    // GlobalSpells.pas:643
    public bool ValidTarget(ArmyHexSprite armyHexSprite, int x, int y, int mapLevel)
    {
        MapField field = Engine.StrategicMap.MapContainer.GetField(x, y, mapLevel);
        bool result = field.FindArmyHexSprite() is null && field.GetPlayer() is null;
        return result
            ? field.Ask<IFieldHazard, bool>((hazard, visit) => hazard.Endangers(armyHexSprite, visit: visit)) is null
                && armyHexSprite.Army.CanPlace(x, y, mapLevel: mapLevel)
            : result;
    }

    // GlobalSpells.pas:660
    public MapCoordinate CalculateWarpLocation(ArmyHexSprite armyHexSprite)
    {
        List<MapField> candidates = [];
        MovePointTable table = armyHexSprite.Army.CreateMovePointTable(TroopSelection.All(armyHexSprite.Army));
        int hexY = armyHexSprite.HexY;
        int hexX = armyHexSprite.HexX;
        HexNumberWalkData walk = new(hexX, hexY, radius: 10);
        StrategicMap strategicMap = Engine.StrategicMap;
        MapLevel level = strategicMap.MapContainer.MapLevels[armyHexSprite.HexLevel];
        MapField field;
        while (walk.Radius < SameLayerWarpRadius)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                field = level.GetField(walk.X, walk.Y);
                if (table.CostOf(field.TerrainNumber, overlayIndex: field.OverlayType.ToOriginal() - MovementTables.FirstOverlay) != MovePoints.Impassable)
                {
                    candidates.Add(field);
                }
            }

            walk.Advance();
        }

        for (int mapLevel = 0, last = strategicMap.MapContainer.LevelCount - 1; mapLevel <= last; mapLevel++)
        {
            if (Math.Abs(mapLevel - armyHexSprite.HexLevel) == 1)
            {
                level = strategicMap.MapContainer.MapLevels[mapLevel];
                int armyHexY = armyHexSprite.HexY;
                int armyHexX = armyHexSprite.HexX;
                walk = new(armyHexX, armyHexY, radius: 0);
                while (walk.Radius < OtherLayerWarpRadius)
                {
                    if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
                    {
                        field = level.GetField(walk.X, walk.Y);
                        if (table.CostOf(field.TerrainNumber, overlayIndex: field.OverlayType.ToOriginal() - MovementTables.FirstOverlay) != MovePoints.Impassable)
                        {
                            candidates.Add(field);
                        }
                    }

                    walk.Advance();
                }
            }
        }

        bool found = false;
        MapCoordinate result = MapCoordinate.None;
        while (candidates.Count != 0 && !found)
        {
            int candidateIndex = Engine.Random.Next(candidates.Count);
            // The index is below the count, and the list holds no empty slot.
            field = candidates[candidateIndex];
            if (field.FindArmyHexSprite() is null && field.GetPlayer() is null)
            {
                found = field.Ask<IFieldHazard, bool>((hazard, visit) => hazard.Endangers(armyHexSprite, visit: visit)) is null && armyHexSprite.Army.CanPlace(field.HexX, field.HexY, mapLevel: field.HexLevel);
            }

            if (found)
            {
                result = field.MapCoordinate;
            }
            else
            {
                candidates.RemoveAt(candidateIndex);
            }
        }
        return result;
    }

    private static readonly string s_warpPartyText = "Warp Party";
}
