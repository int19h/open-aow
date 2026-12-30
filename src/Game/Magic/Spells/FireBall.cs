// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class FireBall : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Rock;
    public override bool CanTargetWalls => true;
    public override RangedTargetMarker RangedTargetMarker => RangedTargetMarker.Ring7;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.Fireball;
    public override RangedEventKind RangedEventKind => RangedEventKind.Fireball;
    public override RangedTargetMode RangedTargetMode => RangedTargetMode.Clear;
    public override int RangedFrameStep => 2;

    // CombatSpells.pas:1489
    public FireBall(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Fireball)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_fireBallText);
        CombatInfo = CombatInfo with
        {
            Attack = 8,
            Damage = 6,
            DamageTypes = DamageTypes.Fire | DamageTypes.Wall,
            RepeatCount = 1,
            Range = 12
        };
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units | StrikeTargets.AllWalls | StrikeTargets.Structures | StrikeTargets.Terrain;

    private static readonly string s_fireBallText = "Fireball";
}
