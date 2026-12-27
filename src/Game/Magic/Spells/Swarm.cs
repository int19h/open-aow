// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class Swarm : CombatSpell
{
    // CombatSpells.pas:1455
    public Swarm(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Swarm)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_swarmText);
        CombatInfo = CombatInfo with
        {
            Attack = 6,
            Damage = 2,
            DamageTypes = DamageTypes.Fire,
            RepeatCount = 1,
            Range = 12,
            Radius = 5
        };
    }

    private static readonly string s_swarmText = "Swarm";
}
