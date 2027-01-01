using Aow.Game.Combat;
using Aow.Game.Events;

namespace Aow.Game.Seats;

/// <summary>
/// The answers to the windows of the game in a run without a player. A notice is read, a battle is fast, and an offer
/// that costs something is declined. A question outside the table has no clear answer, and the run stops on it.
/// </summary>
public static class SeatQuestions
{
    private const string Read = "read";
    private const string Declined = "declined";
    private const string PutOff = "left open";

    private static readonly Dictionary<EventView, Func<EventLog, string?>> s_answers = new()
    {
        [EventView.None] = Notice,
        [EventView.Acknowledge] = Notice,
        [EventView.Combat] = Notice,
        [EventView.ArmyEvent] = Notice,
        [EventView.CityRebellion] = Notice,
        [EventView.GameOver] = Notice,
        [EventView.ReceivedMessage] = Notice,
        [EventView.NewTurn] = Notice,
        [EventView.InformationBook] = Notice,
        [EventView.SpellResearched] = Notice,
        [EventView.OutOfMana] = Notice,
        [EventView.ArmyInfo] = Notice,
        [EventView.HeroInfo] = Notice,
        [EventView.Tutorial] = Notice,
        [EventView.FlagMessage] = Notice,
        [EventView.Help] = Notice,
        [EventView.ItemsFound] = Notice,
        [EventView.CityProduction] = Notice,
        [EventView.ProductionPlace] = Notice,
        [EventView.StartResearch] = LeaveOpen,
        [EventView.HeroUpgrade] = LeaveOpen,
        [EventView.DiplomaticAction] = LeaveOpen,
        [EventView.HeroJoin] = Decline,
        [EventView.HeroNegotiation] = Decline,
        [EventView.PartyJoin] = Decline,
        [EventView.CityNegotiation] = Decline,
        [EventView.PrisonerHero] = Decline,
        [EventView.PrisonersJoin] = Decline,
        [EventView.WizardsTower] = static _ => Declined,
        [EventView.Arena] = static _ => Declined,
        [EventView.CombatType] = ChooseFastBattle,
        [EventView.Message] = AnswerMessage,
    };

    /// <summary>Gives the clear answer to a window of the game.</summary>
    /// <returns>What the answer was, or null when the question has none.</returns>
    public static string? Answer(EventLog log) => s_answers.TryGetValue(log.View(), out Func<EventLog, string?>? answer) ? answer(log) : null;

    /// <summary>Whether a run without a player has an answer for a window.</summary>
    internal static bool HasAnswer(EventView view) => s_answers.ContainsKey(view);

    private static string? Notice(EventLog log) => Read;

    private static string? LeaveOpen(EventLog log) => PutOff;

    private static string? Decline(EventLog log) => log is JoinEventLog offer && offer.Cancel() ? Declined : null;

    private static string? ChooseFastBattle(EventLog log)
    {
        ((CombatTypeRequestEventLog)log).Select(CombatType.Fast);
        return "fast battle";
    }

    private static string? AnswerMessage(EventLog log) => log switch
    {
        MessageEventLog { Buttons: MessageEventLogButtons.Ok } message when message.Ok() => Read,
        EnterCaveEventLog cave when cave.No() => Declined,
        _ => null,
    };
}
