
using Aow.Game.Combat;
using Aow.Game.Session;
using Aow.Game.Units;

using Aow.Game.World.Map;

namespace Aow.Game.Magic.Abilities;

internal static class RosterTables
{

    internal static int GetUnitIndexAIPriority(int unitIndex, PlayerId? player, int relation, GameEngine engine)
    {
        GamePack gamePack = engine.GamePack;
        UnitResource? resource = gamePack.UnitResources.GetUnitResourceOrNull(unitIndex);
        int result;
        if (resource is not null && resource.GetTransportCapacity() == 0)
        {
            int relationValue;
            if (player != PlayerId.Independent)
            {
                if (resource.Race != -1)
                {
                    relationValue = engine.StrategicMap.Races.GetRace(resource.Race).GetPlayerRelationValue(player);
                }
                else
                {
                    Player relationPlayer = engine.StrategicMap.Players.GetPlayers(player);
                    Alignment alignment = gamePack.RaceResources.GetRaceResource(relationPlayer.PlayerRace).Alignment;
                    relationValue = AlignmentTables.AlignmentStatusValues[(int)resource.Alignment][(int)alignment];
                }
            }
            else
            {
                Alignment independentAlignment = AbilityRules.IndependentRelationToAlignment(relation, engine: engine);
                relationValue = AlignmentTables.AlignmentStatusValues[(int)resource.Alignment][(int)independentAlignment];
            }

            if (relationValue >= 50)
            {
                Unit unit = new(null)
                {
                    Holder = engine
                };
                unit.SetUnitResource(resource);
                HypotheticalUnit defaultUnit = new(null) { Holder = engine };
                defaultUnit.MakeDefaultLevelUnit(1);
                if (unit.GetCombatValue(defaultUnit, mode: 0) > 0)
                {
                    result = (unit.GetStrengthMax(AbilityRules.AllDamageTypes & ~DamageTypes.Wall) / 100) + (resource.Level * 100) + (resource.Moves * 10) + (relationValue / 2);
                    AbilitySet abilities = resource.Abilities[(int)Unit.Rank.None].OwnAbilities;
                    if (abilities.Contains(AbilityId.ShootJavelin) || abilities.Contains(AbilityId.ShootBlackJavelin))
                    {
                        result += 100;
                    }

                    if (abilities.Contains(AbilityId.PhysicalImmunity))
                    {
                        result += 150;
                    }

                    StrategicMap? strategicMap = engine.StrategicMapOrNull;
                    if (strategicMap is not null && strategicMap.Day > 20
                        && (abilities.Contains(AbilityId.MagicStrike) || abilities.Contains(AbilityId.HolyStrike) || abilities.Contains(AbilityId.DeathStrike)
                            || abilities.Contains(AbilityId.MagicBolts) || abilities.Contains(AbilityId.BlackBreath) || abilities.Contains(AbilityId.DivineBreath)))
                    {
                        result += 100;
                    }

                    if (abilities.Contains(AbilityId.Flying) || abilities.Contains(AbilityId.WallClimbing) || abilities.Contains(AbilityId.PassWall)
                        || abilities.Contains(AbilityId.HurlBoulder) || abilities.Contains(AbilityId.FireCannon)
                        || (abilities.Contains(AbilityId.WallCrushing) && abilities.Contains(AbilityId.Strike)))
                    {
                        result += 100;
                    }

                    if (abilities.Contains(AbilityId.SelfDestruct))
                    {
                        result /= 2;
                    }
                }
                else
                {
                    result = -1;
                }

                defaultUnit.Dispose();
                unit.Dispose();
            }
            else
            {
                return -1;
            }
        }
        else
        {
            return -1;
        }

        return result;
    }

    internal static HeroTypes AllHeroTypes { get; } = HeroTypes.Hero | HeroTypes.Leader | HeroTypes.HeroLeader | HeroTypes.Merchant;

}
