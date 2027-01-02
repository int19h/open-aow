using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Game.Commands;
using Aow.Game.Host;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Seats;

/// <summary>
/// Plays one human seat of a map with the replies of another program (deviations.md section 363). The host calls
/// <see cref="Exchange"/> and then <see cref="Advance"/> before each frame of the map. Advance returns false while
/// the seat has to decide, and the host leaves that frame out, so the wait changes nothing in the game. The journal
/// holds each decision. A play of a loaded game goes on from the journal that lies beside the save.
/// </summary>
public sealed class SeatPlay : IDisposable
{
    // The first reply that does not fit leaves one more try.
    private const int UnusableReplyLimit = 2;

    /// <summary>
    /// The views of one day at most. The largest day of the matches that were played had 11, with one step for each
    /// order. A program that repeats an order that fails would go on without an end.
    /// </summary>
    internal const int LongestDay = 33;

    private readonly StrategicMap _map;
    private readonly EngineHooks _hooks;
    private readonly PlayerId _seat;
    private readonly ISeatExchange _exchange;
    private readonly SeatScout _scout;
    private readonly ISeatStore _store;
    private readonly GameEngine _engine;
    private readonly TimeSpan? _waitLimit;
    private readonly int? _lastDay;
    private readonly List<SeatJournalEntry> _journal = [];
    private readonly int _number;
    private readonly string? _unsupported;
    private bool _isReplyPlaceEmpty;

    // The open decision. EndDecision clears all of it, so nothing of one reply reaches the next.
    private SeatView? _view;
    private SeatReply? _reply;
    private int _nextOrder;
    private bool _isStepRequested;
    private int _unusableReplyCount;
    private bool _isDayFull;

    // The time that the seat waited on one day. It runs only while the player lets the orders run.
    private TimeSpan _waitedTime;
    private int _waitDay;
    private long? _waitTimestamp;

    // An order that the game carries out goes to its end, also when the player drops the rest of its reply.
    private SeatOrder? _running;

    // The token event of that order, until the game executed it.
    private TokenEvent? _runningEvent;

    // An order of a loaded reply that a save interrupted and that goes on when its turn comes.
    private SeatOrder? _interrupted;
    private bool _startsOrder;
    private bool _hasNews = true;
    private bool _isDisposed;

    /// <summary>Starts to play a seat.</summary>
    /// <param name="store">Keeps the journal, and the play beside each save.</param>
    /// <param name="isPaused">Whether the player starts each order of the first reply with Step.</param>
    /// <param name="waitLimit">How long the seat waits for replies on one day before the game ends its turn. Null waits without an end. A paused play has no limit.</param>
    /// <param name="lastDay">The day after which the match ends with a score. Null keeps the limit of the save, or has none.</param>
    public SeatPlay(StrategicMap map, int seat, ISeatExchange exchange, ISeatStore store, bool isPaused, TimeSpan? waitLimit, int? lastDay = null)
    {
        _map = map;
        _engine = map.Engine;
        _hooks = _engine.Hooks;
        _seat = PlayerId.FromInt32(seat);
        _exchange = exchange;
        _store = store;
        _waitLimit = waitLimit;
        IsPaused = isPaused;
        _unsupported = Refusal(map, seat: seat);
        Stage = _unsupported is null ? SeatStage.Watching : SeatStage.Unsupported;
        (SeatCheckpoint? checkpoint, SeatSightings? sightings) = _unsupported is null ? LoadCheckpoint() : default;
        _scout = new SeatScout(map, seat: _seat, previous: sightings);
        SeatJournalEntry.Started? previous = checkpoint?.Journal.OfType<SeatJournalEntry.Started>().LastOrDefault();
        _number = exchange.StartPlay(previous?.Play ?? 0);
        _lastDay = lastDay ?? previous?.LastDay;
        if (_unsupported is not null)
        {
            return;
        }

        _journal.AddRange(checkpoint?.Journal ?? []);
        _store.StartJournal(_journal);
        Record(new SeatJournalEntry.Started(_number, Seat: seat, Day: map.Day, IsLoaded: map.IsContinued, LastDay: _lastDay));
        if (checkpoint is not null)
        {
            Restore(checkpoint);
        }

        _hooks.TokenEventAdded += TokenEventAdded;
        _hooks.TokenEventExecuted += TokenEventExecuted;
        _hooks.GameSaved += GameSaved;
        _hooks.EventLogOpening += EventLogOpening;
    }

