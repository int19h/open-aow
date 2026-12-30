// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class FrostBeams : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.FrostBeam;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.BestArea;
    public override RangedEventKind RangedEventKind => RangedEventKind.FrostBeam;
    public override RangedTargetMarker RangedTargetMarker => RangedTargetMarker.Ring7;
    public override RangedTargetMode RangedTargetMode => RangedTargetMode.Caster;

    // CombatSpells.pas:1553
    public FrostBeams(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.FrostBeam)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_frostBeamsText);
        CombatInfo = CombatInfo with
        {
            Attack = 9,
            Damage = 3,
            DamageTypes = DamageTypes.Cold,
            RepeatCount = 1,
            Range = 12,
            Radius = 3
        };
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units;

    private static readonly string s_frostBeamsText = "Frost Beam";
}
