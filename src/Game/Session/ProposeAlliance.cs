using Aow.Game.Magic.Abilities;

using Aow.Game.World.Map;

namespace Aow.Game.Session;

// Kind 2: the source proposes an alliance to the target.
public sealed record ProposeAlliance(int Gold = 0, int Mana = 0) : OfferProposal(Gold, Mana)
{
    private const int OfferedResourceDivisor = 25;
    private const int AcceptanceChanceBase = 30;
    private const int AcceptanceChanceLimit = 60;

    // The seed of the answer leaves out the two lowest bits of a sum with the day.
    internal const int DaysOfARoll = 4;

    public const byte Kind = 2;

    public override (byte Kind, int Gold, int Mana) ToFields() => (Kind, Gold, Mana);

    public override int Icon => 10;

    public override string Name(DiplomaticAction action) => AbilityRules.TranslateResourceString(action.Engine, text: ProposeAllianceText);

    public override string LogText(DiplomaticAction action)
    {
        string subject = AbilityRules.TranslateResourceString(action.Engine, text: AllianceProposalText);
        return Outcome(accepted: action.Source == action.Engine.StrategicMap.SeatedPlayer ? AcceptedLine(subject, engine: action.Engine) : AbilityRules.TranslateResourceString(action.Engine, text: MadeAllianceText), action: action, proposed: subject, subject: subject, otherwise: subject);
    }

    public override string LoggedSample => "SFX\\EVENTS\\MESSAGE2.WAV";

    public override void DefaultMessage(DiplomaticMessageText text, DiplomaticActionReaction reaction, DiplomaticRelation relation)
        => text.Exchange(reaction, proposedTextNumber: 106, acceptedTextNumber: 121, rejectedTextNumber: 124);

    public override void Sent(DiplomaticAction action) => Deliver(action);

    public override bool LapsesUnanswered(DiplomaticAction action)
        => Relation(action.Source, second: action.Target, engine: action.Engine) != DiplomaticRelation.Alliance;

    public override void Accepted(DiplomaticAction action)
    {
        action.Engine.StrategicMap.Players.SetDiplomaticRelation(action.Source, otherPlayer: action.Target, relation: DiplomaticRelation.Alliance);
        Broadcast(action, excludedPlayer: null, viewer: action.Source);
        RemoveTargetLog(action);
    }

    public override DiplomaticActionReaction RejectReaction(DiplomaticAction action)
        => Relation(action.Source, second: action.Target, engine: action.Engine) != DiplomaticRelation.Alliance ? DiplomaticActionReaction.Reject : DiplomaticActionReaction.Ignore;

    public override void AnswerAI(DiplomaticAction action, PlayerId? player, DiplomaticRelation relation, List<PlayerId> idealPeace, List<PlayerId> idealWar)
    {
        if (action.Engine.StrategicMap.Players[action.Target].AIControl.CanProposeAlliance(action.Source))
        {
            StrategicMap strategicMap = action.Engine.StrategicMap;
            action.Engine.Random.Seed = (strategicMap.InitialRandomSeed + strategicMap.Day + PlayerIdExtensions.ToOriginal(action.Source) + PlayerIdExtensions.ToOriginal(action.Target)) >>> 2;
            int chance = ((action.EscrowGold + action.EscrowMana) / OfferedResourceDivisor) + AcceptanceChanceBase;
            if (chance > AcceptanceChanceLimit)
            {
                chance = AcceptanceChanceLimit;
            }

            _ = action.Engine.Random.Next(Percent.Whole) < chance ? action.Accept() : action.Reject();
        }
        else
        {
            _ = action.Reject();
        }
    }

    public override int RelationModifier(DiplomaticAction action, PlayerId? player, int raceIndex)
    {
        if (Relation(action.Source, second: action.Target, engine: action.Engine) != DiplomaticRelation.Alliance)
        {
            int modifier = Relation(action.Source, second: action.Target, engine: action.Engine) == DiplomaticRelation.War ? AllianceFromWarModifier : AllianceOfferModifier;
            if (player == action.Source)
            {
                return RaceModifier(action.Target, raceIndex: raceIndex, modifier: modifier, engine: action.Engine);
            }

            if (player == action.Target)
            {
                return RaceModifier(action.Source, raceIndex: raceIndex, modifier: modifier, engine: action.Engine);
            }
        }

        return 0;
    }

    internal static string ProposeAllianceText { get; } = "Propose alliance";
    internal static string AllianceProposalText { get; } = "Alliance proposal";
    internal static string MadeAllianceText { get; } = "Made alliance";
}
