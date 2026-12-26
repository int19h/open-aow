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
    public override void TargetFoundEvent(AIGroupTargetFinder sender, AIGroupControlTarget target, ref bool searchDone)
    {
        SetupCP(target);
        // { Original also accepts crDefeat when the subsequent efficiency tests pass. }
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

    // IndependentAG.pas:205
    public override void ProcessStates()
    {
        switch (_step)
        {
            case Step.FindGuardTargets:
                if (Group.GuardLocation.X == -1)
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

                    int moves = Army.Moves(Selection);
                    finder.Selector.MovePointsMax = moves;
                });
                Enter(Step.MoveToGuardTarget);
                break;
            case Step.MoveToGuardTarget:
                _ = Targets.Validate();
                if (Targets.Count != 0)
                {
                    if (Army.Moves(Selection) != Army.MovePoints(Selection) || Group.GuardLocation != Location)
                    {
                        MoveControlSettings settings = RefCountedInitialization.Run(
                            () => new MoveControlSettings(null),
                            initialize: built =>
                            {
                                built.Player = Army.Player;
                                built.Holder = CreationHolder();
                            });
                        RefCountedInitialization.HandOffAndRelease(settings, handOff: () =>
                        {
                            settings.Mode |= MoveModes.AI;
                            settings.SetSourcePosition(Army.Location);
                            settings.MovePointsMax = Army.MovePoints(Selection);
                            settings.ArmyHexSprite = ArmyHexSprite;
                            settings.Selection = Selection;
                            settings.MovePointTable = MovePointTable;
                            GetEngine().StrategicMap.MoveControl.ProcessMove(settings);
                            for (int i = Targets.Count - 1; i >= 0; i--)
                            {
                                if (settings.GetMovePointsMapCoordinate(Targets.GetTargets(i).Location) == 16777215)
                                {
                                    Targets.Delete(i);
                                }
                            }
                        });
                    }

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
                    MapField mapField = GetEngine().StrategicMap.MapContainer.GetFieldMapCoordinate(Group.GuardLocation);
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
