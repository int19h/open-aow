// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Session;

using Aow.Game.Units;

namespace Aow.Game.Magic.Abilities;

public class CharmAbility : CommandAbility
{
    public override BattleEffectType BattleEffect => BattleEffectType.Touch;
    public override bool ScaleCombatDamage => false;

    // AoWAb.PAS:5339
    public CharmAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.Charm)
    {
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_charmText);
        CommandedAbilityId = AbilityId.Charmed;
    }

    // AoWAb.PAS:5346
    public override int GetTouchAttack(int level) => 5;

    // AoWAb.PAS:5355
    public override bool CanTouch(CombatObject source, CombatObject target) => base.CanTouch(source, target) && target is CombatUnit combatUnit && combatUnit.Troop.UnitType == UnitType.Humanoid && combatUnit.Troop.GetRace() != RaceNumber.Undead && !combatUnit.Troop.GetAbilityEnabled(AbilityId.Animated);

    // AoWAb.PAS:5350
    public override bool CanTouchUnit(Troop source, Troop target) => base.CanTouchUnit(source, target) && target.UnitType == UnitType.Humanoid && target.GetRace() != RaceNumber.Undead && !target.GetAbilityEnabled(AbilityId.Animated);

    private static readonly string s_charmText = "Charm";
}
