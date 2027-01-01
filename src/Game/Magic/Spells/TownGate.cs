// Translated from CitySpells.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Magic.Abilities;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.Magic.Spells;

public class TownGate : CityTargetSpell
{
    public override SpellPurpose Purpose => SpellPurpose.Retreat;

    // CitySpells.pas:478. The army is placed inside this radius of the gate.
    private const int GateRadius = 4;

    // CitySpells.pas:421
    public TownGate(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.TownGate)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_townGateText);
        CityTargetMode = CityTargetModes.Own | CityTargetModes.SkipSource;
        BaseManaCost = 5;
        SpellLevel = 3;
        MagicSphere = MagicSphere.Cosmos;
    }

    // CitySpells.pas:486
    protected override bool ExecuteTokenEvent(CityTargetSpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        // TownGate.CreateTokenEvent constructs TownGateTokenEvent.
        TownGateTokenEvent townGateEvent = (TownGateTokenEvent)tokenEvent;
        MapCoordinate location = source.Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        // The validation of the event found the army by this id.
        (ArmyHexSprite armyHexSprite, TroopSelection selection) = townGateEvent.ArmyId!.RetrieveArmyUnits()!.Value;
        StrategicMap strategicMap = Engine.StrategicMap;
        MapField field = strategicMap.MapContainer.GetFieldMapCoordinate(townGateEvent.TeleportLocation);
        armyHexSprite.Army.ResetDestinationPosition();
        if (strategicMap.SelectedArmy.ArmyHexSprite == armyHexSprite)
        {
            strategicMap.SelectedArmy.Select(armyHexSprite);
        }

        // The original puts a part of an army on the hex of an army as a second one. The map refuses it and the
        // units are gone. The port lets them join the army there, as a whole army does (deviations.md section 220).
        bool isJoining = !GateSwitches.EmulateOriginalBugs && field.FindArmyHexSprite() is not null;
        if (!isJoining && !armyHexSprite.Army.ValidateSelection(selection).IsAllOf(armyHexSprite.Army))
        {
            ArmyHexSprite newArmyHexSprite = new(null) { Holder = CreationHolder() };
            try
            {
                newArmyHexSprite.Army.SetPlayer(armyHexSprite.Army.Player);
                _ = newArmyHexSprite.Army.AddUnitSelection(armyHexSprite.Army.Units, units: selection);
                _ = Engine.StrategicMap.PlaceHex(newArmyHexSprite, townGateEvent.TeleportLocation.X, townGateEvent.TeleportLocation.Y, mapLevel: townGateEvent.TeleportLocation.MapLevel);
            }
            catch
            {
                newArmyHexSprite.GiveUnitsBack(armyHexSprite.Army);
                throw;
            }
        }
        else
        {
            if (field.FindArmyHexSprite() is not null)
            {
                // The test above found the army of the field.
                _ = field.FindArmyHexSprite()!.Army.AddUnitSelection(armyHexSprite.Army.Units, units: selection);
            }
            else
            {
                _ = armyHexSprite.MoveTo(field, moveCost: 0);
            }
        }

        StrategicMap engineStrategicMap = Engine.StrategicMap;
        bool showSource = engineStrategicMap.SeatedPlayer == source.Player || engineStrategicMap.Visible(x, y, mapLevel: mapLevel, radius: 0);
        bool showTarget = engineStrategicMap.SeatedPlayer == source.Player || engineStrategicMap.Visible(field.HexX, field.HexY, mapLevel: field.HexLevel, radius: 0);
        ImageSequenceAnimation animation;
        if (showSource)
        {
            GamePack gamePack = Engine.GamePack;
            if (gamePack.SpellControl[SpellId].CastImages.ItemOrNull(0) is not null)
            {
                animation = new ImageSequenceAnimation(null) { Holder = CreationHolder() };
                animation.SetImageSequence(gamePack.SpellControl[SpellId].CastImages.ImageSequences[0]);
                _ = engineStrategicMap.PlaceHex(animation, x, y, mapLevel: mapLevel);
            }
        }

        if (showTarget)
        {
            GamePack engineGamePack = Engine.GamePack;
            if (engineGamePack.SpellControl[SpellId].CastImages.ItemOrNull(0) is not null)
            {
                animation = new ImageSequenceAnimation(null) { Holder = CreationHolder() };
                animation.SetImageSequence(engineGamePack.SpellControl[SpellId].CastImages.ImageSequences[0]);
                _ = Engine.StrategicMap.PlaceHex(animation, field.HexX, field.HexY, mapLevel: field.HexLevel);
            }
        }

        StrategicMap centerViewToStrategicMap = Engine.StrategicMap;
        if (centerViewToStrategicMap.SeatedPlayer == source.Player)
        {
            centerViewToStrategicMap.CenterViewTo(field.HexX, field.HexY, field.HexLevel);
        }
        else
        {
            if (!Engine.StrategicMap.ValidateObservation(source.Player, field.HexX, field.HexY, field.HexLevel, radius: 0))
            {
                _ = Engine.StrategicMap.ValidateObservation(source.Player, x, y, mapLevel, radius: 0);
            }
        }

        StrategicMap watchingStrategicMap = Engine.StrategicMap;
        if (watchingStrategicMap.SeatedPlayer == source.Player || watchingStrategicMap.Watching(x, y, mapLevel: mapLevel, radius: 0) || watchingStrategicMap.Watching(field.HexX, field.HexY, mapLevel: field.HexLevel, radius: 0))
        {
            _ = Engine.GamePack.SpellControl[SpellId].CastSounds.Play(0);
        }

        CastingDone(source, mana: tokenEvent.EventMana);
        return false;
    }

    // The gate has no range.
    internal override bool AllowsTarget(Troop source, Troop? target, MapCoordinate place) => IsValidTown(source, place: place);

    // CitySpells.pas:545
    public override void SetupTargetSelection(Troop source, TargetSelectionControl targetSelection)
    {
        base.SetupTargetSelection(source, targetSelection);
        targetSelection.TargetMode &= ~(TargetSelectionModes.FixedLevel | TargetSelectionModes.ValidateDistance);
    }

    // CitySpells.pas:445
    public override TownGateTokenEvent CreateTokenEvent()
        => new(null) { Holder = CreationHolder() };

    // CitySpells.pas:450
    public override bool SetupTokenEvent(CityTargetSpellTokenEvent tokenEvent, Troop source, int x, int y, int mapLevel)
    {
        bool result = base.SetupTokenEvent(tokenEvent, source, x, y, mapLevel);
        if (result)
        {
            // Without an army the source has no party to teleport.
            if (source.ArmyOwner is not Army armyOwner)
            {
                return false;
            }

            // The army of a unit that casts on the map has its sprite there.
            ArmyHexSprite armyHexSprite = armyOwner.FindArmyHexSprite()!;
            StrategicMap strategicMap = Engine.StrategicMap;
            TroopSelection selection = armyHexSprite.Army.Player == strategicMap.SeatedPlayer && strategicMap.SelectedArmy.ArmyHexSprite == armyHexSprite
                ? strategicMap.SelectedArmy.SelectedUnits
                : TroopSelection.All(armyHexSprite.Army);

            HexNumberWalkData walk = new(x, y, radius: 0);
            bool found = false;
            MapLevel level = strategicMap.MapContainer[mapLevel];
            while (walk.Radius < GateRadius && !found)
            {
                if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
                {
                    found = ValidTeleportLocation(armyHexSprite, units: selection, walk.X.TruncateToSByte(), walk.Y.TruncateToSByte(), mapLevel: mapLevel.TruncateToSByte());
                }

                if (!found)
                {
                    walk.Advance();
                }
            }

            if (found)
            {
                // TownGate.CreateTokenEvent constructs TownGateTokenEvent.
                TownGateTokenEvent townGateEvent = (TownGateTokenEvent)tokenEvent;
                ArmyId id = armyHexSprite.Army.CreateId(selection);
                townGateEvent.ArmyId = id;
                MapCoordinate packMapCoordinate = new((sbyte)walk.X, (sbyte)walk.Y, (sbyte)mapLevel);
                townGateEvent.TeleportLocation = packMapCoordinate;
                return true;
            }
            else
            {
                return false;
            }
        }

        return result;
    }

    // CitySpells.pas:432
    public bool ValidTeleportLocation(ArmyHexSprite armyHexSprite, TroopSelection units, int x, int y, int mapLevel)
    {
        MapField field = Engine.StrategicMap.MapContainer.GetField(x, y, mapLevel);
        bool result = field.GetPlayer() is null || field.GetPlayer() == armyHexSprite.Army.Player;

        if (result)
        {
            result = armyHexSprite.Army.ValidTerrain(units, terrainType: field.TerrainNumber, overlayType: field.OverlayType.ToOriginal());
            // { CanAddUnitSelection returns arOK (zero) when the destination accepts the selection. }
            // The first read tests for the army that the second one asks.
            return result && (field.FindArmyHexSprite() is null || field.FindArmyHexSprite()!.Army.CanAddUnitSelection(armyHexSprite.Army.Units, units: units) == AddUnitsResult.Ok);
        }

        return result;
    }

    private static readonly string s_townGateText = "Town Gate";
}
