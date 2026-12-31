// Translated from IndependentAG.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.AI.Groups;

public class GuardAreaAIGroupControl(CustomNode? owner) : AIGroupControl(owner)
{
    public new GuardAreaAIGroup Group => GetGroup<GuardAreaAIGroup>();

    // IndependentAG.pas:189
    public override void MoveExecutorDone(object sender)
    {
        // The last step stays stored after the group is done, and it no longer says what to do.
        if (IsDone)
        {
            return;
        }

        switch (_step)
        {
            case Step.MoveToGuardTarget:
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
            case Step.ReturnToPost:
                if (MoveExecutor.Status == AIMoveExecutorStatus.Failed)
                {
                    Group.GuardLocation = MapCoordinate.None;
                    Done();
                }
                else
                {
                    Done();
                }

                break;
            // A finished move is read while the group walks. Finding targets leaves the group as it is.
            case Step.FindGuardTargets:
                break;
            default:
                break;
        }
    }

    // IndependentAG.pas:176
    public override void TargetFoundEvent(AIGroupTargetFinder sender, AIGroupControlTarget target)
    {
        SetupCP(target);
        // { Original also accepts crDefeat when the subsequent efficiency tests pass. }
        CombatResult execute = CombatPredictor.Execute();
        if (execute is CombatResult.Victory or CombatResult.Defeat or CombatResult.NoDefenders)
        {
            if (CombatPredictor.GetEfficiency() > 0)
            {
                int efficiency = CombatPredictor.GetEfficiency();
                target.Data = target.Data with { Priority = efficiency + ((target.Data.Priority * TargetPriorityFactor) - (target.MovePoints * MovePointTargetPenaltyFactor)) };
                base.TargetFoundEvent(sender, target);
            }
        }
    }

    // IndependentAG.pas:205
    public override void ProcessStates()
    {
        switch (_step)
        {
            case Step.FindGuardTargets:
                if (!Group.GuardLocation.IsPlaced)
                {
                    Group.GuardLocation = Location;
                }

                StartPlugin(new AIGroupTargetFinder(null) { Holder = CreationHolder() }, setup: finder =>
                {
                    _ = finder.Setup(this);
                    {
                        finder.Selector.SourceLocation = Group.GuardLocation;
                        AITargetInfo targetInfo = finder.Selector.TargetInfo;
                        targetInfo.Mode = AITargetMode.GuardArea;
                        finder.Selector.TargetInfo = targetInfo;
                    }

                    int moves = Army.Moves(SelectedUnits);
                    finder.Selector.MovePointsMax = moves;
                });
                Enter(Step.MoveToGuardTarget);
                break;
            case Step.MoveToGuardTarget:
                _ = Targets.Validate();
                if (Targets.Count != 0)
                {
                    if (Army.Moves(SelectedUnits) != Army.MovePoints(SelectedUnits) || Group.GuardLocation != Location)
                    {
                        using MoveControlSettings settings = new(null) { Player = Army.Player, Holder = CreationHolder() };
                        settings.Mode |= MoveModes.AI;
                        settings.SetSourcePosition(Army.Location);
                        settings.MovePointsMax = Army.MovePoints(SelectedUnits);
                        settings.ArmyHexSprite = ArmyHexSprite;
                        settings.SelectedUnits = SelectedUnits;
                        settings.MovePointTable = MovePointTable;
                        Engine.StrategicMap.MoveControl.ProcessMove(settings);
                        for (int i = Targets.Count - 1; i >= 0; i--)
                        {
                            if (settings.GetMovePointsMapCoordinate(Targets[i].Location) == MovePoints.Unreached)
                            {
                                Targets.Delete(i);
                            }
                        }
                    }

                    if (Targets.Count != 0)
                    {
                        Targets.SortOnPriority();
                        SetupME();
                        AIGroupControlTarget targetLocation = Targets[0];
                        AIGroupControlTarget target = Targets[0];
                        ExecuteME(Targets[0].Location.X, target.Location.Y, mapLevel: targetLocation.Location.MapLevel);
                        Targets.Delete(0);
                    }
                    else
                    {
                        Enter(Step.ReturnToPost);
                    }
                }
                else
                {
                    Enter(Step.ReturnToPost);
                }

                break;
            case Step.ReturnToPost:
                if (Group.GuardLocation != Location)
                {
                    MapField mapField = Engine.StrategicMap.MapContainer.GetFieldMapCoordinate(Group.GuardLocation);
                    if (mapField.GetPlayer() is null || mapField.GetPlayer() == Group.Player)
                    {
                        SetupME();
                        GuardAreaAIGroup guardAreaAIGroup = Group;
                        ExecuteME(guardAreaAIGroup.GuardLocation.X, guardAreaAIGroup.GuardLocation.Y, mapLevel: guardAreaAIGroup.GuardLocation.MapLevel);
                    }
                    else
                    {
                        Done();
                    }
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

    // IndependentAG.pas:280
    public override void ProcessStatesLooped() => ProcessStates();

    private Step _step;

    private void Enter(Step step)
    {
        _step = step;
        ClearDone();
    }

    protected internal override void Restart() => Enter(Step.FindGuardTargets);

    private enum Step
    {
        FindGuardTargets,
        MoveToGuardTarget,
        ReturnToPost,
    }
}
