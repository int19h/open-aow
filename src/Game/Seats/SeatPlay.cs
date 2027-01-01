using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Game.Host;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Seats;

/// <summary>
/// Plays one human seat of a map with the replies of another program (deviations.md section 363). The host calls
/// <see cref="Exchange"/> and then <see cref="Advance"/> before each frame of the map. Advance returns false while
/// the seat has to decide, and the host leaves that frame out, so the wait changes nothing in the game.
/// </summary>
public sealed class SeatPlay : IDisposable
{
    private readonly StrategicMap _map;
    private readonly EngineHooks _hooks;
    private readonly PlayerId _seat;
    private readonly ISeatExchange _exchange;
    private readonly SeatScout _scout;
    private readonly int _number;
    private readonly string? _unsupported;
    private bool _isReplyPlaceEmpty;

    // The open decision. EndDecision clears all of it, so nothing of one reply reaches the next.
    private SeatView? _view;
    private SeatReply? _reply;
    private int _nextOrder;
    private bool _isStepRequested;

    // An order that the game carries out goes to its end, also when the player drops the rest of its reply.
    private SeatOrder? _running;

    // The newest event of the game when the last order started. The harm that came after it belongs to that order.
    private int _eventBeforeOrder;
    private bool _startsOrder;
    private bool _hasNews = true;
    private bool _isDisposed;

    /// <summary>Starts to play a seat.</summary>
    /// <param name="isPaused">Whether the player starts each order of the first reply with Step.</param>
    public SeatPlay(StrategicMap map, int seat, ISeatExchange exchange, bool isPaused)
    {
        _map = map;
        _hooks = map.Engine.Hooks;
        _seat = PlayerId.FromInt32(seat);
        _exchange = exchange;
        _scout = new SeatScout(map, seat: _seat);
        _number = exchange.StartPlay();
        IsPaused = isPaused;
        _unsupported = Refusal(map, seat: seat);
        Stage = _unsupported is null ? SeatStage.Watching : SeatStage.Unsupported;
        _hooks.TokenEventAdded += TokenEventAdded;
    }

    /// <summary>The state of the play changed. The window draws it again.</summary>
    public event EventHandler? Changed;

    public SeatStage Stage { get; private set; }

    /// <summary>What the stage means, for the player.</summary>
    public string StageText => _unsupported ?? Stage.Text;

    public bool IsPaused { get; private set; }

    public bool IsTakenOver { get; private set; }

    /// <summary>The count of the views so far.</summary>
    public int DecisionCount { get; private set; }

    /// <summary>The count of the orders that had their effect.</summary>
    public int DoneCount { get; private set; }

    /// <summary>The newest accepted reply, with the state of each order.</summary>
    public SeatReply? LastReply { get; private set; }

    /// <summary>Why the newest reply since the last view was refused, or null.</summary>
    public string? RefusedReply { get; private set; }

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
        if (DecisionCount == 0)
        {
            // Before the first view no reply can fit. One that lies there is for another game.
            _isReplyPlaceEmpty = _exchange.DropReply();
            return;
        }

        if (_exchange.TakeReply() is not { } text)
        {
            return;
        }

        (SeatReplyDocument? document, string? refusal) = SeatReplyDocument.Read(text);
        SeatReply? reply = null;
        if (document is not null)
        {
            (reply, refusal) = document.Request == LastReply?.Request
                ? (null, Text(SeatText.ReplyIsSecond, document.Request))
                : _view is { } view && _reply is null && document.Request == view.Id
                ? document.Bind(view)
                : (null, Text(SeatText.ReplyIsStale, document.Request, _view?.Id ?? SeatText.NoOpenRequest));
        }

        RefusedReply = refusal;
        if (reply is not null)
        {
            _reply = reply;
            LastReply = reply;
            Log($"reply {reply.Request}: {reply.Why}");
        }
        else
        {
            Log($"reply refused: {refusal}");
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

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _hooks.TokenEventAdded -= TokenEventAdded;
        DropOrders(SeatText.CancelledByLeaving);
        if (_running is { } running)
        {
            Finish(running, state: SeatOrderState.Cancelled, reason: SeatText.CancelledByLeaving);
            _running = null;
        }

        if (_unsupported is null)
        {
            Enter(SeatStage.Closed);
        }

        _hasNews = true;
        PublishNews();
        _exchange.Send();
    }

