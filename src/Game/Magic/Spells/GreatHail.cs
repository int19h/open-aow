// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class GreatHail : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.ScreenNS;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.BestAreaWithWalls;
    public override int ScreenStrikeCount => 21;
    public override RangedTargetMarker RangedTargetMarker => RangedTargetMarker.Ring7;
    public override RangedImpactKind RangedImpactKind => RangedImpactKind.GreatHail;
    public override RangedTargetMode RangedTargetMode => RangedTargetMode.Clear;

    // CombatSpells.pas:1472
    public GreatHail(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.GreatHail)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_greatHailText);
        CombatInfo = CombatInfo with
        {
            Attack = 5,
            Damage = 5,
            DamageTypes = DamageTypes.Physical | DamageTypes.Wall,
            RepeatCount = 3,
            Range = 12,
            Radius = 2
        };
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units | StrikeTargets.AllWalls | StrikeTargets.Structures | StrikeTargets.Terrain;

    private static readonly string s_greatHailText = "Great Hail";
}
