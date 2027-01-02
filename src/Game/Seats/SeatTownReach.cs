using Aow.Game.Magic.Abilities;
using Aow.Game.Units;
using Aow.Game.World.Map;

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
        Dictionary<MapCoordinate, List<SeatSite>> goals = FindGoals(towns, land: land);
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

    /// <summary>What the line of the town is good for. A town that an army can win matters most, and one without an army for it least.</summary>
    public SeatUse UseOf(SeatSite town)
        => !_arrivals.TryGetValue(town.Number, out List<Arrival>? arrivals)
            ? SeatUse.FarTown
            : SeatDangers.IsEqualOrStronger(arrivals.Max(static arrival => arrival.Strength), other: SeatDangers.StrengthOf(GuardsOf(town))) ? SeatUse.OpenTown : SeatUse.StrongTown;

    private SeatContact[] GuardsOf(SeatSite town) => [.. _scout.Contacts.Where(contact => !contact.HasLeft && town.Fields.Contains(contact.Place))];

    /// <summary>The armies for the town, the soonest first, with the goal that sends each one.</summary>
    public (string Text, IReadOnlyList<SeatOffer> Offers) Read(SeatSite town)
    {
        if (!_arrivals.TryGetValue(town.Number, out List<Arrival>? arrivals))
        {
            return (SeatView.Line($" No army of yours has a way there within {LongestWay} days."), []);
        }

        SeatContact[] guards = GuardsOf(town);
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
        SeatTarget target = TargetOf(town);
        foreach (Arrival arrival in chosen.Index().OrderByDescending(static entry => entry.Item.HasLeader).ThenBy(static entry => entry.Index).Take(LongestArmyList).OrderBy(static entry => entry.Index).Select(static entry => entry.Item))
        {
            string strength = guards.Length == 0 ? "" : $", {SeatDangers.WordForOwn(arrival.Strength / Math.Max(guardStrength, val2: 1))}";
            bool isHeldUp = town is { HasWalls: true, IsGuarded: true } && !arrival.PassesWalls;
            foreach ((int nightCount, bool needsRisk) in arrival.Ways)
            {
                string handle = SeatView.Line($"{arrival.Group.Name}.{SeatGoals.WordOf(SeatGoalKind.Take)}.P{town.Number}{(needsRisk ? SeatArmies.RiskEnd : "")}");
                string day = nightCount == 0 ? "today" : SeatView.Line($"day {_scout.Map.Day + nightCount}");
                texts.Add($"{handle} {day}{(needsRisk ? $", {SeatText.NightOnIce}" : "")}{(arrival.HasLeader ? " with your leader" : "")}{strength}{(isHeldUp ? $", {SeatText.NobodyPassesWalls}" : "")}");
                offers.Add(new SeatGoalOffer(handle, subject: arrival.Group.Name, goal: SeatGoalKind.Take, target: target, unitCount: SeatGoals.CountInside(_scout, target: target), units: arrival.Group.Units, takesIceRisk: needsRisk));
            }
        }

        return ($" {string.Join("; ", values: texts)}", offers);
    }

    // The fields where a way to a town can end: the place itself, or a field beside it.
    private static Dictionary<MapCoordinate, List<SeatSite>> FindGoals(IReadOnlyList<SeatSite> towns, SeatLand land)
    {
        Dictionary<MapCoordinate, List<SeatSite>> goals = [];
        foreach (SeatSite town in towns)
        {
            foreach (MapCoordinate field in town.Fields.Where(land.IsOnMap).SelectMany(land.NeighborsOf).Append(town.Place).Distinct())
            {
                if (!goals.TryGetValue(field, out List<SeatSite>? values))
                {
                    goals.Add(field, value: values = []);
                }

                values.Add(town);
            }
        }

        return goals;
    }

    // One search finds the cheapest way to each town. The goal to take the town looks for the same way when it runs.
    private void AddArmy(Army army, SeatLand land, Dictionary<MapCoordinate, List<SeatSite>> goals, int townCount)
    {
        SeatWalker walker = land.WalkerOf(army);
        if (walker.PointsEachDay <= 0)
        {
            return;
        }

        SeatGroup group = SeatGroup.Of(army);
        Dictionary<int, SeatWayEnd> ends = [];
        SortedDictionary<int, SeatRoute> routes = [];
        land.Search(army.Location, walker: walker, maximumCost: walker.PointsEachDay * LongestWay, ignoresArmies: false, visit: (field, _) =>
        {
            foreach (SeatSite town in goals.GetValueOrDefault(field) ?? [])
            {
                if (!ends.TryGetValue(town.Number, out SeatWayEnd? end))
                {
                    ends.Add(town.Number, value: end = SeatWayEnd.At(_scout, land: land, target: TargetOf(town), units: group.Units, walker: walker, isTaken: true));
                }

                if (!routes.ContainsKey(town.Number) && end.IsEnd(field))
                {
                    routes.Add(town.Number, value: land.RouteTo(field));
                }
            }

            return routes.Count < townCount;
        });
        double strength = (double)army.Units.Sum(static troop => troop.GetHitPoints()) * army.Units.Sum(static troop => troop.GetAttack());
        foreach ((int town, SeatRoute route) in routes)
        {
            (int NightCount, bool NeedsRisk)[] ways = [.. (land.FindWay(army.Location, walker: walker, end: ends[town], cheapest: route)?.Choices ?? [])
                .Select(way => (NightCount: way.Plan(walker)?.NightCount ?? int.MaxValue, way.NeedsRisk))];
            if (ways is not [.., { NightCount: <= LongestWay }])
            {
                continue;
            }

            if (!_arrivals.TryGetValue(town, out List<Arrival>? arrivals))
            {
                _arrivals.Add(town, value: arrivals = []);
            }

            arrivals.Add(new Arrival(group, ways: ways, strength: strength, hasLeader: army.Units.Any(troop => troop == _scout.Player.Leader), passesWalls: army.Units.Any(PassesWalls)));
        }
    }

    private static SeatTarget TargetOf(SeatSite town) => new(SeatView.Line($"P{town.Number} {town.Name}"), Place: town.Place, Site: town.Number, IsOwnerKnown: town.IsOwnerKnown, Owner: town.Owner);

    // What lets a fast battle go on at a wall (FastBattle.ValidateWallBreaching). Nobody knows yet what a hero casts there, so a hero who casts counts.
    private static bool PassesWalls(Troop troop)
        => troop.GetWallCombatFeatures() != Combat.WallCombatFeatures.None || troop.GetAbilityEnabled(AbilityId.SpellCasting)
            || troop.AvailableAbilities.Any(ability => troop.GetAbilityEnabled(ability.AbilityId) && ability.GetCombatMode(troop) is Combat.CombatMode.MediumRange or Combat.CombatMode.LongRange);

    private sealed class Arrival(SeatGroup group, IReadOnlyList<(int NightCount, bool NeedsRisk)> ways, double strength, bool hasLeader, bool passesWalls)
    {
        public SeatGroup Group => group;

        /// <summary>The nights before the arrival, and whether one of them is on ice that can melt under the units. A sooner way with that risk comes second.</summary>
        public IReadOnlyList<(int NightCount, bool NeedsRisk)> Ways => ways;

        public int NightCount => ways[0].NightCount;

        public double Strength => strength;

        public bool HasLeader => hasLeader;

        public bool PassesWalls => passesWalls;
    }
}
