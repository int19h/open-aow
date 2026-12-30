// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited spell ID, combat statistics, damage mode
public class Shockwave : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.ShockWave;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.ShockWave;
    public override RangedEventKind RangedEventKind => RangedEventKind.ShockWave;
    public override RangedTargetMode RangedTargetMode => RangedTargetMode.Clear;

    // CombatSpells.pas:1919
    public Shockwave(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.ShockWave)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_shockwaveText);
        CombatInfo = CombatInfo with
        {
            Attack = 8,
            Damage = 5,
            DamageTypes = DamageTypes.Physical | DamageTypes.Wall,
            RepeatCount = 1,
            Range = 12
        };
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units | StrikeTargets.AllWalls | StrikeTargets.Structures | StrikeTargets.Terrain;

    private static readonly string s_shockwaveText = "Shock Wave";
}
