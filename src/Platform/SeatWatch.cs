using Aow.Game.Layout;
using Aow.Game.Seats;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;

namespace Aow.Platform;

/// <summary>Runs the seat of a <see cref="SeatRequest"/> in the window of the game, on each map that the player opens.</summary>
internal sealed class SeatWatch(SeatRequest request, UIContext ui, LayoutSession layouts) : IDisposable
{
    private readonly FileSeatExchange _exchange = request.CreateExchange();
    private readonly FileSeatStore _store = FileSeatStore.InFolder(request.Directory);
    private StrategicMap? _map;

    public SeatPlay? Play { get; private set; }

    public SeatPanel Panel { get; } = new(ui, session: layouts);

    /// <summary>Runs the frame of the map, or lets the game wait for the seat.</summary>
    public void RunFrame(StrategicMap? map)
    {
        if (map != _map)
        {
            End();
            _map = map;
        }

        if (map is null)
        {
            return;
        }

        if (Play is null && map.Status.Contains(HexSpriteMapStatuses.Activated))
        {
            // The first reply waits for Step or Resume, so the player sees the orders before they run.
            Play = new SeatPlay(map, seat: request.Seat, exchange: _exchange, store: _store, isPaused: true, waitLimit: request.WaitLimit, lastDay: request.LastDay);
            Panel.Watch(Play);
        }

        Play?.Exchange();
        Panel.KeepOpen();
        if (Play?.Advance() == false)
        {
            map.WaitFrame();
        }
        else
        {
            map.NewFrame();
        }
    }

    public void Dispose()
    {
        End();
        Panel.Dispose();
    }

    private void End()
    {
        Panel.Watch(null);
        Play?.Dispose();
        Play = null;
    }
}
