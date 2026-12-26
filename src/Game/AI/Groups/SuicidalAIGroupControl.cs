// Translated from MainAG.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

namespace Aow.Game.AI.Groups;

public class SuicidalAIGroupControl(CustomNode? owner) : AIGroupControl(owner)
{

    // MainAG.pas:750
    public override void MoveExecutorDone(object sender)
    {
        // The last step stays stored after the group is done, and it no longer says what to do.
        if (IsDone)
        {
            return;
        }

        switch (_step)
        {
            case Step.MoveToTarget:
                if (MoveExecutor.Status == AIMoveExecutorStatus.OutOfMovePoints)
                {
                    Done();
                }
                else
                {
                    if (MoveExecutor.Status == AIMoveExecutorStatus.Invalidated)
                    {
                        Done();
                    }
                }

                break;
            // A finished move is read while the group walks to a target. The other steps leave the group as it is.
            case Step.FindTargets:
                break;
            default:
                break;
        }
    }

    // MainAG.pas:738
    public override void TargetFoundEvent(AIGroupTargetFinder sender, AIGroupControlTarget target, ref bool searchDone)
    {
        SetupCP(target);
        CombatResult execute = CombatPredictor.Execute();
        if (execute is CombatResult.Victory or CombatResult.Defeat or CombatResult.NoDefenders)
        {
            if (CombatPredictor.GetEfficiency() > 0)
            {
                int efficiency = CombatPredictor.GetEfficiency();
                AITargetData data = target.Data;
                data.Priority = efficiency + ((data.Priority * 100) - (target.MovePoints * 5));
                target.Data = data;
                base.TargetFoundEvent(sender, target, ref searchDone);
            }
        }
    }

    // MainAG.pas:759
    public override void ProcessStates()
    {
        switch (_step)
        {
            case Step.FindTargets:
                StartPlugin(new AIGroupTargetFinder(null) { Holder = CreationHolder() }, setup: finder =>
                {
                    _ = finder.Setup(this);
                    finder.Selector.MovePointsMax = 100;
                });
                Enter(Step.MoveToTarget);
                break;
            case Step.MoveToTarget:
                _ = Targets.Validate();
                if (Targets.Count != 0)
                {
                    Targets.SortOnPriority();
                    SetupME();
                    AIGroupControlTarget targetLocation = Targets.GetTargets(0);
                    AIGroupControlTarget target = Targets.GetTargets(0);
                    ExecuteME(Targets.GetTargets(0).Location.X, target.Location.Y, mapLevel: targetLocation.Location.MapLevel);
                    Targets.Delete(0);
                }
                else
                {
                    Done();
                }

                break;
            default:
                break;
        }
    }

    private Step _step;

    private void Enter(Step step)
    {
        _step = step;
        ClearDone();
    }

    protected internal override void Restart() => Enter(Step.FindTargets);

    private enum Step
    {
        FindTargets,
        MoveToTarget,
    }
}
