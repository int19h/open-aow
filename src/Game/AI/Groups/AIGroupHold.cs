namespace Aow.Game.AI.Groups;

/// <summary>
/// Keeps an AI group in play while work goes on with it. A group without units leaves play when its last hold ends.
/// </summary>
public sealed class AIGroupHold : HeldLock
{
    internal AIGroupHold(AIGroup group, Action release) : base("computer player group", release: release) => Group = group;

    public AIGroup Group { get; }
}
