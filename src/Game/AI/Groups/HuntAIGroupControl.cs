// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Combat;

using Aow.Game.Draw;

using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.AI.Groups;

public class HuntAIGroupControl(CustomNode? owner) : AIGroupControl(owner)
{
    private const int TargetPriorityBase = 1_000;

    public new HuntAIGroup Group => GetGroup<HuntAIGroup>();

    // AIGroup.pas:1479
    public override void TargetFoundEvent(AIGroupTargetFinder sender, AIGroupControlTarget target)
    {
        MapField field = Engine.StrategicMap.MapContainer.GetFieldMapCoordinate(target.Location);
        if (field.GetPlayer() != Group.Player)
        {
            ArmyHexSprite? army = field.FindArmyHexSprite();
            if (army is not null)
            {
                HuntAIGroup group = Group;
                bool found = group.Targets.Any(huntTarget => huntTarget.Troop is { } troop && army.Army.Units.IndexOf(troop) != -1);
                if (found)
                {
                    SetupCP(target);
                    CombatResult execute = CombatPredictor.Execute();
                    if (execute is CombatResult.Victory or CombatResult.Defeat or CombatResult.NoDefenders)
                    {
                        if (CombatPredictor.GetEfficiency() != 0)
                        {
                            target.Data = target.Data with { Priority = TargetPriorityBase - target.MovePoints };
                            base.TargetFoundEvent(sender, target);
                        }
                    }
                }
            }
        }
    }

    // AIGroup.pas:1515
    public override void ProcessStates()
    {
        switch (_step)
        {
            case Step.FindHuntedUnits:
                HuntAIGroup group = Group;
                {
                    for (int i = group.Targets.Count - 1; i >= 0; i--)
                    {
                        Troop? troop = group.Targets[i].LiveTroop;
                        if (troop is null || troop.Player == PlayerId.Independent)
                        {
                            group.Targets.RemoveAt(i);
                        }
                    }
                }

                if (group.Targets.Count != 0)
                {
                    StartPlugin(new AIGroupTargetFinder(null) { Holder = CreationHolder() }, setup: finder =>
                    {
                        _ = finder.Setup(this);
                        AITargetInfo targetInfo = finder.Selector.TargetInfo;
                        targetInfo.Mode = AITargetMode.Hunt;
                        finder.Selector.TargetInfo = targetInfo;
                    });
                    Enter(Step.MoveToHuntTarget);
                }
                else
                {
                    AIGroup newGroup = Engine.StrategicMap.AIGroupManager.CreateGroup(Group.Player, relation: Group.IndependentRelation, behavior: GroupBehavior.Patrol);
                    _ = newGroup.AddUnits(Group.Units);
                    Done();
                }

                break;
            case Step.MoveToHuntTarget:
                if (Targets.Count != 0)
                {
                    SetupME();
                    AIGroupControlTarget targetForLevel = Targets[0];
                    AIGroupControlTarget targetForY = Targets[0];
                    ExecuteME(Targets[0].Location.X, targetForY.Location.Y, mapLevel: targetForLevel.Location.MapLevel);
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

    protected internal override void Restart() => Enter(Step.FindHuntedUnits);

    private enum Step
    {
        FindHuntedUnits,
        MoveToHuntTarget,
    }
}
