// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class DeathRay : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Ray;
    public override RangedPathKind RangedPathKind => RangedPathKind.Straight25;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.DirectPath;

    // CombatSpells.pas:1130
    public DeathRay(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.DeathRay)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_deathRayText);
        CombatInfo = CombatInfo with
        {
            Attack = 8,
            Damage = 4,
            DamageTypes = DamageTypes.Death,
            RepeatCount = 1,
            Range = 12
        };
    }

    private static readonly string s_deathRayText = "Death Ray";
}
