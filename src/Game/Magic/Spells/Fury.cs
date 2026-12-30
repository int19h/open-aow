// Translated from UnitSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;

using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Magic.Spells;

public class Fury : UnitSpell
{
    public override BattleEffectType BattleEffect => BattleEffectType.Effect;
    public override RangedPathKind RangedPathKind => RangedPathKind.TargetOnly;
    public override bool ScaleCombatDamage => false;

    // UnitSpells.pas:336
    public Fury(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, spellId: SpellId.Fury)
    {
        SpellName = AbilityRules.TranslateResourceString(Engine, text: GameText.FuryText);
        AIValue = 175;
        BaseManaCost = 5;
        SpellLevel = 1;
        MagicSphere = MagicSphere.Fire;
        TargetRange = 12;
        SpellControlTypes = SpellControlTypes.Global | SpellControlTypes.Combat;
        UnitDispelResistance = 3;
    }

    // UnitSpells.pas:369
    public override void PlayDefaultCastEffects(PlayerId? player, int x, int y, int mapLevel)
    {
        base.PlayDefaultCastEffects(player, x, y, mapLevel);
        StrategicMap strategicMap = Engine.StrategicMap;
        if (player == strategicMap.SeatedPlayer || strategicMap.Watching(x, y, mapLevel: mapLevel, radius: 0))
        {
            _ = Engine.GamePack.SpellControl[SpellId].CastSounds.Play(1);
        }
    }

    // UnitSpells.pas:376
    public override bool ValidTargetUnit(Troop source, Troop target)
    {
        bool result = base.ValidTargetUnit(source, target);
        result = result && !target.GetAbilityEnabled(AbilityId.Fury);
        if (result)
        {
            if (Engine.StrategicMap.Players[target.Player].PlayerType != PlayerType.Human && target is Leader)
            {
                return false;
            }
        }

        return result;
    }

    // UnitSpells.pas:350
    public override bool ExecuteSpell(Troop source, Troop target, int mana, Span<int> data)
    {
        if (ValidTargetUnit(source, target))
        {
            if (target.ExpandAbility(AbilityId.Fury))
            {
                UnitEnchantment enchantment = target.GetAbilityData<UnitEnchantmentAbilityData>(AbilityId.Fury).Enchantment;
                enchantment.SetUpkeep(ManaUpkeep);
                enchantment.SetSource(source.Player);
                enchantment.DispelResistance = UnitDispelResistance.TruncateToSByte();
            }

            // { Original succeeds even when expansion fails. }
            return true;
        }
        else
        {
            return false;
        }
    }
}
