// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;

namespace Aow.Game.Magic.Abilities;

public class DominateAbility : CommandAbility
{
    public override BattleEffectType BattleEffect => BattleEffectType.Touch;
    public override bool ScaleCombatDamage => false;

    // AoWAb.PAS:5321
    public DominateAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.Dominate)
    {
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_dominateText);
        CommandedAbilityId = AbilityId.Dominated;
        SelectionTypes = AbilitySelectionTypes.Unit;
    }

    // AoWAb.PAS:5329
    public override int GetTouchAttack(int level) => 6;

    private static readonly string s_dominateText = "Dominate";
}
