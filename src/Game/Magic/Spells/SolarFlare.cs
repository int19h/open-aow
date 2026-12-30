// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class SolarFlare : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.CometBall;
    public override RangedPathKind RangedPathKind => RangedPathKind.Arc35;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.DirectPath;
    public override RangedTargetMode RangedTargetMode => RangedTargetMode.SolarFlare;

    // CombatSpells.pas:845
    public SolarFlare(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.SolarFlare)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_solarFlareText);
        CombatInfo = CombatInfo with
        {
            Attack = 8,
            Damage = 4,
            DamageTypes = DamageTypes.Holy,
            RepeatCount = 1,
            Range = 12
        };
    }

    private static readonly string s_solarFlareText = "Solar Flare";
}
