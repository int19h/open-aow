
using Aow.Game.Magic.Abilities;

namespace Aow.Game.Session;

// Kind 5: the source pays the target a tribute.
public sealed record MakeTribute(int Gold = 0, int Mana = 0) : OfferProposal(Gold, Mana)
{
    private const int AcceptanceRollRange = 200;
    private const int AcceptanceRollBase = 50;

    public const byte Kind = 5;

    public override (byte Kind, int Gold, int Mana) ToFields() => (Kind, Gold, Mana);

    public override int Icon => 48;

    public override string Name(DiplomaticAction action) => AbilityRules.TranslateResourceString(action.Engine, text: MakeTributeText);

    public override string LogText(DiplomaticAction action)
    {
        string subject = AbilityRules.TranslateResourceString(action.Engine, text: TributeText);
        return Outcome(action, proposed: subject, subject, accepted: AcceptedLine(subject, engine: action.Engine), otherwise: "");
    }

    public override string LoggedSample => "SFX\\EVENTS\\MESSAGE2.WAV";

    public override void DefaultMessage(DiplomaticMessageText text, DiplomaticActionReaction reaction, DiplomaticRelation relation)
        => text.Exchange(reaction, proposedTextNumber: 118, acceptedTextNumber: 133, rejectedTextNumber: 136);

    public override Verdict CanSend(DiplomaticAction action)
        => Gold == 0 && Mana == 0
            ? new Verdict.Refused(AbilityRules.TranslateResourceString(action.Engine, text: NoGoldManaSpecifiedText))
            : Verdict.Allow;

    public override void Sent(DiplomaticAction action) => Deliver(action);

    public override bool LapsesUnanswered(DiplomaticAction action) => true;

    public override void Accepted(DiplomaticAction action) => ReturnToSource(action);

    public override void AnswerAI(DiplomaticAction action, PlayerId? player, DiplomaticRelation relation, List<PlayerId> idealPeace, List<PlayerId> idealWar)
    {
        _ = relation is DiplomaticRelation.Peace or DiplomaticRelation.Alliance
            ? action.Accept()
            : action.Engine.StrategicMap.Random(AcceptanceRollRange) + AcceptanceRollBase < Gold + Mana ? action.Accept() : action.Reject();
    }

    internal static string MakeTributeText { get; } = "Make tribute";
    internal static string NoGoldManaSpecifiedText { get; } = "No gold/mana specified";
    internal static string TributeText { get; } = "Tribute";
}
