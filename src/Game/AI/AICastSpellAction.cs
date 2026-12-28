// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;

namespace Aow.Game.AI;

public sealed class AICastSpellAction(CustomNode? owner) : EngineObject(owner)
{
    /// <summary>The unit that casts. SetupCastSpellAction sets it.</summary>
    public Troop? Source { get; set; }
    public SpellId SpellId { get; set; }
    public int Priority { get; set; }
}
