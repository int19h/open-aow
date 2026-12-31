// Translated from PassiveAb.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;

namespace Aow.Game.Magic.Abilities.Passive;

// inherited name, ability ID, selection types, ability type, duration mode
public class BurningAbility : DurationAbility
{
    // PassiveAb.pas:802. The attack of the burn, before resistance.
    private const int BurningAttack = 4;

    // PassiveAb.pas:756
    public BurningAbility(CustomNode? owner, EngineObject holder) : base(owner, holder: holder, abilityId: AbilityId.Burning)
    {
        AbilityName = AbilityRules.TranslateResourceString(Engine, text: s_burningText);
        AbilityType = AbilityType.Handicap;
        DurationMode = DurationMode.CombatTurn;
        SelectionTypes = AbilitySelectionTypes.None;
    }

    // PassiveAb.pas:773
    public override void NewCombatTurn(CombatObject combatObject, CombatPlayerId combatPlayer)
    {
        // The combat object runs its own abilities, so it has an ability owner.
        DurationAbilityData? data = GetData(combatObject.AbilityOwner!);
        if (data is not null)
        {
            if (data.Duration != 0 && data.CountsTurnsOf(combatPlayer))
            {
                data.Duration = CountDomain.StepDownByte(data.Duration);
                if (data.Duration == 0)
                {
                    // The combat object runs its own abilities, so it has an ability owner.
                    _ = combatObject.AbilityOwner!.RemoveAbility(AbilityId);
                }

                if (combatObject.AbilityOwner is Troop troop)
                {
                    if (HitChance.HitRole(BurningAttack - troop.GetResistance(), engine: Engine))
                    {
                        _ = combatObject.ExecuteDamage(1);
                    }
                }
            }
        }
        else
        {
            // The combat object runs its own abilities, so it has an ability owner.
            _ = combatObject.AbilityOwner!.RemoveAbility(AbilityId);
        }
    }

    // PassiveAb.pas:767
    public override int TotalDuration => 3;

    private static readonly string s_burningText = "Burning";
}
