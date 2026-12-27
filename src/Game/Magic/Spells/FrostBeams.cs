// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class FrostBeams : CombatSpell
{
    // CombatSpells.pas:1553
    public FrostBeams(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.FrostBeam)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_frostBeamsText);
        CombatInfo = CombatInfo with
        {
            Attack = 9,
            Damage = 3,
            DamageTypes = DamageTypes.Cold,
            RepeatCount = 1,
            Range = 12,
            Radius = 3
        };
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units;

    private static readonly string s_frostBeamsText = "Frost Beam";
}
