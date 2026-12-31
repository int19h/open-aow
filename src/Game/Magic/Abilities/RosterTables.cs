
using Aow.Game.Combat;
using Aow.Game.Session;
using Aow.Game.Units;

using Aow.Game.World.Map;

namespace Aow.Game.Magic.Abilities;

internal static class RosterTables
{
    // The number of the original for a unit that is not worth building. The callers that add or sort the priority
    // compute with it.
    internal const int NoPriority = -1;

    // PlayerC.PAS:2511. A unit is considered only when the relation is at least this.
    private const int MinimumBuildRelation = 50;

    // PlayerC.PAS:2517. Weight of one level in the build priority, beside the weight of a move.
    private const int PriorityPerLevel = 100;
    private const int PriorityPerMove = 10;

    // PlayerC.PAS:2518. Javelins, and the later bonus for a magic strike after the day below.
    private const int JavelinPriority = 100;
    private const int PhysicalImmunityPriority = 150;
    private const int LateMagicStrikeDay = 20;
    private const int LateMagicStrikePriority = 100;

    // PlayerC.PAS:2527. Flying, climbing, passing a wall, hurling or crushing.
    private const int MobilityPriority = 100;

    // Null when the computer player does not build the unit.
    internal static int? GetUnitIndexAIPriority(int unitIndex, PlayerId? player, int relation, GameEngine engine)
    {
        GamePack gamePack = engine.GamePack;
        UnitResource? resource = gamePack.UnitResources.GetUnitResourceOrNull(unitIndex);
        int? result;
        if (resource is not null && resource.TransportCapacity == 0)
        {
            int relationValue;
            if (player != PlayerId.Independent)
            {
                if (resource.Race is { } race)
                {
                    relationValue = engine.StrategicMap.Races.GetRace(race).GetPlayerRelationValue(player);
                }
                else
                {
                    Player relationPlayer = engine.StrategicMap.Players[player];
                    Alignment alignment = gamePack.RaceResources.GetRaceResource(relationPlayer.PlayerRace).Alignment;
                    relationValue = AlignmentTables.AlignmentStatusValues[(int)resource.Alignment][(int)alignment];
                }
            }
            else
            {
                Alignment independentAlignment = AbilityRules.IndependentRelationToAlignment(relation, engine: engine);
                relationValue = AlignmentTables.AlignmentStatusValues[(int)resource.Alignment][(int)independentAlignment];
            }

            if (relationValue >= MinimumBuildRelation)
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
                    result = (unit.GetStrengthMax(AbilityRules.AllDamageTypes & ~DamageTypes.Wall) / 100) + (resource.Level * PriorityPerLevel) + (resource.Moves * PriorityPerMove) + (relationValue / 2);
                    AbilitySet abilities = resource.Abilities[(int)Unit.Rank.None].OwnAbilities;
                    if (abilities.Contains(AbilityId.ShootJavelin) || abilities.Contains(AbilityId.ShootBlackJavelin))
                    {
                        result += JavelinPriority;
                    }

                    if (abilities.Contains(AbilityId.PhysicalImmunity))
                    {
                        result += PhysicalImmunityPriority;
                    }

                    StrategicMap? strategicMap = engine.StrategicMapOrNull;
                    if (strategicMap is not null && strategicMap.Day > LateMagicStrikeDay
                        && (abilities.Contains(AbilityId.MagicStrike) || abilities.Contains(AbilityId.HolyStrike) || abilities.Contains(AbilityId.DeathStrike)
                            || abilities.Contains(AbilityId.MagicBolts) || abilities.Contains(AbilityId.BlackBreath) || abilities.Contains(AbilityId.DivineBreath)))
                    {
                        result += LateMagicStrikePriority;
                    }

                    if (abilities.Contains(AbilityId.Flying) || abilities.Contains(AbilityId.WallClimbing) || abilities.Contains(AbilityId.PassWall)
                        || abilities.Contains(AbilityId.HurlBoulder) || abilities.Contains(AbilityId.FireCannon)
                        || (abilities.Contains(AbilityId.WallCrushing) && abilities.Contains(AbilityId.Strike)))
                    {
                        result += MobilityPriority;
                    }

                    if (abilities.Contains(AbilityId.SelfDestruct))
                    {
                        result /= 2;
                    }
                }
                else
                {
                    result = null;
                }

                defaultUnit.Dispose();
                unit.Dispose();
            }
            else
            {
                return null;
            }
        }
        else
        {
            return null;
        }

        return result;
    }

    internal static HeroTypes AllHeroTypes { get; } = HeroTypes.Hero | HeroTypes.Leader | HeroTypes.HeroLeader | HeroTypes.Merchant;

}
