// Translated from HSEngine.pas.
namespace Aow.Game.World.Movement;

/// <summary>The cost of a move onto a field so far, or <see cref="MovePoints.Impassable"/>. <see cref="Done"/> ends the walk over the sprites of the field.</summary>
public readonly record struct HexSpriteMoveOnResult(int Code, bool Done);
