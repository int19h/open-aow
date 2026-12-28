using Aow.Game.Magic.Abilities;
using Aow.Game.Units;

namespace Aow.Game.AI.Groups;

/// <summary>
/// A unit that a hunt group hunts. A load knows only its id until the units of the map are in play. The id of a unit
/// that was gone before the save finds no troop. It stays, and the next save writes it again, until the group forgets
/// the target.
/// </summary>
public readonly record struct HuntTarget
{
    private readonly int _storedUnitId;

    public HuntTarget(Troop troop)
    {
        Troop = troop;
        _storedUnitId = troop.UnitId;
    }

    internal HuntTarget(int storedUnitId) => _storedUnitId = storedUnitId;

    public Troop? Troop { get; }

    /// <summary>The troop while the map has it, and null for a unit that is gone.</summary>
    public Troop? LiveTroop => Troop is { IsInUnitControl: true } ? Troop : null;

    /// <summary>The id that a save writes for this target.</summary>
    internal int UnitId => Troop?.UnitId ?? _storedUnitId;

    /// <summary>This target with the troop that its stored id names.</summary>
    internal HuntTarget Resolve(UnitControl unitControl)
        => Troop is null && unitControl.FindUnit(_storedUnitId) is { } troop ? new HuntTarget(troop) : this;

    // Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
    public bool Equals(HuntTarget other)
        => throw new NotSupportedException("HuntTarget does not support value equality or identity hashing (issue 417).");

    public override int GetHashCode()
        => throw new NotSupportedException("HuntTarget does not support identity hashing on the game thread (issue 417).");
}
