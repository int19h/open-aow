namespace Aow.Game.World.Map;

/// <summary>
/// An object on the map that joins two fields which are not neighbors, for example a cave or a teleporter. The path
/// search uses the same pairs through <c>MoveExclusive</c>.
/// </summary>
internal interface IFieldLink
{
    /// <summary>The ways of this object. A way goes from the first field to the second one only.</summary>
    IReadOnlyList<FieldLink> Links { get; }
}

/// <summary>A way between two fields.</summary>
/// <param name="IsFree">Whether the way costs no movement. Another way costs what the field at its end costs.</param>
public readonly record struct FieldLink(MapCoordinate Source, MapCoordinate Target, bool IsFree);
