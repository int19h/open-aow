// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Magic.Spells;

namespace Aow.Game.Combat;

// (spell ID, source ID)
public sealed class CombatSpellCaster(CustomNode? owner) : EngineObject(owner)
{
    public SpellId CombatCasterSpellId { get; set; }
    public int CombatCasterSourceId { get; set; }
}
