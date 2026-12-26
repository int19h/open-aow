// Translated from AoWE.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.Magic.Abilities;

// { Interface declaration run owned by P1. }
// (Next,)
public class AbilityData(CustomNode? owner) : EngineObject(owner)
{
    public AbilityData? Next { get; set; }

    // Ability.PAS:1230
    public virtual AbilityId? GetAbilityId() => null;
}
