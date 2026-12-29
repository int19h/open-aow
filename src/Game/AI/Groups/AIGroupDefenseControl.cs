// Translated from AoWE.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Engine.Nodes;
using Aow.Game.Units;

namespace Aow.Game.AI.Groups;

// selector, mode, defend mode
public class AIGroupDefenseControl : AIGroupTask
{
    // AIGroup.pas:1807
    public AIGroupDefenseControl(CustomNode? owner) : base(owner)
    {
        Selector = new GroupDefenseSelector(this);
        // AIGroup.pas:1811. AoWEPACK.dpl 0x55739F70 holds 0x05 (Produce | OptimizeLocation).
        Mode = Modes.Produce | Modes.OptimizeLocation;
        DefendMode = GroupDefendMode.Wait;
        Enter(Step.ChooseDefenders);
    }

    public GroupDefendMode DefendMode { get; init; }

    [field: SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Construction snapshots record this field, and an auto property changes the recorded name.")]
    internal GroupDefenseSelector Selector { get; }

    [field: SuppressMessage("Style", "IDE0032:Use auto property", Justification = "Construction snapshots record this field, and an auto property changes the recorded name.")]
    internal Modes Mode { get; }

    // AIGroup.pas:1816
    public override void Dispose()
    {
        Selector.Dispose();
        base.Dispose();
    }

    // AIGroup.pas:1822
    public override bool Busy => !IsDone && Status.Contains(AIGroupTaskStatuses.Activated);

    // AIGroup.pas:1827
    public override bool Activate(AIGroupControl control)
    {
        GroupControl = control;
        Enter(Step.ChooseDefenders);
        return true;
    }

    // AIGroup.pas:1834
    public override bool Process()
    {
        switch (_step)
        {
            case Step.ChooseDefenders:
                {
                    AIGroupControl aiGroupControl = GroupControl;
                    _ = Selector.Execute(aiGroupControl.Group, aiGroupControl.Location.X, aiGroupControl.Location.Y, mapLevel: aiGroupControl.Location.MapLevel, units: null);
                }

                if (Selector.Defenders.Count != 0)
                {
                    switch (DefendMode)
                    {
                        case GroupDefendMode.Split:
                            UnitUserList units = new(null)
                            {
                                Holder = CreationHolder()
                            };
                            {
                                AIGroupControl aiGroupControl = GroupControl;
                                _ = Selector.GetDefenders(aiGroupControl.Group.Player, aiGroupControl.Location.X, aiGroupControl.Location.Y, mapLevel: aiGroupControl.Location.MapLevel, units);
                            }

                            int index = units.IndexOfBehavior(GroupBehavior.Passive);
                            AIGroup group;
                            if (index == -1)
                            {
                                group = Engine.StrategicMap.AIGroupManager.CreateGroup(GroupControl.Group.Player, relation: GroupControl.Group.IndependentRelation, behavior: GroupBehavior.Passive);
                                _ = group.AddUnits(Selector.Defenders.Units);
                                _ = group.SetupTarget(GroupControl.Location, movePoints: 0, targetType: AIGroupTargetStatus.None, mode: 2, targetTransporter: null, gold: 0, mana: 0);
                            }
                            else
                            {
                                // The list found the unit by the behavior of its group.
                                group = units.GetUnit(index).Group!;
                                _ = group.AddUnits(Selector.Defenders.Units);
                            }

                            units.Dispose();
                            Done();
                            break;
                        case GroupDefendMode.Wait:
                            GroupControl.Done();
                            if (Mode.Contains(Modes.Produce))
                            {
                                Enter(Step.Finish);
                            }

                            break;
                        case GroupDefendMode.Custom:
                            GroupControl.ContinueAfterDefense();
                            Done();
                            break;
                        default:
                            break;
                    }
                }
                else
                {
                    Done();
                }

                break;
            case Step.Finish:
                Done();
                break;
            default:
                break;
        }

        return false;
    }

    [Flags]
    public enum Modes : byte
    {
        None = 0,
        Produce = 1 << 0,
        Recruit = 1 << 1,
        OptimizeLocation = 1 << 2,
    }

    public enum GroupDefendMode : byte
    {
        Split = 0, Wait = 1, Custom = 2
    }

    private Step _step;

    private void Enter(Step step)
    {
        _step = step;
        ClearDone();
    }

    protected internal override void Restart() => Enter(Step.ChooseDefenders);

    protected internal override string StepName => IsDone ? "Done" : _step.ToString();

    private enum Step
    {
        ChooseDefenders,
        Finish,
    }
}