    /// <summary>The state of the play changed. The window draws it again.</summary>
    public event EventHandler? Changed;

    public SeatStage Stage { get; private set; }

    /// <summary>What the stage means, for the player.</summary>
    public string StageText => _unsupported ?? (Result is { } result ? Text(SeatText.MatchIsOver, result.Day, SeatText.OutcomeOf(result.Outcome)) : Stage.Text);

    /// <summary>How the match ended for the seat, or null while it goes on.</summary>
    public SeatResult? Result { get; private set; }

    public bool IsPaused { get; private set; }

    public bool IsTakenOver { get; private set; }

    /// <summary>The count of the views so far.</summary>
    public int DecisionCount { get; private set; }

    /// <summary>The count of the orders that had their effect.</summary>
    public int DoneCount { get; private set; }

    /// <summary>The newest accepted reply, with the state of each order.</summary>
    public SeatReply? LastReply { get; private set; }

    /// <summary>What the seat knows at this moment.</summary>
    internal SeatSightings Sightings => _scout.Sightings;

    /// <summary>Everything that the seat decided, in order, with what a loaded game brought.</summary>
    public IReadOnlyList<SeatJournalEntry> Journal => _journal;

    /// <summary>Why the newest reply since the last view was refused, or null.</summary>
    public string? RefusedReply { get; private set; }

    /// <summary>The reason of the default that ends a day with too many views. No program gets the request before it.</summary>
    internal static string FullDayReason => Text(SeatText.DayIsFull, LongestDay);

    /// <summary>Why a model cannot play a seat of this map, or null when it can.</summary>
    public static string? Refusal(StrategicMap map, int seat)
    {
        Player? player = map.Players.FindPlayer(seat);
        return player is not { PlayerType: PlayerType.Human, Status: PlayerStatus.Playing }
            ? Text(SeatText.NoSuchSeat, seat)
            : map.PlayMode != PlayMode.Turn
            ? SeatText.OnlyClassicTurns
            : map.ConnectionType != PlayerConnectionType.Local
            ? SeatText.OnlyLocalGames
            : !player.IsLocal
            ? Text(SeatText.SeatIsNotLocal, seat)
            : map.TurnTime > 0 ? SeatText.NoTurnTimer : null;
    }

    /// <summary>Sends the status and reads a reply when one is there. It changes nothing in the game.</summary>
    public void Exchange()
    {
        _exchange.Send();
        if (!_isReplyPlaceEmpty || _unsupported is not null)
        {
            // A reply that lies there from the start is for another game or for the time before the load.
            _isReplyPlaceEmpty = _exchange.DropReply();
            return;
        }

        if (_exchange.TakeReply() is not { } text)
        {
            return;
        }

        (SeatReplyDocument? document, string? refusal, SeatUsage? usage) = SeatReplyDocument.Read(text);
        SeatReply? reply = null;
        bool isForOpenRequest = _view is not null && _reply is null && (document is null || document.Request == _view.Id);
        if (document is not null)
        {
            (reply, refusal) = document.Request == LastReply?.Request
                ? (null, Text(LastReply.IsDefault ? SeatText.ReplyIsLate : SeatText.ReplyIsSecond, document.Request))
                : _view is { } view && _reply is null && document.Request == view.Id
                ? document.Bind(view)
                : (null, Text(SeatText.ReplyIsStale, document.Request, _view?.Id ?? SeatText.NoOpenRequest));
        }

        RefusedReply = refusal;
        if (reply is not null)
        {
            Accept(reply);
        }
        else
        {
            // A player who watches step by step gives the program as many tries as it needs.
            _unusableReplyCount += isForOpenRequest && !IsPaused ? 1 : 0;
            Log($"reply refused: {refusal}");
            Record(new SeatJournalEntry.Refused(_view?.Id, Reason: refusal!, Usage: usage, IsUnused: !isForOpenRequest));
        }

        _hasNews = true;
    }

