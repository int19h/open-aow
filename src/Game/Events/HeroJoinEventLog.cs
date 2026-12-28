// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.AI;
using Aow.Game.Commands;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Events;

// { Interface declaration run owned by P2. }
public partial class HeroJoinEventLog(CustomNode? owner, EngineObject holder) : JoinEventLog(owner, holder: holder)
{
    public new const int ClassId = 131_828;

    // Hero.PAS:116
    public override bool Execute(bool isImmediate, ExecuteTrigger trigger, ExecuteDoneEvent? done)
    {
        if (IsOfferOpen())
        {
            bool executeNow = trigger == ExecuteTrigger.User;
            executeNow = executeNow || (Engine.StrategicMap.PlayMode == PlayMode.Turn && Engine.Registry.GetClassicWindowPopupEvents().Contains(WindowPopupEvents.HeroJoin));
            executeNow = executeNow || (Engine.StrategicMap.PlayMode == PlayMode.Simultaneous && Engine.Registry.GetSimultaneousWindowPopupEvents().Contains(WindowPopupEvents.HeroJoin));
            return executeNow && base.Execute(isImmediate, trigger, done);
        }
        else
        {
            return false;
        }
    }

    private bool IsOfferOpen()
        => Engine.StrategicMap.UnitControl.FindUnit<Hero>(FirstUnitId) is { } hero && hero.Player == PlayerId.Independent && hero.OfferToJoin(Player);

    public override bool IsDueAfterBattle(PlayerId? seat, bool hasFallen) => base.IsDueAfterBattle(seat, hasFallen) && IsOfferOpen();

    // Hero.PAS:148
    public override Verdict Accept()
    {
        Verdict verdict = base.Accept();
        if (verdict.IsAllowed && !Engine.StrategicMap.Players.GetPlayers(Player).IsBusy)
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            // The dialog and ExecuteAI look up the hero before they accept.
            Troop troop = strategicMap.UnitControl.FindUnit(FirstUnitId)!;
            MapCoordinate unitLocation = troop.Location;
            int locationX = unitLocation.X;
            int locationY = unitLocation.Y;
            int locationMapLevel = unitLocation.MapLevel;
            MapCoordinate location = new((sbyte)locationX, (sbyte)locationY, (sbyte)locationMapLevel);
            NegotiateTokenEvent tokenEvent = new(null)
            {
                Holder = CreationHolder(),
                Player = Player,
                Object = NegotiateObject.Army,
                Gold = Gold,
                Offer = NegotiateTokenEvent.NegotiateOffer.OfferBribe,
                Location = new MapCoordinate(unchecked((sbyte)(byte)location.X), unchecked((sbyte)(byte)location.Y), unchecked((sbyte)(byte)location.MapLevel)),
                Mode = NegotiateModes.None,
                Result = NegotiateTokenEvent.NegotiateResult.Accept,
                EventLogId = JoinIndex.ToOriginal(),
            };
            TokenControl tokenEventControl = strategicMap.TokenManager.GetTokenControl(Player);
            tokenEventControl.AddEvent(tokenEvent);
        }

        return verdict;
    }

    // Hero.PAS:132
    // The AI reaches this through THeroEmergeEventLog.ExecuteAI(), not through the virtual
    // ExecuteAI(sbyte) of 9.6-3, which this class leaves as the no-op (AI.pas:1626 never
    // dispatched on it).
    public bool ExecuteAI()
    {
        if (IsOfferOpen())
        {
            StrategicMap strategicMap = Engine.StrategicMap;
            Player? ownPlayer = strategicMap.Players.GetPlayers(Player);
            if (strategicMap.Players.GetPlayers(Player).AIBudget.RequestBudgetExpense(Gold, mana: 0, budget: ownPlayer.AIBudget.DefaultBudget, usePool: true))
            {
                if (Accept().IsAllowed)
                {
                    StrategicMap engineStrategicMap = Engine.StrategicMap;
                    Player? ownPlayerForExpense = engineStrategicMap.Players.GetPlayers(Player);
                    _ = engineStrategicMap.Players.GetPlayers(Player).AIBudget.BudgetExpenseMade(Gold, mana: 0, budget: ownPlayerForExpense.AIBudget.DefaultBudget, mode: AIBudgetManager.ExpenseMode.BudgetThenPool);
                }

                return true;
            }
        }

        return false;
    }
}
