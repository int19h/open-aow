using Aow.Game.Magic.Spells;
using Aow.Game.World.Map;

namespace Aow.Game.Seats;

/// <summary>
/// The orders of a view that answer a danger: walls and units that are ready in time, spells and attacks on the armies
/// that come, and own armies that can be there. It names only what the same view offers.
/// </summary>
/// <param name="longestList">A danger names so many orders of one kind at most, in a view with little room.</param>
internal sealed class SeatAnswers(SeatScout scout, SeatTowns towns, SeatSpells spells, SeatArmies armies, int longestList)
{
    /// <summary>A danger names so many orders of one kind in any view.</summary>
    private const int LongestAnswerList = 3;

    private readonly SeatScout _scout = scout;
    private readonly SeatTowns _towns = towns;
    private readonly SeatSpells _spells = spells;
    private readonly SeatArmies _armies = armies;
    private readonly int _longestList = Math.Clamp(longestList, min: 1, max: LongestAnswerList);
    private readonly List<SeatOffer> _offers = [];

    /// <summary>The orders that a text names and that perhaps no other line does.</summary>
    public IReadOnlyList<SeatOffer> Offers => _offers;

    /// <param name="fields">The fields where the units in danger stand.</param>
    /// <param name="town">The own town that is in danger, or null for a field.</param>
    /// <param name="threats">The armies that can be there.</param>
    public string Text(IReadOnlyList<MapCoordinate> fields, int? town, IReadOnlyList<SeatContact> threats)
    {
        SeatRelief[] reliefs = [.. _armies.Reliefs.Where(relief => relief.Town == town).OrderBy(static relief => relief.DayCount).Take(_longestList)];
        _offers.AddRange(reliefs.Select(static relief => relief.Offer));
        string[] orders =
        [
            .. _armies.Offers.OfType<SeatAttackOffer>().Where(attack => IsThreat(attack.Prey.Contact)).Take(_longestList).Select(static attack => attack.Handle),
            .. _spells.Offers.OfType<SeatCastOffer>().Where(cast => IsThreat(cast.Target?.Contact) || HelpsCaster(cast)).Take(_longestList).Select(static cast => $"{cast.Handle} {cast.SpellName}"),
            .. reliefs.Select(static relief => SeatView.Line($"{relief.Offer.Handle} {relief.DayCount}d")),
            .. town is { } number ? _towns.DefensesOf(number, days: SeatDangers.SumDays, longestList: _longestList) : [],
        ];
        return orders.Length == 0 ? "" : $" Against it: {string.Join(", ", values: orders)}.";

        // A hero who is in danger himself can bring a unit to him or leave.
        bool HelpsCaster(SeatCastOffer cast)
            => _scout.Map.Engine.GamePack.SpellControl[SpellId.FromInt32(cast.Spell)].Purpose is SpellPurpose.Summon or SpellPurpose.Escape or SpellPurpose.Retreat
                && SeatSpells.FindCaster(_scout, hero: cast.Caster) is { } caster && fields.Contains(caster.Location);

        bool IsThreat(int? contact) => contact is not null && threats.Any(threat => threat.Number == contact);
    }
}
