// Translated from PassiveAb.pas.
using Aow.Engine.Nodes;

using Aow.Game.World.Movement;

namespace Aow.Game.Magic.Abilities.Passive;

// (MoveTypes.)
public class MovementAbility : AdjustableAbility
{
    public MoveTypes MoveTypes { get; init; }
    public AbilityBattleView BattleView { get; init; } = AbilityBattleView.Default;
    public override bool PreventsFlee => BattleView.PreventsFlee;

    // PassiveAb.pas:1409
    public MovementAbility(CustomNode? owner, EngineObject holder, AbilityId abilityId) : base(owner, holder: holder, abilityId: abilityId)
    {
        SelectionTypes = AbilitySelectionTypes.Unit | AbilitySelectionTypes.RingItem;
        AbilityType = AbilityType.Movement;
        SkillPointCost = 0;
    }

    // PassiveAb.pas:1417
    public override MoveTypes GetMoveTypes(AbilityOwner owner) => MoveTypes;
}
