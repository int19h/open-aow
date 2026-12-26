using Aow.Engine.Nodes;
using Aow.Game.AI.Groups;

namespace Aow.Game.Tests;

// A group machine with one step in the middle of a plan. A failed move restarts at Ready.
// A day that ends marks the machine done. IsDone alone cannot tell a restart from a plan that never moved.
internal sealed class PlanningGroupControl(CustomNode? owner) : AIGroupControl(owner)
{
    private enum Step
    {
        Ready,
        Planning,
    }

    private Step _step;

    private void Enter(Step step)
    {
        _step = step;
        ClearDone();
    }

    protected internal override void Restart() => Enter(Step.Ready);

    internal void BeginPlan() => Enter(Step.Planning);

    internal bool IsReady => !IsDone && _step == Step.Ready;
}
