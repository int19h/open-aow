using Aow.Game.Magic.Abilities;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Seats;

/// <summary>
/// For each town that the seat can take: which own armies can be in it, on which day, and how strong each is against the
/// units that the seat knows inside. It reads the land once, and an army that is later than another one and not
/// stronger is left out.
/// </summary>
internal sealed class SeatTownReach
{
    /// <summary>A longer way is no way of this list.</summary>
    private const int LongestWay = 12;

    private const int LongestArmyList = 3;

    /// <summary>A later army comes into the list when it is stronger by this factor.</summary>
    private const double StrongerFactor = 1.25;

    private readonly SeatScout _scout;
    private readonly Dictionary<int, List<Arrival>> _arrivals = [];

    public SeatTownReach(SeatScout scout, SeatLand land)
    {
        _scout = scout;
        SeatSite[] towns = [.. scout.Sites.Where(site => site.Kind == SeatSiteKind.Town && SeatArmies.IsInteresting(scout, site: site))];
        Dictionary<MapCoordinate, List<Goal>> goals = FindGoals(towns, land: land);
        if (goals.Count == 0)
        {
            return;
        }

        foreach (Army army in scout.Player.Armies.Where(static army => army.FindArmyHexSprite() is not null).OrderBy(static army => SeatGroup.Of(army).Number))
        {
            AddArmy(army, land: land, goals: goals, townCount: towns.Length);
        }
    }

    /// <summary>The count of the nights until the first own army can be in the town, or null when none has a way.</summary>
    public int? FirstNightCount(SeatSite town) => _arrivals.TryGetValue(town.Number, out List<Arrival>? arrivals) ? arrivals.Min(static arrival => arrival.NightCount) : null;

    /// <summary>The armies for the town, the soonest first, with the goal that sends each one.</summary>
    public (string Text, IReadOnlyList<SeatOffer> Offers) Read(SeatSite town)
    {
        if (!_arrivals.TryGetValue(town.Number, out List<Arrival>? arrivals))
        {
            return (SeatView.Line($" No army of yours has a way there within {LongestWay} days."), []);
        }

        SeatContact[] guards = [.. _scout.Contacts.Where(contact => !contact.HasLeft && town.Fields.Contains(contact.Place))];
        double guardStrength = SeatDangers.StrengthOf(guards);
        List<Arrival> chosen = [];
        double strongest = 0;
        foreach (Arrival arrival in arrivals.OrderBy(static arrival => arrival.NightCount).ThenBy(static arrival => arrival.Group.Number))
        {
            if (arrival.HasLeader || arrival.Strength > strongest * StrongerFactor)
            {
                chosen.Add(arrival);
                strongest = Math.Max(strongest, val2: arrival.Strength);
            }
        }

        List<string> texts = [];
        List<SeatOffer> offers = [];
        SeatTarget target = new(SeatView.Line($"P{town.Number} {town.Name}"), Place: town.Place, Site: town.Number, IsOwnerKnown: town.IsOwnerKnown, Owner: town.Owner);
        foreach (Arrival arrival in chosen.Index().OrderByDescending(static entry => entry.Item.HasLeader).ThenBy(static entry => entry.Index).Take(LongestArmyList).OrderBy(static entry => entry.Index).Select(static entry => entry.Item))
        {
            string handle = SeatView.Line($"{arrival.Group.Name}.{SeatGoals.WordOf(SeatGoalKind.Take)}.P{town.Number}{(arrival.NeedsRisk ? SeatArmies.RiskEnd : "")}");
            string day = arrival.NightCount == 0 ? "today" : SeatView.Line($"day {_scout.Map.Day + arrival.NightCount}");
            string strength = guards.Length == 0 ? "" : $", {SeatDangers.WordForOwn(arrival.Strength / Math.Max(guardStrength, val2: 1))}";
            bool isHeldUp = town is { HasWalls: true, IsGuarded: true } && !arrival.PassesWalls;
            texts.Add($"{handle} {day}{(arrival.NeedsRisk ? $", {SeatText.NightOnIce}" : "")}{(arrival.HasLeader ? " with your leader" : "")}{strength}{(isHeldUp ? $", {SeatText.NobodyPassesWalls}" : "")}");
            offers.Add(new SeatGoalOffer(handle, subject: arrival.Group.Name, goal: SeatGoalKind.Take, target: target, unitCount: SeatGoals.CountInside(_scout, target: target), units: arrival.Group.Units, takesIceRisk: arrival.NeedsRisk));
        }

        return ($" {string.Join("; ", values: texts)}", offers);
    }

