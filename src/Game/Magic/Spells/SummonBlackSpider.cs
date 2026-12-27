// Translated from SummonSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

public class SummonBlackSpider : SummonSpell
{
    // SummonSpells.pas:475
    public SummonBlackSpider(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.SummonBlackSpider)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_summonBlackSpiderText);
        BaseManaCost = 5;
        SpellLevel = 1;
        MagicSphere = MagicSphere.Death;
        UnitIndices.Items.Add(GetUnitReference("BlackSpider"));
        CastDuration = 5;
        AIBasePriority = 200;
    }

    private static readonly string s_summonBlackSpiderText = "Summon Black Spider";
}
