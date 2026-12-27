// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class CallFlames : CombatSpell
{
    // CombatSpells.pas:1421
    public CallFlames(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.CallFlames)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: GameText.CallFlamesText);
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
