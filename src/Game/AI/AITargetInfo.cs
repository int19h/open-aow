// Translated from AoWE.pas.
using Aow.Game.Session;

namespace Aow.Game.AI;

/// <summary>The default value holds no player. Construction goes through <c>new AITargetInfo()</c>.</summary>
public readonly record struct AITargetInfo
{
    public PlayerId? Player { get; internal init; } = PlayerId.Independent;
    public sbyte IndependentRelation { get; internal init; }
    public AITargetMode Mode { get; internal init; }

    public AITargetInfo() { }
}
