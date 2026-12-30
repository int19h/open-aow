// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited spell ID, combat statistics, damage mode
public class SacrificialFlame : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.SacFlame;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.SacrificialFlame;
    public override RangedEventKind RangedEventKind => RangedEventKind.SacrificialFlame;
    public override RangedTargetMarker RangedTargetMarker => RangedTargetMarker.Ring19;
    public override RangedTargetMode RangedTargetMode => RangedTargetMode.Caster;

    // CombatSpells.pas:1934
    public SacrificialFlame(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.SacrificialFlame)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_sacrificialFlameText);
        CombatInfo = CombatInfo with
        {
            Attack = 8,
            Damage = 5,
            DamageTypes = DamageTypes.Fire,
            RepeatCount = 1,
            Range = 12,
            Radius = 3
        };
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units | StrikeTargets.WoodenWalls | StrikeTargets.Structures | StrikeTargets.Terrain;

    private static readonly string s_sacrificialFlameText = "Sacrificial Flame";
}
