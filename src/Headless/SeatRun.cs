using System.Globalization;
using Aow.Game.Events;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;
using Microsoft.Extensions.Logging;

namespace Aow.Headless;

/// <summary>
/// A seat that another program plays in a headless run (deviations.md section 363). It answers the windows of the
/// game from <see cref="SeatQuestions"/>. A window without a clear answer ends the run with its name in the error. With
/// a recorded journal in the place of the program the run needs nobody.
/// </summary>
internal sealed class SeatRun(StrategicMap map, int seat, ISeatExchange exchange, ISeatStore store, TimeSpan? waitLimit, int? lastDay, ILogger logger) : IDisposable
{
    private static readonly TimeSpan s_replyPollDelay = TimeSpan.FromMilliseconds(20);

    private readonly SortedDictionary<string, int> _answerCounts = [with(StringComparer.Ordinal)];
    private SeatPlay? _play;
    private int _firstDecisionCount;
    private string? _openQuestion;

    /// <summary>Changes with each view and each order that is done. A run without a change for a long time is stuck.</summary>
    public int Progress => (_play?.DecisionCount ?? 0) + (_play?.DoneCount ?? 0);

    public bool IsOver => _play?.Stage == SeatStage.Over;

    public bool IsWaiting => _play?.Stage == SeatStage.Waiting;

    public object Record => new
    {
        seat,
        decisions = _play?.DecisionCount,
        orders_done = _play?.DoneCount,
        stage = _play?.Stage.Name,
        answers = _answerCounts,
        outcome = _play?.Result?.Outcome.ToString().ToLowerInvariant(),
        score = _play?.Result?.Score,
    };

    public override string ToString() => $"seat {seat} is {_play?.Stage.Name}: {_play?.StageText}";

    /// <summary>Starts the play after the activation of the map.</summary>
    public void Start()
    {
        string? refusal = SeatPlay.Refusal(map, seat: seat);
        foreach (PlayerId human in map.Players.LocalHumanPlayers)
        {
            refusal ??= human.Index == seat ? null : string.Format(CultureInfo.InvariantCulture, format: SeatText.OtherHumanSeat, arg0: human);
        }

        if (refusal is not null)
        {
            throw new ArgumentException(refusal);
        }

        _play = new SeatPlay(map, seat: seat, exchange: exchange, store: store, isPaused: false, waitLimit: waitLimit, lastDay: lastDay);
        _firstDecisionCount = _play.DecisionCount;
    }

    /// <summary>Why this run is not the recorded one although no request failed, or null. Without a record it is null.</summary>
    /// <param name="hasGameEnded">Whether the game ended. Otherwise the run stopped at the start of the current day.</param>
    public string? FindUnasked(bool hasGameEnded) => (exchange as RecordedSeatExchange)?.FindUnasked(_firstDecisionCount, endDay: hasGameEnded || IsOver ? null : map.Day);

    /// <summary>Writes the status and reads a reply. It raises and handles exceptions, and it changes nothing in the game.</summary>
    public void Exchange() => _play?.Exchange();

    /// <summary>Whether the map runs its next frame. Otherwise this call waited a moment for the other program.</summary>
    public bool Advance()
    {
        if (_play?.Advance() != false)
        {
            return true;
        }

        if (IsWaiting)
        {
            Thread.Sleep(s_replyPollDelay);
        }

        return false;
    }

    public void Answer(ExecuteEventLogInfo info)
    {
        string view = info.Log.View().Name;
        if (SeatQuestions.Answer(info.Log) is not { } answer)
        {
            string text = info.Log is MessageEventLog message ? message.Message.Text.Trim() : info.Log.GetText();
            _openQuestion ??= $"the game asks a question that has no answer yet: {view} ({info.Log.GetType().Name}) on day {map.Day}: {text}";
            return;
        }

        string key = $"{view}: {answer}";
        _answerCounts[key] = _answerCounts.GetValueOrDefault(key) + 1;
        HostLog.Information(logger, text: $"day {map.Day}, window {key}");
        info.Done?.Invoke(info.Log);
    }

    public void CheckQuestions()
    {
        if (_openQuestion is not null)
        {
            throw new InvalidOperationException(_openQuestion);
        }
    }

    public void WriteResult() => _play?.WriteResult();

    public void Dispose() => _play?.Dispose();
}
