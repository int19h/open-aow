// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class FireBreath : CombatSpell
{
    // CombatSpells.pas:1438
    public FireBreath(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.FireBreath)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: GameText.FireBreathText);
        CombatInfo = CombatInfo with
        {
            Attack = 6,
            Damage = 5,
            DamageTypes = DamageTypes.Fire,
            RepeatCount = 1,
            Range = 4,
            Radius = 3
        };
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units | StrikeTargets.Structures | StrikeTargets.Terrain;
}
