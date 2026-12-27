// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

// inherited combat statistics, damage mode
public class DiseaseCloud : CombatSpell
{
    // CombatSpells.pas:1146
    public DiseaseCloud(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.DiseaseCloud)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_diseaseCloudText);
        CombatInfo = CombatInfo with
        {
            Attack = 6,
            Damage = 3,
            DamageTypes = DamageTypes.Death,
            RepeatCount = 1,
            Range = 12
        };
    }

    public override StrikeTargets StrikeReach => StrikeTargets.Units;

    private static readonly string s_diseaseCloudText = "Disease Cloud";
}
