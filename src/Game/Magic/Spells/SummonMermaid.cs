// Translated from SummonSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

public class SummonMermaid : SummonSpell
{
    // SummonSpells.pas:488
    public SummonMermaid(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.SummonMermaid)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_summonMermaidText);
        BaseManaCost = 5;
        SpellLevel = 1;
        MagicSphere = MagicSphere.Death;
        UnitIndices.Items.Add(GetUnitReference("Mermaid"));
        CastDuration = 5;
        AIBasePriority = null;
    }

    private static readonly string s_summonMermaidText = "Summon Mermaid";
}
