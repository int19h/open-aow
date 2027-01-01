using System.Text.Json.Serialization;
using Aow.Game.Units;

namespace Aow.Game.Seats;

/// <summary>A unit of a view: its id in the game and the name that the view shows.</summary>
public readonly record struct SeatUnit(int Id, string Name);

/// <summary>
/// Units that the seat follows as one group. Only the units make the group, so it is the same one in another army
/// object, on another field, after a battle and after a load. An army, a journey and a goal of several days name their
/// units with it, and nothing else of the game tells two groups apart. The group keeps a copy of the list, so a caller
/// who changes its own list later changes no group.
/// </summary>
public sealed record SeatGroup(IReadOnlyList<SeatUnit> Units)
{
    public IReadOnlyList<SeatUnit> Units { get; } = [.. Units];

    /// <summary>The id of the oldest unit. Two groups without a common unit never have the same one.</summary>
    [JsonIgnore]
    public int Number => Units.Min(static unit => unit.Id);

    /// <summary>The name in a view. It stays while the oldest unit lives, whatever else joins or leaves the group.</summary>
    [JsonIgnore]
    public string Name => SeatView.Line($"A{Number}");

    /// <summary>The part of the group that is in the army.</summary>
    public SeatGroup Within(Army army) => new([.. Units.Where(unit => army.Units.FindId(unit.Id) is not null)]);

    public static SeatGroup Of(Army army) => new([.. army.Units.Select(static troop => new SeatUnit(troop.UnitId, Name: troop.GetName()))]);

    public int CountShared(SeatGroup other) => Units.Count(other.Includes);

    public bool Includes(SeatUnit unit) => Units.Any(own => own.Id == unit.Id);

    public bool IsSame(SeatGroup other) => Units.Count == other.Units.Count && CountShared(other) == Units.Count;

    /// <summary>Whether all of the units stand in this army.</summary>
    public bool IsIn(Army army) => Units.All(unit => army.Units.FindId(unit.Id) is not null);

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatGroup does not support identity hashing on the game thread (issue 417).");
}
