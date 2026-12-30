// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class Tremors : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Tremors;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.Tremors;
    public override RangedEventKind RangedEventKind => RangedEventKind.Tremors;
    public override bool PlayActionCastSound => false;

    // CombatSpells.pas:1404
    public Tremors(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Tremors)
    {
        // { Original leaves this spell name untranslated. }
        SpellName = s_tremorsText;
        CombatInfo = CombatInfo with
        {
            Attack = 6,
            Damage = 5,
            DamageTypes = DamageTypes.Physical | DamageTypes.Wall,
            RepeatCount = 1,
            Range = SpellCombatInfo.UnlimitedRange,
            Radius = 5
        };
    }

    public override StrikeTargets StrikeReach => StrikeTargets.GroundUnits | StrikeTargets.AllWalls | StrikeTargets.Structures | StrikeTargets.Terrain;

    private static readonly string s_tremorsText = "Tremors";
}
