// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class Geyser : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Geyser;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;

    // CombatSpells.pas:1505
    public Geyser(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Geyser)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_geyserText);
        CombatInfo = CombatInfo with
        {
            Attack = 9,
            Damage = 5,
            DamageTypes = DamageTypes.Physical,
            RepeatCount = 1,
            Range = 12,
            Radius = 1
        };
    }

    // CombatSpells.pas:1522
    public override CombatAction CreateCombatAction(CombatObject source, CombatObject target, bool chargeMana)
    {
        CombatSpellCombatAction action = new(null) { Holder = CreationHolder(), SpellId = SpellId };
        if (target.GetAbilityEnabled(AbilityId.Flying) || target.GetAbilityEnabled(AbilityId.Floating))
        {
            action.Generate(source, target, CombatInfo.Attack, damage: CombatInfo.Damage / 2, CombatInfo.DamageTypes);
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

    private static readonly string s_geyserText = "Geyser";
}
