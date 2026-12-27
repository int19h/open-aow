// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Units;

public sealed class UnitSelectionActivation(CustomNode? owner) : AbilityActivation(owner)
{

    // The ability gives the activation its selector. An activation of the class registry has none.
    public UnitSelector? UnitSelector { get; init; }

    public bool IsDisposed { get; private set; }

    // Ability.PAS:696
    // The window that shows the activation disposes it.
    public override void Dispose()
    {
        IsDisposed = true;
        UnitSelector?.Dispose();
        base.Dispose();
    }
}
