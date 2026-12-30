// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Magic.Abilities;
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

// inherited spell ID, combat statistics, damage mode
public class WindsOfFury : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Winds;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;

    // CombatSpells.pas:1889
    public WindsOfFury(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.WindsOfFury)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_windsOfFuryText);
        CombatInfo = CombatInfo with
        {
            Attack = 8,
            Damage = 5,
            DamageTypes = DamageTypes.Physical,
            RepeatCount = 1,
            Range = 12
        };
    }

    // CombatSpells.pas:1904
    public override CombatAction CreateCombatAction(CombatObject source, CombatObject target, bool chargeMana)
    {
        CombatSpellCombatAction action = new(null) { Holder = CreationHolder(), SpellId = SpellId };
        if (target.GetAbilityEnabled(AbilityId.Flying) || target.GetAbilityEnabled(AbilityId.Floating))
        {
            action.Generate(source, target, attack: (CombatInfo.Attack + 2).TruncateToSByte(), CombatInfo.Damage, CombatInfo.DamageTypes);
        }
        else
        {
            action.Generate(source, target, CombatInfo.Attack, CombatInfo.Damage, CombatInfo.DamageTypes);
        }

        if (chargeMana && source is CombatUnit sourceUnit)
        {
            action.ManaCost = sourceUnit.Troop.CastingMana(this);
        }

        return action;
    }

    private static readonly string s_windsOfFuryText = "Winds Of Fury";
}
