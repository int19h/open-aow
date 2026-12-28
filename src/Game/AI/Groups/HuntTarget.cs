using Aow.Game.Magic.Abilities;
using Aow.Game.Units;

namespace Aow.Game.AI.Groups;

/// <summary>
/// A unit that a hunt group hunts. A load knows only its id until the units of the map are in play. The id of a unit
/// that was gone before the save finds no troop. It stays, and the next save writes it again, until the group forgets
/// the target.
/// </summary>
public sealed class HuntTarget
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
}
