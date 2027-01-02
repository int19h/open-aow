using Aow.Game.Magic.Abilities;

using Aow.Game.World.Map;
using Aow.Rtl.Host;

namespace Aow.Game.Session;

// Kind 1: the source offers the target peace.
public sealed record OfferPeace(int Gold = 0, int Mana = 0) : OfferProposal(Gold, Mana)
{
    internal const int RejectionCooldownDays = 8;
    private const int AcceptanceGateRolls = 3;
    private const int AcceptanceRollRange = 250;
    private const int AcceptanceRollBase = 100;

    public const byte Kind = 1;

    public override (byte Kind, int Gold, int Mana) ToFields() => (Kind, Gold, Mana);

    public override int Icon => 8;

    public override string Name(DiplomaticAction action) => AbilityRules.TranslateResourceString(action.Engine, text: OfferPeaceText);

    public override string LogText(DiplomaticAction action)
    {
        string subject = AbilityRules.TranslateResourceString(action.Engine, text: PeaceOfferText);
        return Outcome(accepted: action.Source == action.Engine.StrategicMap.SeatedPlayer ? AcceptedLine(subject, engine: action.Engine) : AbilityRules.TranslateResourceString(action.Engine, text: GameTables.PeaceText), action: action, proposed: subject, subject: subject, otherwise: "");
    }

    public override string LoggedSample => "SFX\\EVENTS\\MESSAGE2.WAV";

    public override void DefaultMessage(DiplomaticMessageText text, DiplomaticActionReaction reaction, DiplomaticRelation relation)
        => text.Exchange(reaction, proposedTextNumber: relation == DiplomaticRelation.Unknown ? 103 : 154, acceptedTextNumber: 127, rejectedTextNumber: 130);

    public override void Sent(DiplomaticAction action) => Deliver(action);

    public override bool LapsesUnanswered(DiplomaticAction action)
        => Relation(action.Source, second: action.Target, engine: action.Engine) != DiplomaticRelation.Peace;

    public override void Accepted(DiplomaticAction action)
    {
        action.Engine.StrategicMap.Players.SetDiplomaticRelation(action.Source, otherPlayer: action.Target, relation: DiplomaticRelation.Peace);
        Broadcast(action, excludedPlayer: null, viewer: action.Source);
        RemoveTargetLog(action);
    }

    public override DiplomaticActionReaction RejectReaction(DiplomaticAction action)
        => Relation(action.Source, second: action.Target, engine: action.Engine) != DiplomaticRelation.Peace ? DiplomaticActionReaction.Reject : DiplomaticActionReaction.Ignore;

    public override void AnswerAI(DiplomaticAction action, PlayerId? player, DiplomaticRelation relation, List<PlayerId> idealPeace, List<PlayerId> idealWar)
    {
        int sourcePlayerNumber = PlayerIdExtensions.ToOriginal(action.Source);
        int targetPlayerNumber = PlayerIdExtensions.ToOriginal(action.Target);
        DiplomaticAction? lastAction = action.Engine.StrategicMap.Players[targetPlayerNumber].DiplomaticActions.FindLastAction(Kind, reaction: DiplomaticActionReaction.None, source: PlayerId.FromOriginal(targetPlayerNumber), target: PlayerId.FromOriginal(sourcePlayerNumber), otherPlayerNumber: -1);
        if ((action.Source is { } source && idealPeace.Contains(source)) || (lastAction is not null && action.Engine.StrategicMap.Day - lastAction.Day <= 1))
        {
            _ = action.Engine.StrategicMap.Players[targetPlayerNumber].AIControl.CanOfferPeace(PlayerId.FromOriginal((byte)sourcePlayerNumber))
                ? action.Accept()
                : action.Reject();
        }
        else
        {
            if (action.Engine.StrategicMap.Players[targetPlayerNumber].AIControl.CanOfferPeace(PlayerId.FromOriginal((byte)sourcePlayerNumber)))
            {
                StrategicMap strategicMap = action.Engine.StrategicMap;
                if (strategicMap.Players.GetDiplomaticRelationCount(PlayerId.FromOriginal((sbyte)(byte)sourcePlayerNumber), relations: DiplomaticRelations.Peace | DiplomaticRelations.Alliance) + 1 < strategicMap.Players.GetDiplomaticRelationCount(PlayerId.FromOriginal((sbyte)(byte)sourcePlayerNumber), relations: DiplomaticRelations.War))
                {
                    lastAction = strategicMap.Players[targetPlayerNumber].DiplomaticActions.FindLastAction(Kind, reaction: DiplomaticActionReaction.Reject, source: PlayerId.FromOriginal(sourcePlayerNumber), target: PlayerId.FromOriginal(targetPlayerNumber), otherPlayerNumber: -1);
                    if (lastAction is null || action.Engine.StrategicMap.Day - lastAction.Day > RejectionCooldownDays)
                    {
                        // Port mode counts gold and mana. The original counts gold twice
                        // (deviations.md section 98).
                        _ = action.Engine.StrategicMap.Random(AcceptanceGateRolls) == 1 && action.Engine.StrategicMap.Random(AcceptanceRollRange) + AcceptanceRollBase < action.EscrowGold + (GateSwitches.EmulateOriginalBugs ? action.EscrowGold : action.EscrowMana)
                            ? action.Accept()
                            : action.Reject();
                    }
                    else
                    {
                        _ = action.Reject();
                    }
                }
                else
                {
                    _ = action.Reject();
                }
            }
            else
            {
                _ = action.Reject();
            }
        }
    }

    public override void RefusedAI(DiplomaticAction action)
    {
        DiplomaticRelation diplomaticRelation = Relation(action.Source, second: action.Target, engine: action.Engine);
        if (diplomaticRelation is not (DiplomaticRelation.Peace or DiplomaticRelation.War))
        {
            DiplomaticAction? warDeclaration = action.Engine.StrategicMap.Players[action.Source].CreateDiplomaticAction(new DeclareWar(), action.Target, other: null);
            if (warDeclaration is not null)
            {
                _ = warDeclaration.Send();
            }
        }
    }

    public override int RelationModifier(DiplomaticAction action, PlayerId? player, int raceIndex)
    {
        if (Relation(action.Source, second: action.Target, engine: action.Engine) != DiplomaticRelation.Peace)
        {
            if (player == action.Source)
            {
                return RaceModifier(action.Target, raceIndex: raceIndex, modifier: PeaceOfferModifier, engine: action.Engine);
            }

            if (player == action.Target)
            {
                return RaceModifier(action.Source, raceIndex: raceIndex, modifier: PeaceOfferModifier, engine: action.Engine);
            }
        }

        return 0;
    }

    internal static string OfferPeaceText { get; } = "Offer peace";
    internal static string PeaceOfferText { get; } = "Peace offer";
}
