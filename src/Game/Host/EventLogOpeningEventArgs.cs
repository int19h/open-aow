using Aow.Game.Events;

namespace Aow.Game.Host;

/// <summary>An entry that is about to open its window.</summary>
public sealed class EventLogOpeningEventArgs(EventLog log) : EventArgs
{
    public EventLog Log => log;

    /// <summary>Whether a subscriber takes care of the question. The window then stays closed, and the queue goes on.</summary>
    public bool IsAnswered { get; set; }
}