    // The fields where a way to a town ends, with the field of the town that the units enter from there.
    private static Dictionary<MapCoordinate, List<Goal>> FindGoals(IReadOnlyList<SeatSite> towns, SeatLand land)
    {
        Dictionary<MapCoordinate, List<Goal>> goals = [];
        foreach (SeatSite town in towns)
        {
            foreach (MapCoordinate entry in town.Fields.Where(land.IsOnMap))
            {
                foreach (MapCoordinate field in land.NeighborsOf(entry).Where(field => !town.Fields.Contains(field)))
                {
                    if (!goals.TryGetValue(field, out List<Goal>? values))
                    {
                        goals.Add(field, value: values = []);
                    }

                    values.Add(new Goal(town.Number, Entry: entry));
                }
            }
        }

        return goals;
    }

    private void AddArmy(Army army, SeatLand land, Dictionary<MapCoordinate, List<Goal>> goals, int townCount)
    {
        SeatWalker walker = SeatWalker.Of(army, units: TroopSelection.All(army));
        if (walker.PointsEachDay <= 0)
        {
            return;
        }

        Dictionary<int, Way> ways = [];
        int longestCost = 0;
        land.Search(army.Location, walker: walker, maximumCost: walker.PointsEachDay * LongestWay, ignoresArmies: false, visit: (field, cost) =>
        {
            foreach (Goal goal in goals.GetValueOrDefault(field) ?? [])
            {
                int entryCost = land.EntryCost(walker, field: goal.Entry);
                if (entryCost != MovePoints.Impassable && (!ways.TryGetValue(goal.Town, out Way known) || cost + entryCost < known.Cost))
                {
                    ways[goal.Town] = new Way(field, Entry: goal.Entry, EntryCost: entryCost, Cost: cost + entryCost);
                    longestCost = Math.Max(longestCost, val2: cost + entryCost);
                }
            }

            return ways.Count < townCount || cost < longestCost;
        });
        double strength = (double)army.Units.Sum(static troop => troop.GetHitPoints()) * army.Units.Sum(static troop => troop.GetAttack());
        foreach ((int town, Way way) in ways.OrderBy(static entry => entry.Key))
        {
            // The last step is a fight, so the day before it ends beside the town.
            SeatRoute toField = land.RouteTo(way.Field), route = toField with { Steps = [.. toField.Steps, new SeatRouteStep(way.Entry, Cost: way.EntryCost, IsOccupied: false)] };
            bool needsRisk = route.FindUnsafeNight(walker) is not null;
            if (route.Plan(needsRisk ? walker.TakingIceRisk() : walker) is not { } plan)
            {
                continue;
            }

            if (!_arrivals.TryGetValue(town, out List<Arrival>? arrivals))
            {
                _arrivals.Add(town, value: arrivals = []);
            }

            arrivals.Add(new Arrival(SeatGroup.Of(army), nightCount: plan.NightCount, needsRisk: needsRisk, strength: strength, hasLeader: army.Units.Any(troop => troop == _scout.Player.Leader), passesWalls: army.Units.Any(PassesWalls)));
        }
    }

    // What lets a fast battle go on at a wall (FastBattle.ValidateWallBreaching). Nobody knows yet what a hero casts there, so a hero who casts counts.
    private static bool PassesWalls(Troop troop)
        => troop.GetWallCombatFeatures() != Combat.WallCombatFeatures.None || troop.GetAbilityEnabled(AbilityId.SpellCasting)
            || troop.AvailableAbilities.Any(ability => troop.GetAbilityEnabled(ability.AbilityId) && ability.GetCombatMode(troop) is Combat.CombatMode.MediumRange or Combat.CombatMode.LongRange);

    private readonly record struct Goal(int Town, MapCoordinate Entry);

    /// <param name="Cost">The cost of the whole way with the step into the town.</param>
    private readonly record struct Way(MapCoordinate Field, MapCoordinate Entry, int EntryCost, int Cost);

    private sealed class Arrival(SeatGroup group, int nightCount, bool needsRisk, double strength, bool hasLeader, bool passesWalls)
    {
        public SeatGroup Group => group;

        public int NightCount => nightCount;

        /// <summary>Whether a day of the way ends on ice that can melt under the units.</summary>
        public bool NeedsRisk => needsRisk;

        public double Strength => strength;

        public bool HasLeader => hasLeader;

        public bool PassesWalls => passesWalls;
    }
}
