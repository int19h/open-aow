using Aow.Game.Magic.Abilities;
using Aow.Game.Units;

namespace Aow.Game.Invariants.Rules;

/// <summary>
/// Each ability of a registered unit is the object that the pack of its engine registers. An ability of
/// another pack answers with the values of that pack. The rule reads every ability of every unit, so it
/// runs with the turn-end rules.
/// </summary>
public sealed class OwnAbilitiesRule : InvariantRule
{
    public override string Name => "own-abilities";

    public override IEnumerable<InvariantViolation> Check(InvariantWorld world)
    {
        if (world.UnitControl is not UnitControl control)
        {
            yield break;
        }

        for (int i = 0; i < control.Units.Count; i++)
        {
            if (control.Units[i] is not Troop { IsDisposed: false } troop)
            {
                continue;
            }

            foreach (Ability ability in troop.OwnAbilities)
            {
                if (!ReferenceEquals(ability, objB: troop.GetEngine().GamePack.AbilityControl.FindAbility(ability.AbilityId)))
                {
                    yield return Violation(world, key: $"u{troop.UnitId}:a{ability.AbilityId.Value}", subject: troop, message: $"has the ability {ability.AbilityId}, and its pack registers another object there");
                }
            }
        }
    }
}
