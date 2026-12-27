// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class Ooze : CombatSpell
{
    // CombatSpells.pas:1619
    public Ooze(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Ooze)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_oozeText);
        CombatInfo = CombatInfo with
        {
            Attack = 0,
            Damage = 0,
            DamageTypes = DamageTypes.None,
            RepeatCount = 0,
            Range = 8
        };
    }

    // CombatSpells.pas:1635
    public override AbilityDamageValues GetCombatDamageValues(CombatObject source, CombatObject target)
    {
        _ = target.GetProtectionTypes();
        _ = target.GetImmunityTypes();
        int resistance = target.GetResistance();
        float hitRoleProbability = HitChance.HitRoleProbability(CombatInfo.Attack - resistance);
        return new AbilityDamageValues(
            SourceDamage: Round((double)hitRoleProbability * 200),
            SourceCost: 200,
            TargetDamage: 0,
            TargetCost: 0,
            DamageTypes: CombatInfo.DamageTypes);
    }

    private static readonly string s_oozeText = "Ooze";
}
