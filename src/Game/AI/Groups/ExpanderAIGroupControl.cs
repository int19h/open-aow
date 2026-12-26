// Translated from BehaviorAG.pas.
using Aow.Engine.Nodes;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;

namespace Aow.Game.AI.Groups;

public class ExpanderAIGroupControl(CustomNode? owner) : BehaviorAIGroupControl(owner)
{

    // BehaviorAG.pas:511
    public override void ProcessStates()
    {
        switch (_step)
        {
            case Step.SplitDefense:
                StartPlugin(new AIGroupDefenseControl(null)
                {
                    Holder = CreationHolder(),
                    DefendMode = AIGroupDefenseControl.GroupDefendMode.Split
                });
                Enter(Step.FindTargets);
                break;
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
                Enter(Step.FindRecruits);
                break;
            case Step.FindRecruits:
                if (Targets.Count != 0)
                {
                    StartPlugin(new AIRecruitmentGroupFinder(null) { Holder = CreationHolder() }, setup: recruitment => _ = recruitment.Setup(this));
                    Enter(Step.FindProduction);
                }
                else
                {
                    Enter(Step.Wander);
                }

                break;
            case Step.FindProduction:
                if (Targets.Count != 0)
                {
                    ProductionLocations.Clear();
                    StartPlugin(new AIProductionLocationFinder(null) { Holder = CreationHolder() }, setup: production => _ = production.Setup(this));
                    Enter(Step.SelectTarget);
                }
                else
                {
                    Enter(Step.Wander);
                }

                break;
            case Step.SelectTarget:
                if (Targets.Count != 0)
                {
                    _ = TargetSelector.Setup(this);
                    TargetSelector.MoveDayFactor = (float)0.05;
                    TargetSelector.Priorities.SetupBonus = 25;
                    TargetSelector.Priorities.ExecuteBonus = 25;
                    TargetSelector.Priorities.MoveDayPenalty = -10;
                    TargetSelector.Priorities.ImmediateBonus = 10;
                    TargetSelector.Priorities.TransportPenalty = -25;
                    ActivatePlugin(TargetSelector);
                    Enter(Step.FollowSelection);
                }
                else
                {
                    Enter(Step.FollowSelection);
                }

                break;
            case Step.FollowSelection:
                if (TargetSelector.TargetStatus == AIGroupTargetingStatus.TargetConquered)
                {
                    StartPlugin(new AIGroupRazeControl(null) { Holder = CreationHolder() }, setup: raze => _ = raze.Setup(this));
                    Enter(Step.RestartOrFinish);
                }
                else
                {
                    if (TargetSelector.TargetStatus == AIGroupTargetingStatus.NoTargetsFound)
                    {
                        Enter(Step.Wander);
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
                    Enter(Step.SplitDefense);
                }
                else
                {
                    Done();
                }

                break;
            case Step.Wander:
                StartPlugin(new AIGroupWanderControl(null) { Holder = CreationHolder() }, setup: wander =>
                {
                    _ = wander.Setup(this);
                    wander.MovePointsMax = 100;
                });
                Enter(Step.ReleaseTransport);
                break;
            case Step.ReleaseTransport:
                if (Group.Transporter is not null)
                {
                    _ = Group.DeleteUnit(Group.Transporter);
                }

                CombineIdleGroups();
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

    protected internal override void Restart() => Enter(Step.SplitDefense);

    private enum Step
    {
        SplitDefense,
        FindTargets,
        FindRecruits,
        FindProduction,
        SelectTarget,
        FollowSelection,
        RestartOrFinish,
        Wander,
        ReleaseTransport,
    }
}
