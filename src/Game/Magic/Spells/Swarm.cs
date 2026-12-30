// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class Swarm : CombatSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.ScreenSwarm;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override RangedTargetMode RangedTargetMode => RangedTargetMode.Swarm;

    // CombatSpells.pas:1455
    public Swarm(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Swarm)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: s_swarmText);
        CombatInfo = CombatInfo with
        {
            Attack = 6,
            Damage = 2,
            DamageTypes = DamageTypes.Fire,
            RepeatCount = 1,
            Range = 12,
            Radius = 5
        };
    }

    private static readonly string s_swarmText = "Swarm";
}
