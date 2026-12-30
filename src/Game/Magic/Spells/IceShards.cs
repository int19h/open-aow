// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class IceShards : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.AltArrow;
    public override RangedPathKind RangedPathKind => RangedPathKind.Arc20;
    public override CombatTargetEvaluation CombatTargetEvaluation => CombatTargetEvaluation.DirectPath;
    public override bool PlayActionCastSound => false;

    // CombatSpells.pas:1537
    public IceShards(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.IceShards)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_iceShardsText);
        CombatInfo = CombatInfo with
        {
            Attack = 6,
            Damage = 4,
            DamageTypes = DamageTypes.Physical,
            RepeatCount = 3,
            Range = 12
        };
    }

    private static readonly string s_iceShardsText = "Ice Shards";
}
