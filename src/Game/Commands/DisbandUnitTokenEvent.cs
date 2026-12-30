// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.AI.Groups;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Commands;

// unit ID, player
public class DisbandUnitTokenEvent(CustomNode? owner) : TokenEvent(owner)
{
    public new const int ClassId = 135_447;

    private const int HalflingRace = 5;

    public int UnitId { get; set; }
    public PlayerId? Player { get; set; } = PlayerId.Independent;

    // MoveT.PAS:3532
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        Player = persister.OptionalPlayer(name: "Player", value: Player, width: IdWidth.UnsignedByte, fallback: 0);
        UnitId = persister.Int32("UnitId", value: UnitId);
    }

    // MoveT.PAS:3539
    public override ExecuteResult Execute(TokenExecutor executor)
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        Troop? troop = strategicMap.UnitControl.FindUnit(UnitId);
        if (troop is not null && troop.Player == Player)
        {
            using (troop.PinOperation())
            {
                if (troop.GetRace() == HalflingRace && PlayerIdExtensions.ToOriginal(troop.Player) > 0 && strategicMap.Players[troop.Player].PlayerRace == HalflingRace && (troop.GetAbilityEnabled(AbilityId.ConcealmentEnchantment) || troop.GetAbilityEnabled(AbilityId.WaterWalking) || troop.GetAbilityEnabled(AbilityId.WindWalking)))
                {
                    strategicMap.Players[troop.Player].HeroEmerging = true;
                }

                if (!troop.GetAbilityEnabled(AbilityId.Summoned))
                {
                    MapCoordinate location = troop.Location;
                    int x = location.X;
                    int y = location.Y;
                    int mapLevel = location.MapLevel;
                    PlayerStructure? structure = strategicMap.MapContainer.GetField(x, y, mapLevel).FindNoneTransparentHexSprite<PlayerStructure>();
                    ArmyHexSprite? armyHexSprite;
                    if (troop.Owner is not Army || troop.Owner.Count > 1 || (structure is not null && PlayerIdExtensions.ToOriginal(structure.Player) > 0))
                    {
                        MapCoordinate locationForPlace = troop.Location;
                        x = locationForPlace.X;
                        y = locationForPlace.Y;
                        mapLevel = locationForPlace.MapLevel;
                        troop.SetOwner(null);
                        armyHexSprite = troop.Place(x, y, mapLevel: mapLevel, player: PlayerId.Independent, mode: UnitPlaceModes.ScanArea);
                    }
                    else
                    {
                        // The test above found that an army owns the unit.
                        troop.ArmyOwner!.SetPlayer(PlayerId.Independent);
                        armyHexSprite = troop.ArmyOwner.FindArmyHexSprite();
                    }

                    if (armyHexSprite is not null)
                    {
                        int behaviorRoll = Engine.StrategicMap.Random(10);
                        GroupBehavior behavior = behaviorRoll == 0 ? GroupBehavior.GuardArea : behaviorRoll < 7 ? GroupBehavior.Scout : GroupBehavior.Raid;

                        int groupTroopIndex = armyHexSprite.Army.Units.IndexOfBehavior(behavior);
                        if (groupTroopIndex == -1)
                        {
                            int troopIndex = armyHexSprite.Army.Units.IndexOf(troop);
                            TroopSelection selectedUnits = troopIndex >= 0 && troopIndex < armyHexSprite.Army.Units.Count ? TroopSelection.Of(armyHexSprite.Army.Units, selected: [armyHexSprite.Army.Units[troopIndex]]) : default;
                            armyHexSprite.Army.SetBehavior(selectedUnits, behavior);
                        }
                        else
                        {
                            Troop groupTroop = armyHexSprite.Army.Units[groupTroopIndex];
                            int troopIndex = armyHexSprite.Army.Units.IndexOf(troop);
                            TroopSelection selectedUnits = troopIndex >= 0 && troopIndex < armyHexSprite.Army.Units.Count ? TroopSelection.Of(armyHexSprite.Army.Units, selected: [armyHexSprite.Army.Units[troopIndex]]) : default;
                            // A unit without a group fails in AddUnit as before.
                            armyHexSprite.Army.SetGroup(selectedUnits, groupTroop.Group!);
                        }
                    }
                    else if (troop.Owner is null)
                    {
                        // The place branch already cleared the owner. An army that still holds the troop stays in play.
                        troop.RetireForLeavePlay();
                    }
                }
                else
                {
                    troop.Killed();
                }

                troop.RemoveEnchantments();
                troop.EndCreationHold();
            }

            StrategicMap engineStrategicMap = Engine.StrategicMap;
            if (engineStrategicMap.SeatedPlayer == Player)
            {
                engineStrategicMap.SelectedArmy.Unselect();
            }

            Engine.StrategicMap.Players[Player].UpdateIncome();
        }

        return ExecuteResult.Done;
    }
}
