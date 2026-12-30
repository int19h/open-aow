// Translated from PassiveAb.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.Magic.Abilities.Passive;

// inherited name, ability ID, selection types, ability type
public class PassWallAbility : AdjustableAbility
{
    public override bool PreventsFlee => true;

    // PassiveAb.pas:937
    public PassWallAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.PassWall)
    {
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_passWallText);
        SelectionTypes = AbilitySelectionTypes.Unit | AbilitySelectionTypes.HeadItem | AbilitySelectionTypes.TorsoItem | AbilitySelectionTypes.DefenseItem | AbilitySelectionTypes.RingItem;
    }

    private static readonly string s_passWallText = "Pass Wall";
}
