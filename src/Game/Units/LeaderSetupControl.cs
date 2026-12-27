// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Magic.Abilities;

using Aow.Rtl;

namespace Aow.Game.Units;

// leader, mode, original leader, items, done event
public class LeaderSetupControl : EngineObject
{

    // Player.PAS:1755
    public LeaderSetupControl(CustomNode? owner) : base(owner)
    {
        Items = [];
        OriginalLeader = new Leader(null) { Holder = CreationHolder() };
        Leader = new Leader(null) { Holder = CreationHolder() };
        Mode = LeaderSetupModes.Look | LeaderSetupModes.Settings | LeaderSetupModes.Spheres;
        _done = null;
    }

    public LeaderSetupControl(CustomNode? owner, NotifyEvent<LeaderSetupControl>? done) : this(owner) => _done = done;

    public Leader Leader { get; }
    public LeaderSetupModes Mode { get; set; }
    public Leader OriginalLeader { get; init; }
    public List<int> Items { get; }
    public LeaderSetupStatus Status { get; set; }

    private NotifyEvent<LeaderSetupControl>? _done;

    internal void SetDoneHandler(NotifyEvent<LeaderSetupControl> handler) => _done = handler;

    // Player.PAS:1787
    public virtual bool Done()
    {
        _done?.Invoke(this);

        return true;
    }

    public enum LeaderSetupStatus : byte
    {
        None = 0, Busy = 1, Done = 2, Canceled = 3
    }
}
