// Translated from AoWE.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.Magic.Abilities;

public class AbilityActivation(CustomNode? owner) : EngineObject(owner)
{
    public int UnitId { get; set; }
    public AbilityId AbilityId { get; set; }
}
