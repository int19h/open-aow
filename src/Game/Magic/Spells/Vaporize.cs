// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class Vaporize : CombatSpell
{
    // CombatSpells.pas:1570
    public Vaporize(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Vaporize)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_vaporizeText);
        DamageMode = 1;
        CombatInfo = CombatInfo with
        {
            Attack = 7,
            Damage = 5,
            DamageTypes = DamageTypes.Physical,
            RepeatCount = 1,
            Range = 12
        };
    }

    private static readonly string s_vaporizeText = "Vaporize";
}
