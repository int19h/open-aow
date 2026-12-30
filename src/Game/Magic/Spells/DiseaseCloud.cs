// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class DiseaseCloud : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Cloud;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.BestArea;
    public override RangedEventKind RangedEventKind => RangedEventKind.DiseaseCloud;
    public override RangedTargetMarker RangedTargetMarker => RangedTargetMarker.Ring7;
    public override RangedTargetMode RangedTargetMode => RangedTargetMode.Clear;

    // CombatSpells.pas:1146
    public DiseaseCloud(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.DiseaseCloud)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_diseaseCloudText);
        CombatInfo = CombatInfo with
        {
            Attack = 6,
            Damage = 3,
            DamageTypes = DamageTypes.Death,
            RepeatCount = 1,
            Range = 12
        };
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units;

    private static readonly string s_diseaseCloudText = "Disease Cloud";
}
