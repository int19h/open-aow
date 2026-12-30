// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class CallFlames : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Effect;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override RangedImpactKind RangedImpactKind => RangedImpactKind.CallFlames;
    public override RangedTargetMode RangedTargetMode => RangedTargetMode.Clear;

    // CombatSpells.pas:1421
    public CallFlames(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.CallFlames)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: GameText.CallFlamesText);
        CombatInfo = CombatInfo with
        {
            Attack = 9,
            Damage = 3,
            DamageTypes = DamageTypes.Fire,
            RepeatCount = 1,
            Range = 8,
            Radius = 1
        };
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units | StrikeTargets.WoodenWalls | StrikeTargets.Structures | StrikeTargets.Terrain;
}
