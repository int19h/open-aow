using System.Text.Json.Serialization;

namespace Aow.Game.Seats;

/// <summary>What kind of reason holds units up. The text beside it has the facts.</summary>
public enum SeatStopKind
{
    /// <summary>A reason that none of the others names.</summary>
    [JsonStringEnumMemberName("other")]
    Other,

    /// <summary>An army that the seat did not know came near.</summary>
    [JsonStringEnumMemberName("enemy")]
    EnemyNear,

    [JsonStringEnumMemberName("apart")]
    UnitsApart,

    /// <summary>An army or a hazard is on the only way.</summary>
    [JsonStringEnumMemberName("blocked")]
    WayBlocked,

    [JsonStringEnumMemberName("longer")]
    WayLonger,

    /// <summary>No way over known land leads there, whoever stands on it.</summary>
    [JsonStringEnumMemberName("no-way")]
    NoWay,

    [JsonStringEnumMemberName("new-owner")]
    NewOwner,

    /// <summary>The seat does not fight the owner.</summary>
    [JsonStringEnumMemberName("treaty")]
    Treaty,

    /// <summary>The place itself is not there anymore, or nothing of it is left to take.</summary>
    [JsonStringEnumMemberName("gone")]
    PlaceGone,

    /// <summary>The army that the units attack is not there anymore.</summary>
    [JsonStringEnumMemberName("moved")]
    PreyGone,

    /// <summary>A day of the way ends on magic ice that can melt under the units.</summary>
    [JsonStringEnumMemberName("ice")]
    Ice,

    /// <summary>More units stand there than the view showed.</summary>
    [JsonStringEnumMemberName("stronger")]
    Stronger,

    /// <summary>No unit of the group breaks the wall, gets over it or hits somebody behind it.</summary>
    [JsonStringEnumMemberName("wall")]
    Wall,

    [JsonStringEnumMemberName("no-winner")]
    BattleWithoutWinner,

    [JsonStringEnumMemberName("movement")]
    Movement,

    [JsonStringEnumMemberName("explored")]
    NothingToExplore,
}

/// <summary>Why units do not go on.</summary>
/// <param name="Contact">The number of the army that stopped them, or null for another reason.</param>
internal readonly record struct SeatStop(SeatStopKind Kind, string Text, int? Contact = null);

internal static class SeatStopKindExtensions
{
    extension(SeatStopKind kind)
    {
        /// <summary>Whether waiting does not change it, so a goal ends at once.</summary>
        public bool IsPermanent => kind is SeatStopKind.NoWay or SeatStopKind.Treaty or SeatStopKind.PlaceGone or SeatStopKind.Wall or SeatStopKind.NothingToExplore;

        /// <summary>Whether the stop only asks the seat. The next end of the turn goes on past it, so it never holds a goal up for days.</summary>
        public bool IsQuestion => kind is SeatStopKind.EnemyNear or SeatStopKind.Stronger or SeatStopKind.NewOwner;
    }
}
