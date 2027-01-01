using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Seats;

/// <summary>Which foreign armies can attack a field before the seat has its next turn, as far as the seat knows.</summary>
internal sealed class SeatDangers
{
    /// <summary>About the walk of one day. A foot soldier has 26 points, a rider has more, and a field of easy ground costs 3 or 4.</summary>
    private const int UnseenRadius = 10;

    /// <summary>A hostile army counts as near for this many days after the sighting. Its range grows each day.</summary>
    private const int LongestMemory = 3;

    private const int LongestThreatList = 4;

    private readonly SeatScout _scout;
    private readonly SeatLand _land;
    private readonly SortedSet<int> _namedContacts = [];
    private readonly Dictionary<MapCoordinate, List<SeatContact>> _threats = [];

    public SeatDangers(SeatScout scout, SeatLand land)
    {
        _scout = scout;
        _land = land;
        foreach (SeatContact contact in scout.Contacts.Where(contact => scout.IsHostile(contact.Player) && scout.Map.Day - contact.SeenDay <= LongestMemory))
        {
            // An army that the seat saw some days ago had more time.
            SeatWalker walker = SeatWalker.Of(contact);
            int range = walker.PointsEachDay * (scout.Map.Day - contact.SeenDay + 1);
            land.Search(contact.Place, walker: walker, maximumCost: range, ignoresArmies: true, visit: (field, _) =>
            {
                if (!_threats.TryGetValue(field, out List<SeatContact>? threats))
                {
                    _threats.Add(field, value: threats = []);
                }

                threats.Add(contact);
                return true;
            });
        }
    }

    /// <summary>The foreign armies that the texts name.</summary>
    public IReadOnlySet<int> NamedContacts => _namedContacts;

    /// <summary>Starts a new draft of the view. Nothing of the older one counts.</summary>
    public void ForgetNames() => _namedContacts.Clear();

    /// <summary>The armies that can attack an army or a town here, or an empty text. An attack on any field of an own town is one on all of it.</summary>
    public string ReachText(MapCoordinate place)
    {
        IReadOnlyList<MapCoordinate> fields = _scout.Sites.FirstOrDefault(site => site.Owner == _scout.Seat.Index && site.Fields.Contains(place))?.Fields ?? [place];
        SeatContact[] threats = [.. fields.SelectMany(field => _threats.GetValueOrDefault(field) ?? []).DistinctBy(static contact => contact.Number).OrderBy(static contact => contact.Number)];
        if (threats.Length == 0)
        {
            return "";
        }

        List<string> names = [];
        foreach (SeatContact contact in threats.Take(LongestThreatList))
        {
            _ = _namedContacts.Add(contact.Number);
            names.Add(contact.IsSeen ? SeatView.Line($"E{contact.Number}") : SeatView.Line($"E{contact.Number}(d{contact.SeenDay})"));
        }

        if (threats.Length > LongestThreatList)
        {
            names.Add(SeatView.Line($"+{threats.Length - LongestThreatList}"));
        }

        return $", reach {string.Join(' ', values: names)}";
    }

    /// <summary>The same with the count of the fields near by that the seat does not see.</summary>
    public string Text(MapCoordinate place)
    {
        int unseenCount = CountUnseen(place);
        return $"{ReachText(place)}{(unseenCount == 0 ? "" : SeatView.Line($", unseen {unseenCount}"))}";
    }

    private int CountUnseen(MapCoordinate place)
    {
        int result = 0;
        HexNumberWalkData walk = new(place.X, place.Y, radius: 0);
        while (walk.Radius <= UnseenRadius)
        {
            MapCoordinate field = new(walk.X, Y: walk.Y, MapLevel: place.MapLevel);
            result += _land.IsOnMap(field) && !_scout.IsSeen(field) ? 1 : 0;
            walk.Advance();
        }

        return result;
    }
}