    private bool AdvanceSeat()
    {
        if (_map.Players.FindPlayer(_seat) is not { PlayerType: PlayerType.Human, Status: PlayerStatus.Playing, GameOverStatus: GameOverStatus.None } player
            || _map.GameStatus == StrategicMapGameStatus.Terminated)
        {
            DropOrders(SeatText.CancelledByTurn);
            Enter(SeatStage.Over);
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

            SeatProgress progress = GiveCommand(() => running.Offer.Continue(_scout, units: running.Units, isWanted: _reply is not null));
            if (progress.State == SeatOrderState.Running)
            {
                return true;
            }

            Finish(running, state: progress.State, reason: WithHarm(progress.Reason));
            _running = null;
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

    // The seat is idle on its turn: the next order starts, or the game waits.
    private bool Decide()
    {
        if (_reply is { } finished && _nextOrder == finished.Orders.Count)
        {
            EndDecision();
        }

        if (_view is null)
        {
            if (!_isReplyPlaceEmpty)
            {
                // The other program holds an old reply open. The next call of Exchange tries again.
                return false;
            }

            DecisionCount++;
            _view = SeatView.Read(_scout, play: _number, decision: DecisionCount);
            _scout.MarkNewsTold();
            RefusedReply = null;
            _hasNews = true;
            Log($"request {_view.Id} on day {_view.Day} with {_view.Offers.Count} offers");
        }

        if (_reply is not { } reply)
        {
            Enter(SeatStage.Waiting);
            return false;
        }

        if (IsPaused && !_isStepRequested)
        {
            Enter(SeatStage.Paused);
            return false;
        }

        _isStepRequested = false;
        Enter(SeatStage.Running);
        return StartNextOrder(reply);
    }

    // True when the order reached the game and needs frames.
    private bool StartNextOrder(SeatReply reply)
    {
        int index = _nextOrder++;
        SeatOrder order = reply.Orders[index];
        if (reply.Orders.Take(index).Any(earlier => earlier.HasFailed && order.Offer.DependsOn(earlier.Offer)))
        {
            Finish(order, state: SeatOrderState.Stopped, reason: SeatText.StoppedByFailure);
            return false;
        }

        if (order.Offer.Refusal(_scout, units: order.Units) is { } refusal)
        {
            Finish(order, state: SeatOrderState.Refused, reason: refusal);
            return false;
        }

        _eventBeforeOrder = SeatNews.NewestEvent(_scout.Player) ?? 0;
        SeatProgress progress = GiveCommand(() => order.Offer.Start(_scout, units: order.Units));
        if (progress.State != SeatOrderState.Running)
        {
            Finish(order, state: progress.State, reason: progress.Reason);
            return false;
        }

        order.Set(SeatOrderState.Running);
        _running = order;
        _hasNews = true;
        return true;
    }

    // What the order did, and then why units lost hit points on the way.
    private string? WithHarm(string? reason)
        => SeatNews.HarmSince(_scout, after: _eventBeforeOrder) is { } harm ? reason is null ? harm : $"{reason} {harm}" : reason;

    // TokenEventAdded tells a command of this play from one of the player.
    private SeatProgress GiveCommand(Func<SeatProgress> command)
    {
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

    private void Finish(SeatOrder order, SeatOrderState state, string? reason)
    {
        order.Set(state, reason: reason);
        DoneCount += state == SeatOrderState.Done ? 1 : 0;
        _hasNews = true;
        Log($"{order.Offer.Handle} {order.Offer.Describe(order.Units)}: {state}{(reason is null ? "" : $", {reason}")}");
    }

    // An order of the player is a token event of the seat that this play did not add and that no other event caused.
    private void TokenEventAdded(object? sender, TokenEventAddedEventArgs e)
    {
        if (!_startsOrder && e.Queue == TokenEventQueue.Player && e.Player == _seat && _view is not null
            && sender is TokenExecutor { Executing: false } executor && executor == _map.TokenManagerOrNull?.TokenExecutor)
        {
            DropOrders(SeatText.CancelledByPlayer);
        }
    }

    // The running order goes to its end. The next decision starts with a new view.
    private void DropOrders(string reason)
    {
        if (_reply is { } reply)
        {
            foreach (SeatOrder order in reply.Orders.Where(static order => order.State == SeatOrderState.Accepted))
            {
                Finish(order, state: SeatOrderState.Cancelled, reason: reason);
            }
        }

        if (_view is not null)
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
