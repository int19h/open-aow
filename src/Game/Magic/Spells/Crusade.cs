// Translated from GlobalSpells.pas.

using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.AI.Groups;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

// inherited name, spell ID, mana, sphere, level, type, sounds, images
public class Crusade : Spell
{
    public override SpellPurpose Purpose => SpellPurpose.Rule;

    // GlobalSpells.pas:1377. The chance, out of a hundred, that the party is the large unit.
    private const int LargePartyChance = 20;

    // GlobalSpells.pas:1302
    public Crusade(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Crusade)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_crusadeText);
        SpellType = SpellType.Global;
        BaseManaCost = 0;
        SpellLevel = 4;
        MagicSphere = MagicSphere.Life;
    }

    // GlobalSpells.pas:1340
    public override bool ExecuteTokenEvent(SpellTokenEvent tokenEvent, Troop source, int executeCount)
    {
        if (executeCount == 0)
        {
            MapCoordinate location = source.Location;
            int x = location.X;
            int y = location.Y;
            int mapLevel = location.MapLevel;
            _ = Engine.StrategicMap.ValidateObservation(source.Player, x, y, mapLevel, radius: 0);
            (int pixelX, int pixelY) = HexGeometry.HexToPixel(x, y);
            StrategicMap strategicMap = Engine.StrategicMap;
            WorldEffectHexSprite worldEffectHexSprite = strategicMap.AddEffect(WorldEffectType.Crusade);
            worldEffectHexSprite.X = pixelX + 16;
            worldEffectHexSprite.Y = pixelY + 16;
            worldEffectHexSprite.Layer = mapLevel;

            int count;
            int unitIndex;
            ArmyHexSprite party;
            Unit newUnit;
            if (strategicMap.Random(100) < LargePartyChance)
            {
                party = new ArmyHexSprite(null) { Holder = CreationHolder() };
                party.Army.SetPlayer(PlayerId.Independent);
                count = 1;
                unitIndex = Engine.StrategicMap.Random(1);
                for (int j = 0; j <= count - 1; j++)
                {
                    newUnit = new Unit(null) { Holder = CreationHolder() };
                    newUnit.SetUnitResource(Engine.GamePack.UnitResources.GetUnitResourceOrNull(LargeUnitResourceIds[unitIndex]));
                    _ = newUnit.ExpandAbility(AbilityId.Crusader);
                    _ = party.Army.AddUnit(newUnit);
                    newUnit.EndCreationHold();
                }

                if (!PlaceParty(source, party))
                {
                    party.Dispose();
                }
            }
            else
            {
                for (int i = 0; i <= 1; i++)
                {
                    party = new ArmyHexSprite(null) { Holder = CreationHolder() };
                    party.Army.SetPlayer(PlayerId.Independent);
                    count = Engine.StrategicMap.Random(3) + 4;
                    for (int j = 0; j <= count - 1; j++)
                    {
                        newUnit = new Unit(null) { Holder = CreationHolder() };
                        unitIndex = Engine.StrategicMap.Random(2);
                        newUnit.SetUnitResource(Engine.GamePack.UnitResources.GetUnitResourceOrNull(FootUnitResourceIds[unitIndex]));
                        _ = newUnit.ExpandAbility(AbilityId.Crusader);
                        _ = party.Army.AddUnit(newUnit);
                        newUnit.EndCreationHold();
                    }

                    if (!PlaceParty(source, party))
                    {
                        party.Dispose();
                    }
                }

                party = new ArmyHexSprite(null) { Holder = CreationHolder() };
                party.Army.SetPlayer(PlayerId.Independent);
                unitIndex = Engine.StrategicMap.Random(3);
                count = 2;
                if (unitIndex == 2)
                {
                    count += 1;
                }

                for (int j = 0; j <= count - 1; j++)
                {
                    newUnit = new Unit(null) { Holder = CreationHolder() };
                    newUnit.SetUnitResource(Engine.GamePack.UnitResources.GetUnitResourceOrNull(MountedUnitResourceIds[unitIndex]));
                    _ = newUnit.ExpandAbility(AbilityId.Crusader);
                    _ = party.Army.AddUnit(newUnit);
                    newUnit.EndCreationHold();
                }

                if (!PlaceParty(source, party))
                {
                    party.Dispose();
                }
            }

            Engine.GamePack.SpellControl[SpellId].CastingDone(source, mana: tokenEvent.EventMana);
            _ = Engine.GamePack.SpellControl[SpellId].CastSounds.Play(0);
        }

        return false;
    }

    // GlobalSpells.pas:1417
    public override bool Activate(Troop source)
    {
        _ = base.Activate(source);
        if (CanActivate(source).IsAllowed && !Engine.StrategicMap.Players[source.Player].IsBusy)
        {
            SpellTokenEvent tokenEvent = new(null) { Holder = CreationHolder() };
            tokenEvent.Initialize(SpellId, playerIndex: PlayerId.FromOriginal((byte)PlayerIdExtensions.ToOriginal(source.Player)), sourceId: source.UnitId, mana: CastingManaWithOriginalSlip);
            TokenControl tokenControl = Engine.StrategicMap.TokenManager.GetTokenControl(source.Player);
            tokenControl.AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    // GlobalSpells.pas:1313
    public bool PlaceParty(Troop source, ArmyHexSprite party)
    {
        MapCoordinate location = source.Location;
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        int radiusToHexNumber = HexGeometry.RadiusToHexNumber(5);
        (int targetX, int targetY) = HexGeometry.CenterHexNumberToHex(hexNumber: Engine.StrategicMap.Random(radiusToHexNumber), hexX: x, hexY: y);
        if (party.Place(targetX.TruncateToSByte(), targetY.TruncateToSByte(), mapLevel, mode: ArmyPlaceModes.Safe | ArmyPlaceModes.ScanArea))
        {
            party.Activate();
            party.Army.SetBehavior(TroopSelection.All(party.Army), behavior: GroupBehavior.Suicidal);
            int hexLevel = party.HexLevel;
            int hexY = party.HexY;
            int hexX = party.HexX;
            StrategicMap strategicMap = Engine.StrategicMap;
            if (strategicMap.Watching(hexX, hexY, mapLevel: hexLevel, radius: 0))
            {
                GamePack gamePack = Engine.GamePack;
                if (gamePack.SpellControl[SpellId.WarpParty].CastImages.ItemOrNull(0) is not null)
                {
                    // { Original uses Warp Party's images for Crusade parties. }
                    ImageSequenceAnimation animation = new(null) { Holder = CreationHolder() };
                    animation.SetImageSequence(gamePack.SpellControl[SpellId.WarpParty].CastImages.ItemOrNull(0));
                    animation.AnimationLevel = 28;
                    int partyHexLevel = party.HexLevel;
                    int partyHexY = party.HexY;
                    int partyHexX = party.HexX;
                    _ = strategicMap.PlaceHex(animation, partyHexX, partyHexY, mapLevel: partyHexLevel);
                }
            }

            return true;
        }
        else
        {
            return false;
        }
    }

    private static readonly string s_crusadeText = "Crusade";

    private static ReadOnlySpan<int> LargeUnitResourceIds => [133];
    private static ReadOnlySpan<int> MountedUnitResourceIds => [132, 134, 128];
    private static ReadOnlySpan<int> FootUnitResourceIds => [129, 126];
}
