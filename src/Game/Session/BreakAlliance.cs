
using Aow.Game.Magic.Abilities;

namespace Aow.Game.Session;

// Kind 6: the source ends its alliance with the target.
public sealed record BreakAlliance : DiplomaticProposal
{
    public const byte Kind = 6;

    public override (byte Kind, int Gold, int Mana) ToFields() => (Kind, 0, 0);

    public override ProposalView View => ProposalView.Notice;

    public override int Icon => 8;

    public override string Name(DiplomaticAction action) => AbilityRules.TranslateResourceString(action.Engine, text: GameText.BreakAllianceText);

    public override string LogText(DiplomaticAction action) => AbilityRules.TranslateResourceString(action.Engine, text: AllianceBrokenText);

    public override void DefaultMessage(DiplomaticMessageText text, DiplomaticActionReaction reaction, DiplomaticRelation relation)
        => text.Proposing(109);

    public override void Sent(DiplomaticAction action)
    {
        action.ApplyRelationModifiers();
        action.Engine.StrategicMap.Players.SetDiplomaticRelation(action.Source, otherPlayer: action.Target, relation: DiplomaticRelation.Peace);
        if (action.Source == action.Engine.StrategicMap.SeatedPlayer)
        {
            string allianceBroken = AbilityRules.TranslateResourceString(action.Engine, text: AllianceBrokenText);
            action.Engine.StrategicMap.ShowMessage(allianceBroken);
        }

        Broadcast(action, excludedPlayer: null, viewer: action.Target);
    }

    public override int RelationModifier(DiplomaticAction action, PlayerId? player, int raceIndex)
        => player == action.Source && Relation(action.Source, second: action.Target, engine: action.Engine) == DiplomaticRelation.Alliance
            ? RaceModifier(action.Target, raceIndex: raceIndex, modifier: AllianceBreakModifier, engine: action.Engine)
            : 0;

    internal static string AllianceBrokenText { get; } = "Alliance broken";
}
