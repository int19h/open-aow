// Translated from BehaviorAG.pas.
using Aow.Engine.Nodes;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;

namespace Aow.Game.AI.Groups;

public class SkirmishAIGroupControl(CustomNode? owner) : BehaviorAIGroupControl(owner)
{

    // BehaviorAG.pas:738
    public override void ProcessStates()
    {
        switch (_step)
        {
            case Step.FindTargets:
                Targets.Clear();
                StartPlugin(new AIGroupTargetFinder(null) { Holder = CreationHolder() }, setup: finder =>
                {
                    _ = finder.Setup(this);
                    if (Group.Transporter is null)
                    {
                        Troop? availableTransporter = FindAvailableTransporter();
                        finder.Selector.SetTransporter(availableTransporter);
                    }
                    else
                    {
                        finder.Selector.SetTransporter(Group.Transporter);
                    }
                });
                Enter(Step.SelectTarget);
                break;
            case Step.SelectTarget:
                if (Targets.Count != 0)
                {
                    _ = TargetSelector.Setup(this);
                    TargetSelector.Superiority = 3;
                    TargetSelector.NearSuperiority = 2;
                    TargetSelector.Mode &= ~(AIGroupTargetingModes.Cooperate | AIGroupTargetingModes.Recruit | AIGroupTargetingModes.Produce);
                    ActivatePlugin(TargetSelector);
                    Enter(Step.FollowSelection);
                }
                else
                {
                    Enter(Step.ReassignGroup);
                }

                break;
            case Step.FollowSelection:
                if (TargetSelector.TargetStatus == AIGroupTargetingStatus.TargetConquered)
                {
                    Enter(Step.RestartOrFinish);
                }
                else
                {
                    if (TargetSelector.TargetStatus == AIGroupTargetingStatus.NoTargetsFound)
                    {
                        Enter(Step.ReassignGroup);
                    }
                    else
                    {
                        Done();
                    }
                }

                break;
            case Step.RestartOrFinish:
                Player? player = GetEngine().StrategicMap.Players.GetPlayers(Group.Player);
                if (player.PlayerType is PlayerType.Cpu3 or PlayerType.Cpu4 or PlayerType.Cpu5)
                {
                    Enter(Step.FindTargets);
                }
                else
                {
                    Done();
                }

                break;
            case Step.ReassignGroup:
                if (Group.Transporter is not null)
                {
                    _ = Group.DeleteUnit(Group.Transporter);
                }

                GroupBehavior randomGroupBehavior = GetEngine().StrategicMap.Players.GetPlayers(Group.Player).AIControl.GetRandomGroupBehavior();
                AIGroup group = GetEngine().StrategicMap.AIGroupManager.CreateGroup(Group.Player, relation: 0, behavior: randomGroupBehavior);
                _ = group.AddUnits(Group.Units);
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
        SelectTarget,
        FollowSelection,
        RestartOrFinish,
        ReassignGroup,
    }
}
