// Translated from AoWE.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.Magic.Abilities;

public class AbilityActivation(CustomNode? owner) : EngineObject(owner)
{
    /// <summary>The unit that activates its ability, or null for an item. It can leave the game while a window shows it.</summary>
    public Troop? Unit { get; init; }

    public AbilityId AbilityId { get; init; }
}
