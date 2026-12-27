// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited spell ID, combat statistics, damage mode
public class SacrificialFlame : CombatSpell
{
    // CombatSpells.pas:1934
    public SacrificialFlame(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.SacrificialFlame)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_sacrificialFlameText);
        CombatInfo = CombatInfo with
        {
            Attack = 8,
            Damage = 5,
            DamageTypes = DamageTypes.Fire,
            RepeatCount = 1,
            Range = 12,
            Radius = 3
        };
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units | StrikeTargets.WoodenWalls | StrikeTargets.Structures | StrikeTargets.Terrain;

    private static readonly string s_sacrificialFlameText = "Sacrificial Flame";
}
