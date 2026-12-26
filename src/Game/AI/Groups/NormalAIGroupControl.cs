// Translated from BehaviorAG.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;

namespace Aow.Game.AI.Groups;

public class NormalAIGroupControl(CustomNode? owner) : BehaviorAIGroupControl(owner)
{

    // BehaviorAG.pas:172
    public override void ProcessStates()
    {
        switch (State)
        {
            case 0:
                StartPlugin(new AIGroupDefenseControl(null)
                {
                    Holder = CreationHolder(),
                    DefendMode = AIGroupDefenseControl.GroupDefendMode.Split
                });
                State += 1;
                break;
            case 1:
                if (Group.Units.Count > 0)
                {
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
                    State += 1;
                }
                else
                {
                    Done();
                }

                break;
            case 2:
                if (Targets.Count != 0)
                {
                    StartPlugin(new AIRecruitmentGroupFinder(null) { Holder = CreationHolder() }, setup: recruitment => _ = recruitment.Setup(this));
                    State += 1;
                }
                else
                {
                    State = 10;
                }

                break;
            case 3:
                if (Targets.Count != 0)
                {
                    ProductionLocations.Clear();
                    StartPlugin(new AIProductionLocationFinder(null) { Holder = CreationHolder() }, setup: production => _ = production.Setup(this));
                    State += 1;
                }
                else
                {
                    State = 10;
                }

                break;
            case 4:
                if (Targets.Count != 0)
                {
                    _ = TargetSelector.Setup(this);
                    TargetSelector.Superiority = (float)1.5;
                    TargetSelector.PathStrengthFactor = (float)0.9;
                    TargetSelector.CurrentPathStrengthFactor = (float)0.7;
                    TargetSelector.NearSuperiority = (float)1.3;
                    TargetSelector.MultiTargetFactor = 2;
                    ActivatePlugin(TargetSelector);
                    State += 1;
                }
                else
                {
                    State += 1;
                }

                break;
            case 5:
                if (TargetSelector.TargetStatus == AIGroupTargetingStatus.TargetConquered)
                {
                    StartPlugin(new AIGroupRazeControl(null) { Holder = CreationHolder() }, setup: raze => _ = raze.Setup(this));
                    State = 6;
                }
                else
                {
                    if (TargetSelector.TargetStatus == AIGroupTargetingStatus.NoTargetsFound)
                    {
                        State = 10;
                    }
                    else
                    {
                        Done();
                    }
                }

                break;
            case 6:
                Player? player = GetEngine().StrategicMap.Players.GetPlayers(Group.Player);
                if (player.PlayerType is PlayerType.Cpu3 or PlayerType.Cpu4 or PlayerType.Cpu5)
                {
                    State = 0;
                }
                else
                {
                    Done();
                }

                break;
            case 10:
                StartPlugin(new AIGroupDefendTargetSelector(null) { Holder = CreationHolder() }, setup: defend => _ = defend.Setup(this));
                State = 11;
                break;
            case 11:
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
}
