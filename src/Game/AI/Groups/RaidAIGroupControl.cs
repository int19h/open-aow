// Translated from IndependentAG.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

namespace Aow.Game.AI.Groups;

public class RaidAIGroupControl(CustomNode? owner) : AIGroupControl(owner)
{
    private const int EfficiencyDivisor = 10;

    // IndependentAG.pas:589
    public override void MoveExecutorDone(object sender)
    {
        // The last step stays stored after the group is done, and it no longer says what to do.
        if (IsDone)
        {
            return;
        }

        switch (_step)
        {
            case Step.MoveToRaidTarget:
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
            // A finished move is read while the group walks to a raid. The other steps leave the group as it is.
            case Step.FindRaidTargets:
                break;
            case Step.RazeAndResume:
                break;
            default:
                break;
        }
    }

    // IndependentAG.pas:576
    public override void TargetFoundEvent(AIGroupTargetFinder sender, AIGroupControlTarget target)
    {
        SetupCP(target);
        // { Original also accepts crDefeat when the efficiency test passes. }
        CombatResult execute = CombatPredictor.Execute();
        if (execute is CombatResult.Victory or CombatResult.Defeat or CombatResult.NoDefenders)
        {
            if (CombatPredictor.GetEfficiency() > 0)
            {
                int efficiency = CombatPredictor.GetEfficiency();
                target.Data = target.Data with { Priority = (efficiency / EfficiencyDivisor) + ((target.Data.Priority * TargetPriorityFactor) - (target.MovePoints * MovePointTargetPenaltyFactor)) };
                base.TargetFoundEvent(sender, target);
            }
        }
    }

    public override void ProcessStates()
    {
        switch (_step)
        {
            case Step.FindRaidTargets:
                StartPlugin(new AIGroupTargetFinder(null) { Holder = CreationHolder() }, setup: finder =>
                {
                    _ = finder.Setup(this);
                    finder.Selector.MovePointsMax = 100;
                    AITargetInfo targetInfo = finder.Selector.TargetInfo;
                    targetInfo.Mode = AITargetMode.Raid;
                    finder.Selector.TargetInfo = targetInfo;
                });
                Enter(Step.MoveToRaidTarget);
                break;
            case Step.MoveToRaidTarget:
                _ = Targets.Validate();
                if (Targets.Count != 0)
                {
                    Targets.SortOnPriority();
                    SetupME();
                    AIGroupControlTarget target = Targets[0];
                    ExecuteME(target.Location.X, target.Location.Y, mapLevel: target.Location.MapLevel);
                    Targets.Delete(0);
                    Enter(Step.RazeAndResume);
                }
                else
                {
                    Done();
                }

                break;
            case Step.RazeAndResume:
                StartPlugin(new AIGroupRazeControl(null) { Holder = CreationHolder() }, setup: raze =>
                {
                    _ = raze.Setup(this);
                    // loads the set byte 04 from in the original
                    raze.Mode = AIGroupRazeControlModes.Always;
                });
                Enter(Step.MoveToRaidTarget);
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

    protected internal override void Restart() => Enter(Step.FindRaidTargets);

    private enum Step
    {
        FindRaidTargets,
        MoveToRaidTarget,
        RazeAndResume,
    }
}
