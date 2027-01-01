// Translated from UnitSpells.pas.
using System.Globalization;
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Combat.Actions;

using Aow.Game.Draw;

using Aow.Game.Magic.Abilities;
using static Aow.Rtl.DelphiFormat;

namespace Aow.Game.Magic.Spells;

// inherited multiple targets, target range, dispel resistance, AI value
public class DispelMagic : UnitSpell
{
    public override SpellPurpose Purpose => SpellPurpose.Other;

    // UnitSpells.pas:1031. Mana is this base plus this many for each level of spell casting.
    private const int DispelManaPerSpellcastingLevel = 15;
    private const int DispelManaBase = 25;

    public override BattleEffectType BattleEffect => BattleEffectType.Effect;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override bool ScaleCombatDamage => false;

    // UnitSpells.pas:1000
    public DispelMagic(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.DispelMagic)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: GameText.DispelMagicText);
        BaseManaCost = 5;
        SpellLevel = 1;
        MagicSphere = MagicSphere.Cosmos;
        TargetRange = 4;
        AllowMultipleTargets = true;
        SpellControlTypes = SpellControlTypes.Global | SpellControlTypes.Combat;
    }

    // UnitSpells.pas:1023
    public override CombatAction CreateCombatAction(CombatObject source, CombatObject target, bool chargeMana)
    {
        DispelMagicSpellCombatAction action = new(null) { Holder = CreationHolder(), SpellId = SpellId, SourceId = source.Id, TargetId = target.Id };
        if (source is CombatUnit sourceUnit)
        {
            action.Generate(source, target, dispelMana: GetDispelMana(sourceUnit.Troop));
        }

        if (chargeMana)
        {
            action.ManaCost = CastingManaWithOriginalSlip;
        }

        return action;
    }

    // UnitSpells.pas:1074
    public override SpellCombatInfo GetCombatInfo(Troop? source)
        => base.GetCombatInfo(source) with { TargetTypes = CombatTargetTypes.Friend | CombatTargetTypes.Enemy };

    // UnitSpells.pas:1068
    public override bool ValidTargetUnit(Troop source, Troop target)
    {
        bool result = base.ValidTargetUnit(source, target);
        return result && target.CanDispelEnchantment(source.Player);
    }

    // UnitSpells.pas:1018
    public override bool ValidTargetParty(Troop source, ArmyHexSprite party) => party.Army.Player == source.Player;

    // UnitSpells.pas:1036
    public override bool ExecuteSpell(Troop source, Troop target, int mana, Span<int> data)
    {
        bool result;
        if (ValidTargetUnit(source, target))
        {
            int count = 0;
            EnchantmentList enchantments = new(null)
            {
                Holder = CreationHolder()
            };
            target.ListEnchantments(enchantments);
            for (int i = enchantments.Count - 1; i >= 0; i--)
            {
                int dispelMana = GetDispelMana(source);
                int chance = enchantments[i].DispelChance(dispelMana);
                if (chance > Engine.StrategicMap.Random(100))
                {
                    count += 1;
                    _ = enchantments[i].Dispel();
                }
            }

            if (source.Player == Engine.StrategicMap.SeatedPlayer)
            {
                if (count > 0)
                {
                    string message = Format(AbilityRules.TranslatePlural(Engine, text: GameText.SpellsSuccessfullyDispelledFormat, count: count), args: [count.ToString(CultureInfo.InvariantCulture)]);
                    Engine.StrategicMap.ShowMessage(message);
                }
                else
                {
                    string dispelMagicFailed = AbilityRules.TranslateResourceString(Engine, text: GameText.DispelMagicFailedText);
                    Engine.StrategicMap.ShowMessage(dispelMagicFailed);
                }
            }

            result = enchantments.Count > 0;
            enchantments.Dispose();
        }
        else
        {
            return false;
        }

        return result;
    }

    // UnitSpells.pas:1013
    public int GetDispelMana(Troop source) => (source.GetOwnAbilityLevel(AbilityId.SpellCasting) * DispelManaPerSpellcastingLevel) + DispelManaBase;
}
