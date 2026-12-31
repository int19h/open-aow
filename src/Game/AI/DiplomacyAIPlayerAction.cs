// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;

using Aow.Game.Session;

using Aow.Game.World.Map;

namespace Aow.Game.AI;

public class DiplomacyAIPlayerAction(CustomNode? owner) : AIPlayerAction(owner), IAIPlayerActionClass
{
    private const int DiplomacyActionChance = 30;
    private const int DiplomacyActionCooldownDays = 12;
    private const int PeaceRelationWeight = 5;
    private const int AllianceRelationWeight = 10;
    private const int WarMajorityMargin = 2;

    private readonly record struct PeaceCandidate(PlayerId Player, int Score);

    private PlayerId? _nextPlayer = PlayerId.Independent;

    // Diplomacy.pas:1549
    public override bool Activate()
    {
        bool result = base.Activate();
        _nextPlayer = PlayerId.Independent;
        return result;
    }

    // Diplomacy.pas:1699
    public override bool Process()
    {
        _ = base.Process();
        if (Control.Player.PlayerIndex != PlayerId.Independent)
        {
            while (true)
            {
                StrategicMap strategicMap = Engine.StrategicMap;
                int count = strategicMap.Players.Count;
                if (!(PlayerIdExtensions.ToOriginal(_nextPlayer) < count && !Control.Player.IsBusy))
                {
                    break;
                }

                _nextPlayer = PlayerId.FromOriginal((sbyte)(PlayerIdExtensions.ToOriginal(_nextPlayer) + 1));
                while (true)
                {
                    int playerCount = strategicMap.Players.Count;
                    if (!(PlayerIdExtensions.ToOriginal(_nextPlayer) < playerCount && (Control.Player.GetFirstDaySeen(PlayerId.FromOriginal((sbyte)(byte)PlayerIdExtensions.ToOriginal(_nextPlayer))) is null || Control.Player.PlayerIndex == _nextPlayer)))
                    {
                        break;
                    }

                    _nextPlayer = PlayerId.FromOriginal((sbyte)(PlayerIdExtensions.ToOriginal(_nextPlayer) + 1));
                }

                int playerCountBeforeDiplomacy = strategicMap.Players.Count;
                if (PlayerIdExtensions.ToOriginal(_nextPlayer) < playerCountBeforeDiplomacy)
                {
                    _ = ExecuteDiplomacy(_nextPlayer);
                }
            }

            int playerCountAfterDiplomacy = Engine.StrategicMap.Players.Count;
            return PlayerIdExtensions.ToOriginal(_nextPlayer) < playerCountAfterDiplomacy;
        }
        else
        {
            return false;
        }
    }

    // Diplomacy.pas:1552
    public DiplomaticAction? CreateDA(DiplomaticProposal action, PlayerId? target, int other, int minDays)
    {
        sbyte playerNumber = (sbyte)PlayerIdExtensions.ToOriginal(Control.Player.PlayerIndex);
        DiplomaticAction? lastAction = Engine.StrategicMap.Players[playerNumber].DiplomaticActions.FindLastAction(action.ToFields().Kind, reaction: DiplomaticActionReaction.None, source: PlayerId.FromOriginal(playerNumber), target, otherPlayerNumber: other);
        return lastAction is null || Engine.StrategicMap.Day - lastAction.Day >= minDays
            ? Engine.StrategicMap.Players[playerNumber].CreateDiplomaticAction(action, target, other: PlayerId.FromOriginal(other))
            : null;
    }

