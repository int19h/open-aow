// Translated from GlobalSpells.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Magic.Abilities;

using Aow.Game.World.Map;

namespace Aow.Game.Magic.Spells;

// inherited name, spell ID, mana, sphere, level, type, sounds, images
public class Disjunction : Spell
{
    // GlobalSpells.pas:931
    public Disjunction(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Disjunction)
    {
        SpellName = AbilityRules.TranslateResourceString(GetEngine(), S: s_disjunctionText);
        SpellType = SpellType.Global;
        BaseManaCost = 0;
        SpellLevel = 2;
        MagicSphere = MagicSphere.Cosmos;
    }

    // GlobalSpells.pas:942
    public override Verdict CanActivate(Troop source)
    {
        int count = 0;
        for (int i = 0, last = GetEngine().StrategicMap.GlobalMagicControl.Enchantments.Count - 1; i <= last; i++)
        {
            StrategicMap strategicMap = GetEngine().StrategicMap;
            if (strategicMap.GlobalMagicControl.Enchantments.GetEnchantments(i).PlayerIndex != source.Player && strategicMap.GlobalMagicControl.Enchantments.GetEnchantments(i).VisibleForPlayer(source.Player) && GetEngine().StrategicMap.GlobalMagicControl.Enchantments.GetEnchantments(i).CanDispel(source.Player).IsAllowed)
            {
                count += 1;
            }
        }

        return count == 0
            ? new Verdict.Refused(AbilityRules.TranslateResourceString(GetEngine(), S: s_noGlobalOpponentEnchantmentsActiveText))
            : Verdict.Allow;
    }

    // GlobalSpells.pas:962
    public override bool Activate(Troop source)
    {
        if (CanActivate(source).IsAllowed)
        {
            DisjunctionSpellCaster caster = RefCountedInitialization.Run(
                () => new DisjunctionSpellCaster(null),
                initialize: built =>
                {
                    built.Holder = CreationHolder();
                    built.CasterSpellId = SpellId;
                    built.CasterSourceId = source.UnitId;
                });
            GetEngine().LocalInput.ChooseSpellTargets(caster);
            return true;
        }
        else
        {
            return false;
        }
    }

    private static readonly string s_disjunctionText = "Disjunction";
    private static readonly string s_noGlobalOpponentEnchantmentsActiveText = "No global opponent enchantments active";
}
