namespace Aow.Game.World.Map;

/// <summary>A hex column and row, without a map level. A position with a level is a
/// <see cref="MapCoordinate"/>.</summary>
public readonly record struct HexPosition(int X, int Y);