    // Diplomacy.pas:1563
    public bool ExecuteDiplomacy(PlayerId? player)
    {
        // { Original bug: the result remains False even when an action is sent. }
        DiplomaticAction? action = null;
        int source = PlayerIdExtensions.ToOriginal(Control.Player.PlayerIndex);
        List<PlayerId> idealPeace = [];
        List<PlayerId> idealWar = [];
        List<PlayerId> peace = [];
        List<PlayerId> war = [];
        List<PlayerId> unknown = [];
        Control.ListPeaceWarUnknownPlayers(peace, war, unknown);
        Control.ListIdealPeaceWarPlayers(idealPeace, war: idealWar);
        // No list holds the none value.
        PlayerId otherId = player ?? PlayerId.FromInt32(PlayerId.NoneValue);
        int index;
        switch (Engine.StrategicMap.Players.GetDiplomaticRelation(PlayerId.FromOriginal((sbyte)(byte)source), otherPlayer: player))
        {
            case DiplomaticRelation.Unknown:
                if (idealPeace.IndexOf(otherId) != -1)
                {
                    action = Control.CanOfferPeace(player)
                        ? CreateDA(new OfferPeace(), target: player, other: -1, minDays: 10)
                        : CreateDA(new DeclareWar(), target: player, other: -1, minDays: -1);
                }

                if (idealWar.IndexOf(otherId) != -1)
                {
                    action = Control.CanDeclareWar(player)
                        ? CreateDA(new DeclareWar(), target: player, other: -1, minDays: -1)
                        : CreateDA(new OfferPeace(), target: player, other: -1, minDays: 10);
                }

                break;
            case DiplomaticRelation.Peace:
                if (!Control.CanOfferPeace(player) && idealWar.IndexOf(otherId) != -1)
                {
                    StrategicMap strategicMap = Engine.StrategicMap;
                    Engine.Random.Seed = strategicMap.InitialRandomSeed + strategicMap.Day + source;
                    index = Engine.Random.Next(idealWar.Count);
                    if (idealWar[index] == otherId)
                    {
                        action = CreateDA(new DeclareWar(), target: player, other: -1, minDays: -1);
                    }
                }
                else
                {
                    if (Control.CanProposeAlliance(player))
                    {
                        StrategicMap engineStrategicMap = Engine.StrategicMap;
                        Engine.Random.Seed = (engineStrategicMap.InitialRandomSeed + engineStrategicMap.Day + source) >>> 2;
                        if (Engine.Random.Next(Percent.Whole) < DiplomacyActionChance)
                        {
                            action = CreateDA(new ProposeAlliance(), target: player, other: -1, minDays: 10);
                        }
                    }
                }

                break;
            case DiplomaticRelation.Alliance:
                if (!Control.CanOfferPeace(player) && idealWar.IndexOf(otherId) != -1)
                {
                    StrategicMap initialRandomSeedStrategicMap = Engine.StrategicMap;
                    Engine.Random.Seed = initialRandomSeedStrategicMap.InitialRandomSeed + initialRandomSeedStrategicMap.Day + source + 1;
                    index = Engine.Random.Next(idealWar.Count);
                    if (idealWar[index] == otherId)
                    {
                        action = CreateDA(new BreakAlliance(), target: player, other: -1, minDays: -1);
                    }
                }

                break;
            case DiplomaticRelation.War:
                if (!Control.CanDeclareWar(player))
                {
                    List<PeaceCandidate> candidates = [];
                    int score;
                    PlayerId candidate;
                    for (int i = 0, last = idealPeace.Count - 1; i <= last; i++)
                    {
                        candidate = idealPeace[i];
                        if (war.IndexOf(candidate) != -1 && Control.CanOfferPeace(candidate))
                        {
                            action = Engine.StrategicMap.Players[source].DiplomaticActions.FindLastAction(OfferPeace.Kind, reaction: DiplomaticActionReaction.None, source: PlayerId.FromOriginal(source), target: candidate, otherPlayerNumber: -1);
                            if (action is null || Engine.StrategicMap.Day - action.Day > DiplomacyActionCooldownDays)
                            {
                                score = -i;
                                StrategicMap getDiplomaticRelationCountStrategicMap = Engine.StrategicMap;
                                score -= getDiplomaticRelationCountStrategicMap.Players.GetDiplomaticRelationCount(candidate, relations: DiplomaticRelations.Peace) * PeaceRelationWeight;
                                score -= getDiplomaticRelationCountStrategicMap.Players.GetDiplomaticRelationCount(candidate, relations: DiplomaticRelations.Alliance) * AllianceRelationWeight;
                                candidates.Add(new PeaceCandidate(candidate, Score: score));
                            }

                            action = null;
                        }
                    }

                    if (candidates.Count == 0 && war.Count - peace.Count > WarMajorityMargin)
                    {
                        for (int j = 0, last = idealWar.Count - 1; j <= last; j++)
                        {
                            candidate = idealWar[j];
                            if (war.IndexOf(candidate) != -1)
                            {
                                action = Engine.StrategicMap.Players[source].DiplomaticActions.FindLastAction(OfferPeace.Kind, reaction: DiplomaticActionReaction.None, source: PlayerId.FromOriginal(source), target: candidate, otherPlayerNumber: -1);
                                if (action is null || Engine.StrategicMap.Day - action.Day > DiplomacyActionCooldownDays)
                                {
                                    score = j;
                                    StrategicMap playersStrategicMap = Engine.StrategicMap;
                                    score -= playersStrategicMap.Players.GetDiplomaticRelationCount(candidate, relations: DiplomaticRelations.Peace) * PeaceRelationWeight;
                                    score -= playersStrategicMap.Players.GetDiplomaticRelationCount(candidate, relations: DiplomaticRelations.Alliance) * AllianceRelationWeight;
                                    candidates.Add(new PeaceCandidate(candidate, Score: score));
                                }

                                action = null;
                            }
                        }
                    }

                    if (candidates.Count != 0)
                    {
                        candidates.SortDelphiDescending(key: peaceCandidate => peaceCandidate.Score);
                        if (candidates[0].Player == otherId)
                        {
                            action = CreateDA(new OfferPeace(), target: candidates[0].Player, other: -1, minDays: -1);
                        }
                    }
                }

                break;
            default:
                break;
        }

        if (action is not null)
        {
            _ = action.Send();
        }

        return false;
    }

    // Diplomacy.pas:1546
    public static new int Priority => 14;
}
