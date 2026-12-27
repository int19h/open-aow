// Translated from SummonSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

namespace Aow.Game.Magic.Spells;

public class SummonFireSprite : SummonSpell
{
    // SummonSpells.pas:457
    public SummonFireSprite(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.SummonFireSprite)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), text: s_summonFireSpriteText);
        BaseManaCost = 5;
        SpellLevel = 1;
        MagicSphere = MagicSphere.Fire;
        UnitIndices.Items.Add(GetUnitReference("FireSprite"));
        CastDuration = 10;
        AIBasePriority = 200;
    }

    private static readonly string s_summonFireSpriteText = "Summon Fire Sprite";
}
