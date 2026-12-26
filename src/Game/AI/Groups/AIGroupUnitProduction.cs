// Translated from AoWE.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Engine.Nodes;

using Aow.Game.Units;

namespace Aow.Game.AI.Groups;

// unit, production location, gold, mana, upkeep, production time, priority,
// research
public sealed class AIGroupUnitProduction(CustomNode? owner) : EngineObject(owner), IOwned<AIGroupUnitProductionList>, IOwnedSink<AIGroupUnitProductionList>
{
    // A reference list holds the production and owns it only while the list saves or loads it, and
    // nothing else owns it. AcceptsOwner admits only that list.
    public new AIGroupUnitProductionList Owner => GetOwner<AIGroupUnitProductionList>();

    protected sealed override bool AcceptsOwner(CustomNode owner) => owner is AIGroupUnitProductionList;

    void IOwnedSink<AIGroupUnitProductionList>.SetOwner(AIGroupUnitProductionList owner) => SetOwner(owner);

    // SetU sets it when the production is made. Before that and after DropUnit it is null, and a reader that
    // asks for that state reads the nullable twin.
    [AllowNull]
    public Unit Unit { get => field!; private set; }
    public Unit? UnitOrNull => Unit;
    // The control sets it when it makes the production. A production of the group at a place that the finder did not
    // list has none.
    [AllowNull]
    public AIGroupProductionLocation ProductionLocation { get => field!; set; }
    public int Gold { get; set; }
    public int Mana { get; set; }
    public int GoldUpkeep { get; set; }
    public int ManaUpkeep { get; set; }
    public int ProductionTime { get; set; }
    public int Priority { get; set; }
    public bool Research { get; set; }

    /// <summary>
    /// The entry is over: no list has it any more. It gives its unit up, and a prototype that the combat predictor
    /// does not have either is discarded (AIGroup.pas:2395).
    /// </summary>
    public void DropUnit() => SetU(null);

    // AIGroup.pas:2415
    public void SetU(Unit? unit)
    {
        if (unit != Unit)
        {
            Unit? previous = UnitOrNull;
            if (unit is { IsProductionPrototype: true })
            {
                unit.ProductionAttached();
            }

            Unit = unit;
            if (previous is { IsProductionPrototype: true })
            {
                previous.ProductionDetached();
            }
        }
    }
}
