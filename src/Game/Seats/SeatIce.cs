using System.Globalization;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Seats;

/// <summary>
/// Magic ice that the seat made. Its maker counts its days at the start of each own turn, and the seat knows only the
/// shortest time that the rules allow, because the number of a spell is a roll that no screen shows.
/// </summary>
/// <param name="MadeTurn">The own turn in which the seat made it or renewed it, or an earlier one when nobody looked in that turn.</param>
/// <param name="DaysRemaining">The count of the game at the last look. It only shows that somebody renewed the ice, and no text tells it.</param>
public readonly record struct SeatIce(MapCoordinate Place, int MadeTurn, int DaysRemaining)
{
    /// <summary>The ice of a spell and of a path of frost outlives the next turn of its maker. The turn after that is the first one that can melt it.</summary>
    private const int ShortestTime = 2;

    /// <summary>More days than any ice lasts.</summary>
    private const int LongestTime = 4;

    /// <summary>
    /// The record of ice that a unit with a path of frost stands on. It renews the ice at the start of the turn, before or
    /// after the count of that turn.
    /// </summary>
    public static SeatIce UnderFrostWalker(MapCoordinate place, int turn, int daysRemaining) => new(place, MadeTurn: Math.Min(turn, val2: turn + daysRemaining - ShortestTime), DaysRemaining: daysRemaining);

    /// <summary>How many own turns from this one the first turn is that can melt the ice.</summary>
    public int TurnsToMelt(int turn) => Math.Max(MadeTurn + ShortestTime - turn, val2: 1);

    /// <summary>Whether the ice is gone by now, for a field that the seat does not see.</summary>
    public bool IsOver(int turn) => turn > MadeTurn + LongestTime;
}

/// <summary>What ice does to an army that stands on it at the end of a day.</summary>
internal static class SeatIceRules
{
    /// <summary>
    /// The places in the army of the units that are lost when the ice under the group melts. Nobody is, when one of the
    /// group carries the others over water.
    /// </summary>
    public static IReadOnlyList<int> LostUnits(Army army, TroopSelection group)
        => army.Transporter(group) is { } carrier && StandsOnWater(carrier) ? [] : [.. army.Units.Index().Where(entry => group.Contains(entry.Item) && !StandsOnWater(entry.Item)).Select(static entry => entry.Index)];

    public static bool StandsOnWater(Troop troop) => troop.ValidTerrain(terrainType: TerrainType.Water.ToOriginal(), overlayType: MovementTables.FirstOverlay);

    /// <summary>The unit that freezes the water around the others when they move and keeps the ice under them, or null. A carried one does not.</summary>
    public static Troop? FindFrostWalker(Army army, TroopSelection units)
        => army.Transporter(units) is not null ? null : units.FirstOrDefault(static troop => troop.GetAbilityEnabled(AbilityId.PathOfFrost));

    /// <summary>The timer of magic ice on the field, or null. A player sees its glitter.</summary>
    public static FrozenWaterHexSprite? FindMagicIce(MapField field) => field.TryGetTerrain().IsFrozenWater ? field.FindOwnedHexSprite<FrozenWaterHexSprite>() : null;

    /// <summary>The ice under an army: natural or magic, when it can melt, and who is lost then. Empty for an army on other ground.</summary>
    public static string StandText(SeatScout scout, Army army)
    {
        MapCoordinate place = army.Location;
        SeatGround ground = scout.GroundAt(place);
        if (!ground.IsIce)
        {
            return "";
        }

        if (!ground.IsMagicIce)
        {
            return $" {SeatText.NaturalIce}";
        }

        TroopSelection all = TroopSelection.All(army);
        IReadOnlyList<int> lost = LostUnits(army, group: all);
        if (lost.Count == 0 || place.MapLevel != 0)
        {
            return $" {SeatText.MagicIce}{(lost.Count == 0 ? SeatText.HarmlessIce : SeatText.DeepIce)}";
        }

        string ice = FindFrostWalker(army, units: all) is { } walker
            ? Format(SeatText.FrostIce, walker.GetName(), scout.FindIceMeltDay(place) is { } day ? Format(SeatText.IceMeltDay, day) : SeatText.Tonight)
            : MeltText(scout, place: place);
        return $" {SeatText.MagicIce}{ice}. {LostText(army, lost: lost)}";
    }

    /// <summary>Why the group does not go this way, or null: a day of it ends on ice that can melt under the units.</summary>
    public static string? ProblemOf(SeatScout scout, Army army, TroopSelection group, SeatRoute route, SeatWalker walker)
        => route.FindUnsafeNight(walker) is var (place, nightCount)
            ? Format(SeatText.WayEndsOnIce, scout.Map.Day + nightCount, SeatView.PlaceText(place), MeltText(scout, place: place), LostText(army, lost: LostUnits(army, group: group)))
            : null;

    /// <summary>The same for the way of these units to a target, or null also without a way.</summary>
    /// <param name="entersTarget">Whether the units go into the place on the day when they get there, also with a fight.</param>
    public static string? ProblemOf(SeatScout scout, Army army, TroopSelection group, IReadOnlyList<SeatUnit> units, SeatTarget target, bool entersTarget)
    {
        SeatLand land = new(scout);
        SeatWalker walker = SeatWalker.Of(army, units: group);
        MapCoordinate source = army.Location;
        return land.FindRoute(source, walker: walker, isGoal: field => target.IsReached(scout, land: land, field: field, units: units)) is not { } route
            ? null
            : ProblemOf(scout, army: army, group: group, route: entersTarget && scout.FindSite(target.Site) is { } site ? land.WithEntry(route, walker: walker, fields: site.Fields) : route, walker: walker);
    }

    /// <summary>The same for a way to the field beside a target and the last step onto it.</summary>
    public static string? ApproachProblem(SeatScout scout, Army army, TroopSelection group, MapCoordinate target)
    {
        SeatLand land = new(scout);
        SeatWalker walker = SeatWalker.Of(army, units: group);
        MapCoordinate source = army.Location;
        return walker.IsSafeOnIce || land.FindRoute(source, walker: walker, isGoal: field => SeatScout.Distance(field, second: target) == 1 && (field == source || land.IsFree(field))) is not { } route
            ? null
            : ProblemOf(scout, army: army, group: group, route: land.WithEntry(route, walker: walker, fields: [target]), walker: walker);
    }

    /// <summary>When the magic ice of a field can melt.</summary>
    public static string MeltText(SeatScout scout, MapCoordinate place) => scout.FindIceMeltDay(place) is { } day ? Format(SeatText.IceMelts, Format(SeatText.IceMeltDay, day)) : SeatText.IceOfUnknownAge;

    public static string LostText(Army army, IReadOnlyList<int> lost) => lost.Count == army.Units.Count ? SeatText.AllDrown : Format(SeatText.UnitsDrown, string.Join(',', values: lost));

    private static string Format(string text, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, format: text, args: arguments);
}
