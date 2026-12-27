// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class FlamingArrow : CombatSpell
{
    // CombatSpells.pas:1603
    public FlamingArrow(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.FlamingArrow)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_flamingArrowText);
        CombatInfo = CombatInfo with
        {
            Attack = 8,
            Damage = 4,
            DamageTypes = DamageTypes.Fire | DamageTypes.Physical,
            RepeatCount = 1,
            Range = 12
        };
    }

    private static readonly string s_flamingArrowText = "Flaming Arrow";
}
