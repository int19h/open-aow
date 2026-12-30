// Translated from PassiveAb.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.Magic.Abilities.Passive;

// inherited name, ability ID, selection types, ability type
public class WallClimbingAbility : AdjustableAbility
{
    public override bool PreventsFlee => true;

    // PassiveAb.pas:922
    public WallClimbingAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.WallClimbing)
    {
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_wallClimbingText);
        SelectionTypes = AbilitySelectionTypes.Unit | AbilitySelectionTypes.HeadItem | AbilitySelectionTypes.TorsoItem | AbilitySelectionTypes.DefenseItem | AbilitySelectionTypes.RingItem | AbilitySelectionTypes.Editor;
    }

    private static readonly string s_wallClimbingText = "Wall Climbing";
}
