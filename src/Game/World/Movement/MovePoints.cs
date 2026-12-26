namespace Aow.Game.World.Movement;

/// <summary>
/// The numbers of the movement code that stand for no cost and no way. They stay numbers of the cost
/// tables and of the search, which add and compare them for each hexagon.
/// </summary>
public static class MovePoints
{
    /// <summary>The cost of a field that a unit does not enter, and the cost of a way that does not exist.</summary>
    public const sbyte Impassable = -1;

    /// <summary>The total of a field that the search has not reached.</summary>
    public const int Unreached = 16_777_215;
}
