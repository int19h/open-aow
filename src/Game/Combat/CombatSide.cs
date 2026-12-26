// Translated from AoWE.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.Combat;

// SideIndex. Opponent. Strength. ConquerCount
public sealed class CombatSide(CustomNode? owner) : OwningNode(owner), IChildList<CombatObject>
{
    // The child in slot index, read as the original reads the list, without a range check.
    // AcceptsChild admits only a CombatObject, so the cast never fails.
    public CombatObject this[int index] => GetChild<CombatObject>(index);

    protected sealed override bool AcceptsChild(EngineObject child) => child is CombatObject;

    int IChildSink<CombatObject>.AddChild(CombatObject child) => AddChild(child);

    public int SideIndex { get; set; }
    // The battle links its two sides in its constructor.
    public CombatSide Opponent { get; set; } = null!;
    public int Strength { get; private set; }
    public int ConquerCount { get; private set; }

    // Combat.pas:6008
    public CombatObject GetObjects(int index) => this[index];

    // The caller sets up only units on the side it reads here, so the cast never fails there.
    public T GetObjects<T>(int index) where T : CombatObject => (T)GetObjects(index);

    // Combat.pas:6026
    public int GetUndestroyedConquerObjects() => this.Count(static combatObject =>
        ((CombatObjectStatuses.Destroyed | CombatObjectStatuses.Fled) & combatObject.Status) == CombatObjectStatuses.None
        && combatObject is not CombatUnit { Troop.IsRetired: true }
        && combatObject.ControlMode.Contains(CombatObjectControlModes.ConquerObject));

    // Combat.pas:6052
    public void UpdateSettings()
    {
        Strength = 0;
        ConquerCount = 0;
        foreach (CombatObject combatObject in this.Reverse())
        {
            int targetCount = combatObject.Targets.Count;
            if (targetCount > 0)
            {
                Strength += combatObject.CombatValue / targetCount;
            }

            if (combatObject.TargetedBy.Count > 0 && combatObject.AttackerCount == 0)
            {
                ConquerCount += 1;
            }
        }
    }
}
