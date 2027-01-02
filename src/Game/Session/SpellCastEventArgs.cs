using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;

namespace Aow.Game.Session;

/// <summary>The cast that a hero finished, reported by <see cref="PlayerMagicControl.SpellCast"/>.</summary>
public sealed class SpellCastEventArgs(Hero caster, SpellId spell) : EventArgs
{
    public Hero Caster { get; } = caster;

    public SpellId Spell { get; } = spell;
}
