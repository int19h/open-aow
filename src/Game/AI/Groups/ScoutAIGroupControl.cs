// Translated from IndependentAG.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.AI.Groups;

public class ScoutAIGroupControl(CustomNode? owner) : AIGroupControl(owner)
{

    // IndependentAG.pas:671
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
            case Step.Wander:
                break;
            case Step.Finish:
                break;
            default:
                break;
        }
    }

    // IndependentAG.pas:659
    public override void TargetFoundEvent(AIGroupTargetFinder sender, AIGroupControlTarget target, ref bool searchDone)
    {
        SetupCP(target);
        CombatResult execute = CombatPredictor.Execute();
        if (execute is CombatResult.Victory or CombatResult.NoDefenders)
        {
            if (CombatPredictor.GetEfficiency() > 50)
            {
                int efficiency = CombatPredictor.GetEfficiency();
                AITargetData data = target.Data;
                data.Priority = efficiency + ((data.Priority * 100) - (target.MovePoints * 5));
                target.Data = data;
                base.TargetFoundEvent(sender, target, ref searchDone);
            }
        }
    }

    // IndependentAG.pas:680
    public override void ProcessStates()
    {
        switch (_step)
        {
            case Step.FindTargets:
                bool isActive = Group.Player != PlayerId.Independent;
                if (!isActive)
                {
                    StrategicMap strategicMap = GetEngine().StrategicMap;
                    StrategicMapIndependentAIMode independentAIMode = strategicMap.IndependentAIMode;
                    isActive = strategicMap.Random(3) < (int)independentAIMode;
                }

                if (isActive)
                {
                    StartPlugin(new AIGroupTargetFinder(null) { Holder = CreationHolder() }, setup: finder =>
                    {
                        _ = finder.Setup(this);
                        int movePointsMin = Group.GetMovePointsMin();
                        finder.Selector.MovePointsMax = movePointsMin;
                    });
                    Enter(Step.MoveToTarget);
                }
                else
                {
                    Done();
                }

                break;
            case Step.MoveToTarget:
                _ = Targets.Validate();
                if (Targets.Count != 0)
                {
                    Targets.SortOnPriority();
                    SetupME();
                    AIGroupControlTarget targetForLevel = Targets.GetTargets(0);
                    AIGroupControlTarget targetForY = Targets.GetTargets(0);
                    ExecuteME(Targets.GetTargets(0).Location.X, targetForY.Location.Y, mapLevel: targetForLevel.Location.MapLevel);
                    Targets.Delete(0);
                }
                else
                {
                    Enter(Step.Wander);
                }

                break;
            case Step.Wander:
                StartPlugin(new AIGroupWanderControl(null) { Holder = CreationHolder() }, setup: wander =>
                {
                    _ = wander.Setup(this);
                    wander.MovePointsMax = 125;
                });
                Enter(Step.Finish);
                break;
            case Step.Finish:
                Done();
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
        Wander,
        Finish,
    }
}