    /// <summary>Goes on with the play of the seat.</summary>
    /// <returns>True when the map runs its next frame, false when the game waits for the seat.</returns>
    public bool Advance()
    {
        bool isActive = !_isDisposed && _unsupported is null && _map.Status.Contains(HexSpriteMapStatuses.Activated);
        if (isActive)
        {
            _scout.Observe();
        }

        bool runsFrame = !isActive || AdvanceSeat();
        PublishNews();
        return runsFrame;
    }

    /// <summary>Runs one order and waits again. Without a reply it only stops after the next one arrives.</summary>
    public void Step()
    {
        IsPaused = true;
        _isStepRequested = _reply is not null;
        GiveBack();
    }

    /// <summary>Waits before the next order. An order that runs goes to its end.</summary>
    public void Pause()
    {
        IsPaused = true;
        _hasNews = true;
    }

    /// <summary>Runs the orders without a stop. After a take over the seat gets a new view.</summary>
    public void Resume()
    {
        IsPaused = false;
        GiveBack();
    }

    /// <summary>Drops the orders that did not start and leaves the seat to the player.</summary>
    public void TakeOver()
    {
        IsTakenOver = true;
        DropOrders(SeatText.CancelledByTakeOver);
    }

    /// <summary>
    /// Writes the result when the host stops. A game that just ended gives no more frames, so the play ends here. A
    /// match that goes on later gets an open result.
    /// </summary>
    public void WriteResult()
    {
        if (_unsupported is not null)
        {
            return;
        }

        if (FindOutcome() != SeatOutcome.Open)
        {
            EndMatch();
        }
        else if (Result is null)
        {
            _store.SaveResult(SeatResult.Of(_map, seat: _seat, outcome: SeatOutcome.Open, lastDay: _lastDay, journal: _journal));
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        // A game that is over gives no more frames, so the match ends with the window.
        if (_unsupported is null && _engine.StrategicMapOrNull == _map && FindOutcome() != SeatOutcome.Open)
        {
            EndMatch();
        }

        _isDisposed = true;
        _hooks.TokenEventAdded -= TokenEventAdded;
        _hooks.TokenEventExecuted -= TokenEventExecuted;
        _hooks.GameSaved -= GameSaved;
        _hooks.EventLogOpening -= EventLogOpening;
        DropOrders(SeatText.CancelledByLeaving);
        if (_running is { State: SeatOrderState.Running } running)
        {
            Finish(running, state: SeatOrderState.Cancelled, reason: SeatText.CancelledByLeaving);
        }

        _running = null;
        _runningEvent = null;
        if (_unsupported is null && Stage != SeatStage.Over)
        {
            Enter(SeatStage.Closed);
        }

        _hasNews = true;
        PublishNews();
        _exchange.SendLast();
    }

    private bool AdvanceSeat()
    {
        if (_map.Players.FindPlayer(_seat) is not { PlayerType: PlayerType.Human, Status: PlayerStatus.Playing, GameOverStatus: GameOverStatus.None } player
            || _map.GameStatus == StrategicMapGameStatus.Terminated || _map.Day > _lastDay)
        {
            EndMatch();
            return true;
        }

        bool isTurn = _map.CurrentPlayer == _seat;
        bool isIdle = isTurn && _map.CombatMap is null && _map.SeatedPlayer == _seat && !player.IsBusy && _map.AILockCount == 0;
        if (_running is { } running)
        {
            if (!isIdle && isTurn)
            {
                return true;
            }

            if (running.State == SeatOrderState.Running)
            {
                SeatProgress progress = GiveCommand(() => running.Offer.Continue(_scout, units: running.Units, isWanted: _reply is not null));
                if (progress.State == SeatOrderState.Running)
                {
                    return true;
                }

                Settle(running, outcome: progress);
            }

            _running = null;
            _runningEvent = null;
        }

        if (!isTurn)
        {
            DropOrders(SeatText.CancelledByTurn);
        }

        if (IsTakenOver)
        {
            Enter(SeatStage.TakenOver);
            return true;
        }

        if (!isIdle)
        {
            Enter(SeatStage.Watching);
            return true;
        }

        return Decide();
    }

    private void EndMatch()
    {
        if (Stage == SeatStage.Over)
        {
            return;
        }

        // The order that won or lost the game still says how it ended.
        if (_running is { State: SeatOrderState.Running } running)
        {
            Settle(running, outcome: running.Offer.FindEffect(_scout, units: running.Units) ?? new SeatProgress(SeatOrderState.Cancelled, Reason: SeatText.CancelledByEnd));
        }

        _running = null;
        _runningEvent = null;
        DropOrders(SeatText.CancelledByEnd);
        SeatOutcome outcome = FindOutcome();
        Result = SeatResult.Of(_map, seat: _seat, outcome: outcome, lastDay: _lastDay, journal: _journal);
        _store.SaveResult(Result);
        Log($"the match is over on day {_map.Day}: {outcome}, score {Result.Score.ToString(CultureInfo.InvariantCulture)}");
        Enter(SeatStage.Over);
    }

    private SeatOutcome FindOutcome() => _map.Players.FindPlayer(_seat)?.GameOverStatus switch
    {
        GameOverStatus.Won => SeatOutcome.Victory,
        GameOverStatus.Lost => _journal.OfType<SeatJournalEntry.Receipt>().Any(static receipt => receipt is { Offer: SeatSurrenderOffer.SurrenderHandle, State: SeatOrderState.Done }) ? SeatOutcome.Surrender : SeatOutcome.Defeat,
        GameOverStatus.None or _ => _map.Day > _lastDay ? SeatOutcome.Limit : SeatOutcome.Open,
    };

    // The seat is idle on its turn: the next order starts, or the game waits.
    private bool Decide()
    {
        if (_reply is { } finished && _nextOrder == finished.Orders.Count)
        {
            EndDecision();
        }

        if (_view is null && _reply is null)
        {
            if (!_isReplyPlaceEmpty)
            {
                // The other program holds an old reply open. The next call of Exchange tries again.
                return false;
            }

            DecisionCount++;
            _view = SeatView.Read(_scout, play: _number, decision: DecisionCount, lastDay: _lastDay);
            RefusedReply = null;
            _hasNews = true;
            _isDayFull = _journal.OfType<SeatJournalEntry.Requested>().Where(request => request.Day == _view.Day && request.Decision != DecisionCount).DistinctBy(static request => request.Decision).Count() >= LongestDay;
            Log($"request {_view.Id} on day {_view.Day} with {_view.Offers.Count} offers");
            Record(new SeatJournalEntry.Requested(_view.Id, Decision: DecisionCount, Day: _view.Day, View: _view.Lines));
        }

        if (_reply is null)
        {
            Enter(SeatStage.Waiting);
            if (CountWait(_view!.Day) is not { } silenceReason)
            {
                return false;
            }

            Accept(new SeatReply(_view.Id, why: silenceReason, orders: [new SeatOrder(_view.FindOffer(SeatEndOffer.EndHandle)!, units: [])], isDefault: true));
        }

        SeatReply reply = _reply!;
        _waitTimestamp = null;
        if (IsPaused && !_isStepRequested)
        {
            Enter(SeatStage.Paused);
            return false;
        }

        _isStepRequested = false;
        Enter(SeatStage.Running);
        return StartNextOrder(reply);
    }

    // Counts the time of this wait and says why the game goes on without a reply, or null while it waits on.
    private string? CountWait(int day)
    {
        if (day != _waitDay)
        {
            _waitDay = day;
            _waitedTime = TimeSpan.Zero;
        }

        // A recorded run takes the same way, so this does not ask whether the play is paused.
        if (_isDayFull)
        {
            return FullDayReason;
        }

        long now = Stopwatch.GetTimestamp();
        _waitedTime += _waitTimestamp is { } earlier ? Stopwatch.GetElapsedTime(earlier, endingTimestamp: now) : TimeSpan.Zero;
        _waitTimestamp = IsPaused ? null : now;
        return IsPaused
            ? null
            : _exchange.SilenceReason is { } reason
            ? reason
            : _unusableReplyCount >= UnusableReplyLimit
            ? Text(SeatText.NoUsableReply, UnusableReplyLimit)
            : _waitLimit is { } limit && _waitedTime >= limit ? Text(SeatText.NoReplyInTime, limit.TotalSeconds) : null;
    }

    private void Accept(SeatReply reply)
    {
        _reply = reply;
        LastReply = reply;

        // Nobody read a view that the game answered itself, so the next one tells its news again.
        if (!reply.IsDefault)
        {
            _scout.MarkTold(_view!.News);
            _scout.KeepNotes(reply.Notes);
        }

        _hasNews = true;
        Log($"{(reply.IsDefault ? "default" : "reply")} {reply.Request}: {reply.Why}");
        Record(new SeatJournalEntry.Replied(
            reply.Request,
            IsDefault: reply.IsDefault,
            Why: reply.Why,
            Orders: [.. reply.Orders.Select(static order => new SeatJournalEntry.PlannedOrder { Offer = order.Offer, Units = order.Units })],
            Usage: reply.Usage,
            Notes: reply.Notes));
    }

    // True when the order reached the game and needs frames.
    private bool StartNextOrder(SeatReply reply)
    {
        int index = _nextOrder++;
        SeatOrder order = reply.Orders[index];
        if (reply.Orders.Take(index).Any(earlier => earlier.HasFailed && order.Offer.DependsOn(earlier.Offer) && (!order.Offer.EndsTurn || earlier.Offer.HoldsTurn(_scout, units: earlier.Units))))
        {
            Finish(order, state: SeatOrderState.Stopped, reason: SeatText.StoppedByFailure);
            return false;
        }

        if (order != _interrupted && order.Offer.Refusal(_scout, units: order.Units) is { } refusal)
        {
            Finish(order, state: SeatOrderState.Refused, reason: refusal);
            return false;
        }

        bool isResumed = order == _interrupted;
        _interrupted = null;
        if (!isResumed)
        {
            _scout.MarkOrder();
        }

        SeatProgress progress = GiveCommand(() => isResumed ? order.Offer.Resume(_scout, units: order.Units) : order.Offer.Start(_scout, units: order.Units));
        if (progress.State != SeatOrderState.Running)
        {
            Settle(order, outcome: progress);
            return false;
        }

        SetState(order, state: SeatOrderState.Running);
        _running = order;
        _hasNews = true;
        return true;
    }

    // TokenEventAdded tells a command of this play from one of the player.
    private SeatProgress GiveCommand(Func<SeatProgress> command)
    {
        _runningEvent = null;
        _startsOrder = true;
        try
        {
            return command();
        }
        finally
        {
            _startsOrder = false;
        }
    }

    // Says how an order that ran ended, and then why units lost hit points on the way. The seat reads it before
    // anything else changes the same place.
    private void Settle(SeatOrder order, SeatProgress outcome)
    {
        string? harm = SeatNews.HarmOfOrder(_scout);
        Finish(order, state: outcome.State, reason: harm is null ? outcome.Reason : outcome.Reason is { } reason ? $"{reason} {harm}" : harm);
    }

    private void Finish(SeatOrder order, SeatOrderState state, string? reason)
    {
        SetState(order, state: state, reason: reason);
        DoneCount += state == SeatOrderState.Done ? 1 : 0;
        if (order.Offer.EndsTurn)
        {
            _scout.RestWalkers();
        }
        else
        {
            _scout.DropWalkers();
        }

        _hasNews = true;
        Log($"{order.Offer.Handle} {order.Offer.Describe(order.Units)}: {state}{(reason is null ? "" : $", {reason}")}");
    }

    // Only orders of the newest reply change their state.
    private void SetState(SeatOrder order, SeatOrderState state, string? reason = null)
    {
        order.Set(state, reason: reason);
        Record(new SeatJournalEntry.Receipt(LastReply!.Request, Offer: order.Offer.Handle, State: state, Reason: reason));
    }

    private void Record(SeatJournalEntry entry)
    {
        _journal.Add(entry);
        _store.Append(entry);
    }

    // A map that starts a new game has no play beside it, also when its name is the one of an older save.
    private (SeatCheckpoint? Play, SeatSightings? Sightings) LoadCheckpoint()
    {
        if (!_map.IsContinued)
        {
            return default;
        }

        string? saveName = _map.FileName.Length != 0 ? _map.FileName : _map.Engine.Campaign?.FileName;
        (SeatCheckpoint? checkpoint, string? problem) = saveName is { Length: > 0 } ? _store.Load(saveName) : (null, "the game has no save");
        if (checkpoint is not null && checkpoint.Seat == _seat.Index && SeatPack.Read(checkpoint.Sightings, scout: new SeatScout(_map, seat: _seat)) is { } sightings)
        {
            return (checkpoint, sightings);
        }

        Log($"the seat starts anew: {problem ?? $"the record beside {saveName} does not fit this seat and this map"}");
        return default;
    }

    private void GameSaved(object? sender, GameSavedEventArgs e)
    {
        if (_map.Engine.StrategicMapOrNull == _map)
        {
            // The armies stand in the record where the save has them, so a load finds each one under its number.
            _scout.Observe();
            _store.Save(e.FileName, checkpoint: new SeatCheckpoint { Seat = _seat.Index, IsTakenOver = IsTakenOver, Clock = SeatClock.Read(_map), Sightings = SeatPack.Write(_scout), Journal = ShortJournal() });
        }
    }

    // Each save holds all decisions, so a closed one leaves out the text of its view. Its id holds the hash of the text,
    // and the journal file holds the text.
    private SeatJournalEntry[] ShortJournal()
    {
        string? openRequest = _view?.Id ?? _reply?.Request;
        return [.. _journal.Select(entry => entry is SeatJournalEntry.Requested request && request.Request != openRequest ? request with { View = [] } : entry)];
    }

    // Brings back the decision that was open when the game was saved. The save itself says whether an order that ran at
    // that moment had its effect, so no order runs twice and none is lost.
    private void Restore(SeatCheckpoint checkpoint)
    {
        IsTakenOver = checkpoint.IsTakenOver;
        bool isOpen = false;
        SeatOrder? started = null;
        foreach (SeatJournalEntry entry in checkpoint.Journal)
        {
            switch (entry)
            {
                case SeatJournalEntry.Requested request:
                    DecisionCount = request.Decision;
                    isOpen = true;
                    _reply = null;
                    started = null;
                    break;
                case SeatJournalEntry.Replied reply:
                    _reply = new SeatReply(reply.Request, why: reply.Why, orders: [.. reply.Orders.Select(static order => new SeatOrder(order.Offer, units: order.Units))], isDefault: reply.IsDefault, usage: reply.Usage, notes: reply.Notes);
                    LastReply = _reply;
                    break;
                case SeatJournalEntry.Receipt receipt:
                    SeatOrder order = LastReply!.Orders.First(order => order.Offer.Handle == receipt.Offer);
                    order.Set(receipt.State, reason: receipt.Reason);
                    started = receipt.State == SeatOrderState.Running ? order : started;
                    DoneCount += receipt.State == SeatOrderState.Done ? 1 : 0;
                    break;
                case SeatJournalEntry.Dropped:
                    isOpen = false;
                    _reply = null;
                    break;
                default:
                    break;
            }
        }

        if (started is { State: SeatOrderState.Running } interrupted)
        {
            if (interrupted.Offer.FindEffect(_scout, units: interrupted.Units) is { } effect)
            {
                Settle(interrupted, outcome: effect);
            }
            else if (_reply is null)
            {
                Finish(interrupted, state: SeatOrderState.Cancelled, reason: SeatText.CancelledByLeaving);
            }
            else
            {
                SetState(interrupted, state: SeatOrderState.Accepted);
            }
        }

        // The order is still interrupted when the game was saved again before it went on.
        _interrupted = _reply is not null && started is { State: SeatOrderState.Accepted } ? started : null;
        _nextOrder = _reply?.Orders.TakeWhile(static order => order.State != SeatOrderState.Accepted).Count() ?? 0;

        // The map ran no frame since the load. A later moment would give numbers of the token events out again.
        checkpoint.Clock.Restore(_map);
        if (isOpen && _reply is null)
        {
            // Nobody answered this request. It is asked again with a new id.
            DecisionCount--;
        }

        Log($"the save goes on after decision {DecisionCount} with {(_reply?.Orders.Count ?? 0) - _nextOrder} orders left");
    }

    // An order of the player is a token event of the seat that this play did not add and that no other event caused.
    // A save changes nothing in the game, so the orders stay.
    private void TokenEventAdded(object? sender, TokenEventAddedEventArgs e)
    {
        if (e.Queue != TokenEventQueue.Player || e.Player != _seat || !IsExecutorOfMap(sender))
        {
            return;
        }

        if (_startsOrder)
        {
            _runningEvent ??= e.TokenEvent;
        }
        else if (e.TokenEvent is not SaveGameTokenEvent && sender is TokenExecutor { Executing: false })
        {
            if (_running is { State: SeatOrderState.Running } running && _runningEvent is null)
            {
                // The order or a part of it is over, and the player changes the place before the seat is idle.
                _scout.Observe();
                if (running.Offer.FindEffect(_scout, units: running.Units) is { } effect)
                {
                    Settle(running, outcome: effect);
                }
                else if (!running.Offer.IsErrand)
                {
                    Settle(running, outcome: SeatProgress.Refused(SeatText.OrderHadNoEffect));
                }
            }

            DropOrders(SeatText.CancelledByPlayer);
        }
    }

    // A question that the running order raised has the fixed answer of that order, in the window and without one. A
    // question that the next view asks with an offer opens no window at the start of the turn, and neither does the
    // answer to an offer of the seat, which comes in the turn of the other player. The player still opens
    // it from the event list, because the seat waits then.
    private void EventLogOpening(object? sender, EventLogOpeningEventArgs e)
        => e.IsAnswered |= sender == _map && (_running is { State: SeatOrderState.Running } running
            ? running.Offer.Answers(e.Log)
            : Stage == SeatStage.Watching && !IsTakenOver && (SeatProposals.IsAnswer(e.Log, seat: _seat) || (_map.CurrentPlayer == _seat && e.Log.Player == _seat && SeatQuestions.IsInView(e.Log))));

    // The receipt tells what the order did at this moment. An event or the player can change it before the seat is idle.
    // An order of several commands looks around after each of them and says itself when it is over.
    private void TokenEventExecuted(object? sender, TokenEventExecutedEventArgs e)
    {
        if (e.TokenEvent != _runningEvent || !e.Result.IsFinished)
        {
            return;
        }

        _runningEvent = null;
        if (_running is { State: SeatOrderState.Running } running && !running.Offer.IsErrand && running.Offer.FindEffect(_scout, units: running.Units) is { } effect)
        {
            Settle(running, outcome: effect);
        }
    }

    private bool IsExecutorOfMap(object? sender) => sender is TokenExecutor executor && executor == _map.TokenManagerOrNull?.TokenExecutor;

    // The running order goes to its end. The next decision starts with a new view.
    private void DropOrders(string reason)
    {
        string? droppedRequest = _reply is null ? _view?.Id : _nextOrder < _reply.Orders.Count ? _reply.Request : null;
        if (_reply is { } reply)
        {
            foreach (SeatOrder order in reply.Orders.Where(static order => order.State == SeatOrderState.Accepted))
            {
                Finish(order, state: SeatOrderState.Cancelled, reason: reason);
            }
        }

        if (droppedRequest is not null)
        {
            Record(new SeatJournalEntry.Dropped(droppedRequest, Reason: reason));
        }

        if (_view is not null || _reply is not null)
        {
            EndDecision();
            _hasNews = true;
        }
    }

    private void EndDecision()
    {
        _view = null;
        _reply = null;
        _nextOrder = 0;
        _isStepRequested = false;
        _unusableReplyCount = 0;
        _waitTimestamp = null;
        RefusedReply = null;
    }

    private void GiveBack()
    {
        IsTakenOver = false;
        _hasNews = true;
    }

    private void Enter(SeatStage stage)
    {
        _hasNews |= Stage != stage;
        Stage = stage;
    }

    private void PublishNews()
    {
        if (!_hasNews)
        {
            return;
        }

        _hasNews = false;
        bool isOpen = Stage == SeatStage.Waiting;
        _exchange.Publish(new SeatStatus
        {
            State = Stage.Name,
            Text = StageText,
            Seat = _seat.Index,
            Day = _map.Day,
            Request = isOpen ? _view?.Id : null,
            Offers = isOpen ? [.. _view!.Offers.Select(static offer => offer.Handle)] : [],
            View = isOpen ? _view!.Lines : [],
            RefusedReply = RefusedReply,
            LastRequest = LastReply?.Request,
            LastWhy = LastReply?.Why,
            LastOrders = [.. LastReply?.Orders.Select(static order => order.Receipt()) ?? []],
        });
        Changed?.Invoke(this, e: EventArgs.Empty);
    }

    private void Log(string text) => HostLog.Information(RtlHost.Logger, text: $"seat {_seat}: {text}");

    private static string Text([StringSyntax(StringSyntaxAttribute.CompositeFormat)] string format, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, format, args: arguments);
}
