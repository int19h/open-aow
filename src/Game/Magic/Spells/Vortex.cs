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
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

public class Vortex : GlobalTargetSpell
{
    internal override bool AllowsTarget(Troop source, Troop? target, MapCoordinate place)
        => base.AllowsTarget(source, target: target, place: place) && Engine.StrategicMap.MapContainer.GetField(place.X, place.Y, place.MapLevel).TerrainNumber is (sbyte)TerrainType.Water or (sbyte)TerrainType.UndergroundWater;

    public override SpellPurpose Purpose => SpellPurpose.Strike;

    // GlobalTargetSpells.pas:2069
    public Vortex(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Vortex)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: GameText.VortexText);
        AboveGroundOnly = false;
    }

    // GlobalTargetSpells.pas:2120
    public override void SetupTargetSelection(Troop source, TargetSelectionControl targetSelection)
    {
        // { Use the incoming target. }
        base.SetupTargetSelection(source, targetSelection);
        targetSelection.HexNumbers.Clear();
        targetSelection.SetValidateTargetHandler(ValidateTargetEvent);
    }

    // GlobalTargetSpells.pas:2100
    public override bool TargetSelected(Troop source, int x, int y, int mapLevel)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        if (!strategicMap.Players[source.Player].IsBusy)
        {
            VortexTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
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

    // GlobalTargetSpells.pas:2077
    public override bool ValidTargetSelection(TargetSelectionControl targetSelection)
    {
        if (targetSelection.Target.IsPlaced)
        {
            MapField mapField = Engine.StrategicMap.MapContainer.MapLevels[targetSelection.Target.MapLevel].GetField(targetSelection.Target.X, targetSelection.Target.Y);
            return mapField.TerrainNumber is (sbyte)TerrainType.Water or (sbyte)TerrainType.UndergroundWater;
        }
        else
        {
            return false;
        }
    }

    // GlobalTargetSpells.pas:2088
    public bool ValidateTargetEvent(TargetSelectionControl target, sbyte x, sbyte y, sbyte mapLevel)
    {
        if (x != -1)
        {
            MapLevel level = Engine.StrategicMap.MapContainer.MapLevels[mapLevel];
            MapField field = level.GetField(x, y);
            return field.TerrainNumber is (sbyte)TerrainType.Water or (sbyte)TerrainType.UndergroundWater;
        }

        return false;
    }
}
