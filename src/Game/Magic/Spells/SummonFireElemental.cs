// Translated from SummonSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

public class SummonFireElemental : SummonSpell
{
    // SummonSpells.pas:392
    public SummonFireElemental(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.SummonFireElemental)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_summonFireElementalText);
        BaseManaCost = 5;
        SpellLevel = 4;
        MagicSphere = MagicSphere.Fire;
        UnitIndices.Items.Add(GetUnitReference("FireElemental"));
        CastDuration = 40;
        AIBasePriority = 500;
    }

    private static readonly string s_summonFireElementalText = "Summon Fire Elemental";
}
