// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class SacredWrath : CombatSpell
{
    // CombatSpells.pas:1649
    public SacredWrath(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.SacredWrath)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_sacredWrathText);
        CombatInfo = CombatInfo with
        {
            Attack = 6,
            Damage = 5,
            DamageTypes = DamageTypes.Holy,
            RepeatCount = 1,
            Range = 8,
            Radius = 3
        };
    }

    private static readonly string s_sacredWrathText = "Sacred Wrath";
}
