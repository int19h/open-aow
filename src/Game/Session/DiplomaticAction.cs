// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Commands;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;
using static Aow.Rtl.DelphiAssert;

namespace Aow.Game.Session;

// Day, Source, Target, OtherPlayer, Reaction, EscrowGold, EscrowMana, EventLogID and the
// proposal (AoWE.DiplomaticProposals.cs), stored as Kind, Gold, Mana and Message
public partial class DiplomaticAction(CustomNode? owner) : EngineObject(owner), IOwned<DiplomaticActionList>, IOwnedSink<DiplomaticActionList>, ITurnCycle
{
    // A reference list holds the action and owns it only while the list saves or loads it, and
    // nothing else owns it. AcceptsOwner admits only that list, so the cast never fails.
    public new DiplomaticActionList Owner => GetOwner<DiplomaticActionList>();

    protected sealed override bool AcceptsOwner(CustomNode owner) => owner is DiplomaticActionList;

    void IOwnedSink<DiplomaticActionList>.SetOwner(DiplomaticActionList owner) => SetOwner(owner);

    // Diplomacy.pas:495
    public new const int ClassId = 131_666;
    private bool _sent;

    public int Day { get; set; }
    public PlayerId? Source { get; set; } = PlayerId.Independent;
    public PlayerId? Target { get; set; } = PlayerId.Independent;
    // The census finds it written for every kind, 255 for the kinds that name no other player.
    public PlayerId? OtherPlayer { get; set; } = PlayerId.Independent;
    public DiplomaticActionReaction Reaction { get; set; }

    public DiplomaticProposal Proposal { get; set; } = new DeclareWar();

    public int EscrowGold { get; set; }
    public int EscrowMana { get; set; }
    public int EventLogId { get; set; }

    // Diplomacy.pas:596
    // The proposal's kind is one stored byte (rwData), the discriminator of the case mapping.
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        (byte kind, int gold, int mana) = Proposal.ToFields();
        DelphiStringList message = [];
        foreach (string line in Proposal.Message)
        {
            _ = message.Add(line);
        }

