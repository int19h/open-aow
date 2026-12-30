// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class Stoning : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Rock;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.DirectPath;
    public override bool PlayEffectStartSound => true;
    public override bool PlayActionCastSound => false;

    // CombatSpells.pas:1587
    public Stoning(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Stoning)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_stoningText);
        CombatInfo = CombatInfo with
        {
            Attack = 5,
            Damage = 2,
            DamageTypes = DamageTypes.Physical,
            RepeatCount = 6,
            Range = 12
        };
    }

    private static readonly string s_stoningText = "Stoning";
}
