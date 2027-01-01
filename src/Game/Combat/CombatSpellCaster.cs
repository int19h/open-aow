// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;

namespace Aow.Game.Combat;

// (spell ID, source)
public sealed class CombatSpellCaster(CustomNode? owner) : EngineObject(owner)
{
    public SpellId CombatCasterSpellId { get; init; }
    public Troop? CombatCasterSource { get; init; }
}