        Source = persister.OptionalPlayer(name: "Source", value: Source, width: IdWidth.UnsignedByte, fallback: 0);
        Target = persister.OptionalPlayer(name: "Target", value: Target, width: IdWidth.UnsignedByte, fallback: 0);
        OtherPlayer = persister.OptionalPlayer(name: "OtherPlayer", value: OtherPlayer, width: IdWidth.UnsignedByte, fallback: 0);
        gold = persister.Int32("Gold", value: gold);
        mana = persister.Int32("Mana", value: mana);
        Span<byte> kindData = [kind];
        persister.Bytes("Kind", data: kindData);
        kind = kindData[0];
        Reaction = persister.Enum("Reaction", value: Reaction);
        persister.Lines(name: "Message", lines: message);
        // The translate stream's mode holds read, so the original ReadWrite builds the proposal
        // with the translated message there too.
        if (persister.Loading || persister.Translating())
        {
            Proposal = DiplomaticProposal.FromFields(kind, gold, mana) with { Message = DiplomaticProposal.Lines(message) };
        }
        EscrowGold = persister.Int32("EscrowGold", value: EscrowGold);
        EscrowMana = persister.Int32("EscrowMana", value: EscrowMana);
        EventLogId = persister.Int32("EventLogId", value: EventLogId);
        Day = persister.Int32("Day", value: Day);
    }

    // Diplomacy.pas:613
    public virtual void StartTurnAfterChildren(PlayerId? player)
    {
        if (PlayerIdExtensions.ToOriginal(player) == PlayerIdExtensions.ToOriginal(Source) && Reaction == DiplomaticActionReaction.None)
        {
            bool isIgnored = Proposal.LapsesUnanswered(this);
            if (isIgnored && (GetEngine().StrategicMap.PlayMode != PlayMode.Simultaneous || GetEngine().StrategicMap.Day > Day + 1))
            {
                Reaction = DiplomaticActionReaction.Ignore;
                StrategicMap strategicMap = GetEngine().StrategicMap;
                EventLog? log = strategicMap.Players.GetPlayers(Target).EventLogbook.FindId(EventLogId);
                // The assertion proves the log for the lines below.
                Assert(log is DiplomaticActionEventLog, message: "", file: "Diplomacy.pas", line: 697);
                strategicMap.Players.GetPlayers(Source).EventLogbook.AddEvent(log!);
                StrategicMap engineStrategicMap = GetEngine().StrategicMap;
                Player? sourcePlayer = engineStrategicMap.Players.GetPlayers(Source);
                engineStrategicMap.Players.GetPlayers(Source).SetGems(sourcePlayer.Gems + EscrowGold);
                StrategicMap getPlayersStrategicMap = GetEngine().StrategicMap;
                Player? sourcePlayerForMana = getPlayersStrategicMap.Players.GetPlayers(Source);
                getPlayersStrategicMap.Players.GetPlayers(Source).MagicControl.SetMana(sourcePlayerForMana.MagicControl.Mana + EscrowMana);
                EscrowGold = 0;
                EscrowMana = 0;
            }
        }
    }

    // Diplomacy.pas:992
    public virtual void ExecuteSend(DiplomaticActionTokenEvent tokenEvent)
    {
        if (Reaction == DiplomaticActionReaction.None)
        {
            (byte _, int gold, int mana) = Proposal.ToFields();
            EscrowGold = gold;
            StrategicMap strategicMap = GetEngine().StrategicMap;
            Player? sourcePlayer = strategicMap.Players.GetPlayers(Source);
            strategicMap.Players.GetPlayers(Source).SetGems(sourcePlayer.Gems - gold);
            EscrowMana = mana;
            StrategicMap engineStrategicMap = GetEngine().StrategicMap;
            Player? sourcePlayerForMana = engineStrategicMap.Players.GetPlayers(Source);
            engineStrategicMap.Players.GetPlayers(Source).MagicControl.SetMana(sourcePlayerForMana.MagicControl.Mana - mana);
            Proposal.Sent(this);
            _sent = true;
        }
    }

    // Diplomacy.pas:826
    public virtual void ExecuteAccept(DiplomaticActionTokenEvent tokenEvent)
    {
        Reaction = DiplomaticActionReaction.Accept;
        RetrieveDefaultMessage(Source, target: PlayerIdExtensions.ToOriginal(Target), other: OtherPlayer, Reaction);
        StrategicMap strategicMap = GetEngine().StrategicMap;
        Player? targetPlayer = strategicMap.Players.GetPlayers(Target);
        strategicMap.Players.GetPlayers(Target).SetGems(targetPlayer.Gems + EscrowGold);
        EscrowGold = 0;
        StrategicMap engineStrategicMap = GetEngine().StrategicMap;
        Player? targetPlayerForMana = engineStrategicMap.Players.GetPlayers(Target);
        engineStrategicMap.Players.GetPlayers(Target).MagicControl.SetMana(targetPlayerForMana.MagicControl.Mana + EscrowMana);
        EscrowMana = 0;
        ApplyRelationModifiers();
        Proposal.Accepted(this);
    }

    // Diplomacy.pas:950
    public virtual void ExecuteReject(DiplomaticActionTokenEvent tokenEvent)
    {
        Reaction = Proposal.RejectReaction(this);
        StrategicMap strategicMap = GetEngine().StrategicMap;
        Player? sourcePlayer = strategicMap.Players.GetPlayers(Source);
        strategicMap.Players.GetPlayers(Source).SetGems(sourcePlayer.Gems + EscrowGold);
        EscrowGold = 0;
        StrategicMap engineStrategicMap = GetEngine().StrategicMap;
        Player? sourcePlayerForMana = engineStrategicMap.Players.GetPlayers(Source);
        engineStrategicMap.Players.GetPlayers(Source).MagicControl.SetMana(sourcePlayerForMana.MagicControl.Mana + EscrowMana);
        EscrowMana = 0;
        RetrieveDefaultMessage(Source, target: PlayerIdExtensions.ToOriginal(Target), other: OtherPlayer, Reaction);
        // As in the original the log is read without a test. The target answers from the log that holds the proposal.
        DiplomaticActionEventLog log = GetEngine().StrategicMap.Players.GetPlayers(Target).EventLogbook.FindId<DiplomaticActionEventLog>(EventLogId)!;
        log.SetDiplomaticAction(this);
        GetEngine().StrategicMap.Players.GetPlayers(Source).EventLogbook.AddEvent(log);
    }

    // Diplomacy.pas:722
    public virtual void ExecuteAI(PlayerId? player)
    {
        DiplomaticActionReaction reaction = Reaction;
        if (reaction == DiplomaticActionReaction.None)
        {
            StrategicMap strategicMap = GetEngine().StrategicMap;
            DiplomaticRelation relation = strategicMap.Players.GetDiplomaticRelation(Source, otherPlayer: Target);
            List<PlayerId> idealPeace = [];
            List<PlayerId> idealWar = [];
            List<PlayerId> peace = [];
            List<PlayerId> war = [];
            List<PlayerId> unknown = [];
            strategicMap.Players.GetPlayers(Target).AIControl.ListPeaceWarUnknownPlayers(peace, war, unknown);
            strategicMap.Players.GetPlayers(Target).AIControl.ListIdealPeaceWarPlayers(idealPeace, war: idealWar);
            Proposal.AnswerAI(this, player, relation, idealPeace, idealWar);
        }
        else
        {
            if (reaction is DiplomaticActionReaction.Reject or DiplomaticActionReaction.Ignore)
            {
                Proposal.RefusedAI(this);
            }
        }
    }

    // Diplomacy.pas:1055
    public virtual Verdict CanSend()
    {
        (byte _, int gold, int mana) = Proposal.ToFields();
        if (Reaction != DiplomaticActionReaction.None || _sent)
        {
            return new Verdict.Refused();
        }

        StrategicMap strategicMap = GetEngine().StrategicMap;
        return strategicMap.Players.GetPlayers(Source).Gems < gold
            ? new Verdict.Refused(AbilityRules.TranslateResourceString(GetEngine(), text: GameText.NotEnoughGoldText))
            : strategicMap.Players.GetPlayers(Source).MagicControl.Mana < mana
                ? new Verdict.Refused(AbilityRules.TranslateResourceString(GetEngine(), text: GameText.NotEnoughManaText))
                : Proposal.CanSend(this);
    }

    // Diplomacy.pas:1081
    public virtual Verdict Send()
    {
        Verdict verdict = CanSend();
        if (!verdict.IsAllowed)
        {
            return verdict;
        }

        if (GetEngine().StrategicMap.Players.GetPlayers(Source).GetBusy())
        {
            return new Verdict.Refused();
        }

        Day = GetEngine().StrategicMap.Day;
        DiplomaticActionTokenEvent tokenEvent = new(null)
        {
            Holder = CreationHolder(),
            Action = this,
            Operation = 0,
        };
        TokenControl tokenEventControl = GetEngine().StrategicMap.TokenManager.TokenControls[Source];
        tokenEventControl.AddEvent(tokenEvent);
        return verdict;
    }

    // Diplomacy.pas:920
    public virtual Verdict CanAccept() => Reaction == DiplomaticActionReaction.None ? Verdict.Allow : new Verdict.Refused();

    // Diplomacy.pas:923
    public virtual Verdict Accept()
    {
        Verdict verdict = CanAccept();
        if (!verdict.IsAllowed)
        {
            return verdict;
        }

        if (GetEngine().StrategicMap.Players.GetPlayers(Target).GetBusy())
        {
            return new Verdict.Refused();
        }

        DiplomaticActionTokenEvent tokenEvent = new(null)
        {
            Holder = CreationHolder(),
            Action = this,
            Operation = 1,
        };
        TokenControl tokenEventControl = GetEngine().StrategicMap.TokenManager.TokenControls[Target];
        tokenEventControl.AddEvent(tokenEvent);
        return verdict;
    }

    // Diplomacy.pas:974
    public virtual Verdict CanReject() => Reaction == DiplomaticActionReaction.None ? Verdict.Allow : new Verdict.Refused();

    // Diplomacy.pas:977
    public virtual Verdict Reject()
    {
        Verdict verdict = CanReject();
        if (!verdict.IsAllowed)
        {
            return verdict;
        }

        if (GetEngine().StrategicMap.Players.GetPlayers(Target).GetBusy())
        {
            return new Verdict.Refused();
        }

        DiplomaticActionTokenEvent tokenEvent = new(null)
        {
            Holder = CreationHolder(),
            Action = this,
            Operation = 2,
        };
        TokenControl tokenEventControl = GetEngine().StrategicMap.TokenManager.TokenControls[Target];
        tokenEventControl.AddEvent(tokenEvent);
        return verdict;
    }

    // Diplomacy.pas:505
    public string GetName(PlayerId? player) => Proposal.Name(this);

    // Diplomacy.pas:527
    public int GetRelationModifier(PlayerId? player, int raceIndex) => Proposal.RelationModifier(this, player, raceIndex: raceIndex);

    // Diplomacy.pas:707
    public DiplomaticActionEventLog CreateEventLog()
    {
        DiplomaticActionEventLog log = new(null, holder: CreationHolder()) { Day = GetEngine().StrategicMap.Day };
        log.SetDiplomaticAction(this);

        return log;
    }

    // Diplomacy.pas:938
    public void UpdateAIDiplomaticActionsLog(PlayerId? player)
    {
        Player? recordingPlayer = GetEngine().StrategicMap.Players.GetPlayers(player);
        if (recordingPlayer.PlayerType is (>= PlayerType.Cpu1 and <= PlayerType.Cpu3) or PlayerType.Cpu4 or PlayerType.Cpu5)
        {
            DiplomaticAction action = Copy<DiplomaticAction>(GetEngine());
            action.Proposal = action.Proposal with { Message = [] };
            _ = GetEngine().StrategicMap.Players.GetPlayers(player).DiplomaticActions.AddChild(action);
        }
    }

    private static void RetrieveDefaultDiplomaticActionMessage(PlayerId? source, PlayerId? target, int otherPlayerNumber, DiplomaticProposal proposal, DiplomaticActionReaction reaction, DelphiStringCollection text, GameEngine engine)
    {
        text.Clear();
        TextControl textControl = engine.GamePack.TextControl;
        StrategicMap strategicMap = engine.StrategicMap;
        DiplomaticRelation diplomaticRelation = strategicMap.Players.GetDiplomaticRelation(source, otherPlayer: target);
        Player? sourcePlayer = strategicMap.Players.GetPlayers(source);
        string sourceRace = AbilityRules.TranslateResourceString(engine, text: GameTables.RaceNamesPluralTexts[sourcePlayer.RequiredRace]);
        Player? targetPlayer = engine.StrategicMap.Players.GetPlayers(target);
        string targetRace = AbilityRules.TranslateResourceString(engine, text: GameTables.RaceNamesPluralTexts[targetPlayer.RequiredRace]);
        string otherRace;
        if (otherPlayerNumber > 0)
        {
            Player? otherPlayer = engine.StrategicMap.Players.GetPlayers(otherPlayerNumber);
            otherRace = AbilityRules.TranslateResourceString(engine, text: GameTables.RaceNamesPluralTexts[otherPlayer.RequiredRace]);
        }
        else
        {
            otherRace = "";
        }
        Player? sourcePlayerForAlignment = engine.StrategicMap.Players.GetPlayers(source);
        Alignment alignment = engine.GamePack.RaceResources.GetRaceResource(sourcePlayerForAlignment.PlayerRace).Alignment;
        proposal.DefaultMessage(new DiplomaticMessageText(alignment: (alignment is not (Alignment.PureGood or Alignment.Good)) ? ((alignment is not (Alignment.Evil or Alignment.PureEvil))
            ? 1
            : 2)
            : 0, textControl: textControl, sourceRace: sourceRace, targetRace: targetRace, otherRace: otherRace, text: text), reaction, relation: diplomaticRelation);
    }
}
