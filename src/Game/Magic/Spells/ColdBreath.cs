// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class ColdBreath : CombatSpell
{
    // CombatSpells.pas:1241
    public ColdBreath(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.ColdBreath)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: GameText.ColdBreathText);
        CombatInfo = CombatInfo with
        {
            Attack = 6,
            Damage = 5,
            DamageTypes = DamageTypes.Cold,
            RepeatCount = 1,
            Range = 4
        };
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units;
}
