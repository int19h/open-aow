namespace Aow.Game.AI.Groups;

/// <summary>
/// Keeps an AI group in play while work goes on with it. A group without units leaves play when its last hold ends.
/// The first Dispose ends the hold, and every later Dispose does nothing.
/// </summary>
public sealed class AIGroupHold : IDisposable
{
    internal AIGroupHold(AIGroup group) => Group = group;

    public AIGroup Group { get; }

    public bool IsDisposed { get; private set; }

    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        IsDisposed = true;
        Group.EndHold();
    }
}
