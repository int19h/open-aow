using System.Collections.Immutable;
using Aow.Game.Combat;
using Aow.Game.Session;
using Aow.Rtl;

namespace Aow.Game.Magic.Abilities;

internal static class CombatAbilityTables
{
    internal static ImmutableArray<AbilityId> CommandingPriorityAbilityIds { get; } = [AbilityId.Seduce, AbilityId.Dominate, AbilityId.Charm];

    internal static ImmutableArray<AbilityId> CommandingStrengthAbilityIds { get; } = [AbilityId.Seduce, AbilityId.Dominate, AbilityId.Charm];

    internal static CombatSideIndex GetCombatSide(PlayerId? attacker, int attackerRelation, PlayerId? defender, int defenderRelation, PlayerId? player, int relation, GameEngine engine)
    {
        return player != PlayerId.Independent && attacker == PlayerId.Independent && defender == PlayerId.Independent ? CombatSideIndex.Neutral
            : player == attacker && (player != PlayerId.Independent || attackerRelation == relation)
                ? CombatSideIndex.Attacker
                : player == defender && (player != PlayerId.Independent || defenderRelation == relation)
                    ? CombatSideIndex.Defender
                    : player == PlayerId.Independent
                        ? attacker != PlayerId.Independent && AbilityRules.DiplomaticRelation(attacker, independentRelation: attackerRelation.TruncateToSByte(), otherPlayer: player, otherIndependentRelation: relation, engine: engine) == DiplomaticRelation.Peace && AbilityRules.DiplomaticRelation(defender, independentRelation: defenderRelation, otherPlayer: player, otherIndependentRelation: relation, engine: engine) != DiplomaticRelation.Peace
                            ? CombatSideIndex.Attacker
                            : defender != PlayerId.Independent && AbilityRules.DiplomaticRelation(defender, independentRelation: defenderRelation, otherPlayer: player, otherIndependentRelation: relation, engine: engine) == DiplomaticRelation.Peace && AbilityRules.DiplomaticRelation(attacker, independentRelation: attackerRelation.TruncateToSByte(), otherPlayer: player, otherIndependentRelation: relation, engine: engine) != DiplomaticRelation.Peace
                                ? CombatSideIndex.Defender
                                : CombatSideIndex.Neutral
                        : attacker != PlayerId.Independent && AbilityRules.DiplomaticRelation(attacker, independentRelation: attackerRelation.TruncateToSByte(), otherPlayer: player, otherIndependentRelation: relation, engine: engine) == DiplomaticRelation.Alliance && AbilityRules.DiplomaticRelation(defender, independentRelation: defenderRelation, otherPlayer: player, otherIndependentRelation: relation, engine: engine) != DiplomaticRelation.Alliance
                            ? CombatSideIndex.Attacker
                            : defender != PlayerId.Independent && AbilityRules.DiplomaticRelation(defender, independentRelation: defenderRelation, otherPlayer: player, otherIndependentRelation: relation, engine: engine) == DiplomaticRelation.Alliance && AbilityRules.DiplomaticRelation(attacker, independentRelation: attackerRelation.TruncateToSByte(), otherPlayer: player, otherIndependentRelation: relation, engine: engine) != DiplomaticRelation.Alliance
                                ? CombatSideIndex.Defender
                                : CombatSideIndex.Neutral;
    }
}
