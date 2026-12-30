// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class ChainLightning : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Chain;
    public override RangedPathKind RangedPathKind => RangedPathKind.Straight25ClearObstacles;
    public override RangedEventKind RangedEventKind => RangedEventKind.ChainLightning;
    public override RangedTargetMode RangedTargetMode => RangedTargetMode.Clear;

    // CombatSpells.pas:1224
    public ChainLightning(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.ChainLightning)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_chainLightningText);
        CombatInfo = CombatInfo with
        {
            Attack = 6,
            Damage = 4,
            DamageTypes = DamageTypes.Lightning,
            RepeatCount = 1,
            Range = 12,
            Radius = 3
        };
    }

    private static readonly string s_chainLightningText = "Chain Lighting";
}
