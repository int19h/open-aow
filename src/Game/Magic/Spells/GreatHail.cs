// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class GreatHail : CombatSpell
{
    // CombatSpells.pas:1472
    public GreatHail(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.GreatHail)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_greatHailText);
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
