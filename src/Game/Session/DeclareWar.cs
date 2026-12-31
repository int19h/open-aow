using Aow.Game.Magic.Abilities;

using Aow.Game.World.Map;

namespace Aow.Game.Session;

// Kind 0: the source declares war on the target.
public sealed record DeclareWar : DiplomaticProposal
{
    public const byte Kind = 0;

    public override (byte Kind, int Gold, int Mana) ToFields() => (Kind, 0, 0);

    public override ProposalView View => ProposalView.Notice;

    public override int Icon => 9;

    public override string Name(DiplomaticAction action) => AbilityRules.TranslateResourceString(action.Engine, text: GameText.DeclareWarText);

    public override string LogText(DiplomaticAction action) => AbilityRules.TranslateResourceString(action.Engine, text: GameTables.WarText);

    public override int MiddleIcon(DiplomaticAction action) => 0x15;

    public override void DefaultMessage(DiplomaticMessageText text, DiplomaticActionReaction reaction, DiplomaticRelation relation)
        => text.Proposing(relation == DiplomaticRelation.Unknown ? 151 : 100);

    public override void Sent(DiplomaticAction action)
    {
        action.ApplyRelationModifiers();
        StrategicMap strategicMap = action.Engine.StrategicMap;
        strategicMap.Players[action.Target].PlayerSeen(PlayerId.FromOriginal((sbyte)(byte)PlayerIdExtensions.ToOriginal(action.Source)));
        strategicMap.Players.SetDiplomaticRelation(action.Source, otherPlayer: action.Target, relation: DiplomaticRelation.War);
        if (action.Source == action.Engine.StrategicMap.SeatedPlayer)
        {
            string warDeclared = AbilityRules.TranslateResourceString(action.Engine, text: s_warDeclaredText);
            action.Engine.StrategicMap.ShowMessage(warDeclared);
        }

        Broadcast(action, excludedPlayer: null, viewer: action.Target);
    }

    public override void AnswerAI(DiplomaticAction action, PlayerId? player, DiplomaticRelation relation, List<PlayerId> idealPeace, List<PlayerId> idealWar)
        => action.UpdateAIDiplomaticActionsLog(player);

    public override int RelationModifier(DiplomaticAction action, PlayerId? player, int raceIndex)
    {
        return player == action.Source && Relation(action.Source, second: action.Target, engine: action.Engine) != DiplomaticRelation.War
? RaceModifier(modifier: Relation(action.Source, second: action.Target, engine: action.Engine) == DiplomaticRelation.Alliance
                ? AllianceBreakToWarModifier
                : WarDeclarationModifier, other: action.Target, raceIndex: raceIndex, engine: action.Engine)
            : player == action.Target && Relation(action.Source, second: action.Target, engine: action.Engine) != DiplomaticRelation.War && action.Engine.StrategicMap.Players[action.Source].PlayerRace == raceIndex
            ? WarDeclarationModifier
            : 0;
    }

    private static readonly string s_warDeclaredText = "War declared";
}
