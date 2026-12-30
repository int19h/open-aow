// Translated from AoWE.pas.
namespace Aow.Game.AI;

public readonly record struct AITargetData(int Priority, AITargetType TargetType, int Cost)
{
    /// <summary>
    /// Marks a produce target that belongs to the asking player. City.pas line 1174 and PrdPlace.pas line 629
    /// set this bit on the priority.
    /// </summary>
    public const int OwnProduce = 0b0010;
}
