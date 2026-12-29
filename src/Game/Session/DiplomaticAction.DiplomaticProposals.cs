
using Aow.Rtl;

namespace Aow.Game.Session;

public partial class DiplomaticAction
{
    // Replaces the message with the default text of the kind for Reaction (Player.PAS:1188,
    // Diplomacy.pas:826, 950).
    public void RetrieveDefaultMessage(PlayerId? source, int target, PlayerId? other, DiplomaticActionReaction reaction)
    {
        DelphiStringList text = [];
        RetrieveDefaultDiplomaticActionMessage(source, target: PlayerId.FromOriginal(target), otherPlayerNumber: PlayerIdExtensions.ToOriginal(other), Proposal, reaction, text, engine: Engine);
        Proposal = Proposal with { Message = DiplomaticProposal.Lines(text) };
    }

    // Moves every race's relation to source and target by the proposal's modifiers (Diplomacy.pas:826, 992).
    public void ApplyRelationModifiers()
    {
        using HeldLock relationsLock = Engine.StrategicMap.LockRelationsChanged();
        for (int raceIndex = 0, last = Engine.StrategicMap.Races.Count - 1; raceIndex <= last; raceIndex++)
        {
            int sourceRelationValue = Engine.StrategicMap.Races.GetRace(raceIndex).GetPlayerRelationValue(Source);
            int sourceRelationModifier = GetRelationModifier(Source, raceIndex: raceIndex.TruncateToSByte());
            Engine.StrategicMap.Races.GetRace(raceIndex).SetPlayerRelationValue(Source, relationValue: sourceRelationModifier + sourceRelationValue);
            int targetRelationValue = Engine.StrategicMap.Races.GetRace(raceIndex).GetPlayerRelationValue(Target);
            int targetRelationModifier = GetRelationModifier(Target, raceIndex: raceIndex.TruncateToSByte());
            Engine.StrategicMap.Races.GetRace(raceIndex).SetPlayerRelationValue(Target, relationValue: targetRelationModifier + targetRelationValue);
        }
    }
}
