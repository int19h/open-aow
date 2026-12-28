using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;

namespace Aow.Game.Session;

// Kind 9: the source asks the target to declare war on the other player.
public sealed record SuggestWarDeclaration(int Gold = 0, int Mana = 0) : OfferProposal(Gold, Mana)
{
    public const byte Kind = 9;

    public override (byte Kind, int Gold, int Mana) ToFields() => (Kind, Gold, Mana);

    public override int Icon => 47;

    public override string Name(DiplomaticAction action)
    {
        string name = action.Engine.StrategicMap.Players.GetPlayers(action.OtherPlayer).GetName();
        return AbilityRules.Format(AbilityRules.TranslateResourceString(action.Engine, text: s_suggestWarFormat), arguments: [name]);
    }

    public override string LogText(DiplomaticAction action)
    {
        string subject = AbilityRules.TranslateResourceString(action.Engine, text: GameText.DeclareWarText);
        return Outcome(action, proposed: AbilityRules.TranslateResourceString(action.Engine, text: DeclareWarSuggestionText), subject, accepted: AcceptedLine(subject, engine: action.Engine), otherwise: "");
    }

    public override int MiddleIcon(DiplomaticAction action)
        => action.Reaction == DiplomaticActionReaction.Accept ? 0x15 : 0x16;

    public override void DefaultMessage(DiplomaticMessageText text, DiplomaticActionReaction reaction, DiplomaticRelation relation)
        => text.Exchange(reaction, proposedTextNumber: 157, acceptedTextNumber: 145, rejectedTextNumber: 148, mentionsOther: true);

    public override void Sent(DiplomaticAction action) => Deliver(action);

    public override bool LapsesUnanswered(DiplomaticAction action)
        => Relation(action.Target, second: action.OtherPlayer, engine: action.Engine) != DiplomaticRelation.War;

    public override void Accepted(DiplomaticAction action)
    {
        if (Relation(action.Target, second: action.OtherPlayer, engine: action.Engine) != DiplomaticRelation.War)
        {
            StrategicMap strategicMap = action.Engine.StrategicMap;
            strategicMap.Players.GetPlayers(action.OtherPlayer).PlayerSeen(PlayerId.FromOriginal((sbyte)(byte)PlayerIdExtensions.ToOriginal(action.Target)));
            strategicMap.Players.SetDiplomaticRelation(action.Target, otherPlayer: action.OtherPlayer, relation: DiplomaticRelation.War);
            DiplomaticAction? war = action.Engine.StrategicMap.Players.GetPlayers(action.Target).CreateDiplomaticAction(new DeclareWar(), target: action.OtherPlayer, other: null);
            if (war is not null)
            {
                Broadcast(war, excludedPlayer: action.Source, viewer: action.OtherPlayer);
            }
        }

        ReturnToSource(action);
    }

    public override DiplomaticActionReaction RejectReaction(DiplomaticAction action)
        => Relation(action.Target, second: action.OtherPlayer, engine: action.Engine) != DiplomaticRelation.War ? DiplomaticActionReaction.Reject : DiplomaticActionReaction.Ignore;

    public override void AnswerAI(DiplomaticAction action, PlayerId? player, DiplomaticRelation relation, List<PlayerId> idealPeace, List<PlayerId> idealWar)
    {
        _ = Relation(action.Target, second: action.OtherPlayer, engine: action.Engine) == DiplomaticRelation.War
            ? action.Accept()
            : action.OtherPlayer is { } otherPlayer && idealWar.Contains(otherPlayer)
                ? action.Engine.StrategicMap.Players.GetPlayers(action.Target).AIControl.CanDeclareWar(action.OtherPlayer)
                    ? action.Engine.StrategicMap.Random(5) == 1 && action.Engine.StrategicMap.Random(550) + 250 < action.EscrowGold + action.EscrowMana
                        ? action.Accept()
                        : action.Reject()
                    : action.Reject()
                : action.Reject();
    }

    public override int RelationModifier(DiplomaticAction action, PlayerId? player, int raceIndex)
    {
        return player == action.Target && Relation(action.Target, second: action.OtherPlayer, engine: action.Engine) != DiplomaticRelation.War
? RaceModifier(modifier: Relation(action.Target, second: action.OtherPlayer, engine: action.Engine) == DiplomaticRelation.Alliance
                ? -60
                : -20, other: action.OtherPlayer, raceIndex: raceIndex, engine: action.Engine)
            : 0;
    }

    private static readonly string s_suggestWarFormat = "Suggest war with %s";

    internal static string DeclareWarSuggestionText { get; } = "Declare war suggestion";
}
