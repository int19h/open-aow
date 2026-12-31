namespace Aow.Game.AI.Groups;

public enum AIMoveResult : byte
{
    CanMove = 0,
    Blocked = 1,
    AtDestination = 2,
    NoPath = 3
}
