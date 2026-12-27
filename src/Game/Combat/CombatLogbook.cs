// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Formats.Tree;

namespace Aow.Game.Combat;

// InitialData. FinalData. Actions. result flag
public sealed class CombatLogbook : EngineObject
{
    // Combat2.pas:381
    public new const int ClassId = 131_749;

    // Combat2.pas:349
    public CombatLogbook(CustomNode? owner) : base(owner)
    {
        Actions = new CombatActionList(null) { Holder = CreationHolder() };
        FinalData = new CombatData(null) { Holder = CreationHolder() };
        InitialData = new CombatData(null) { Holder = CreationHolder() };
        PlayerEliminated = false;
    }

    public CombatData InitialData { get; }
    public CombatData FinalData { get; }
    public CombatActionList Actions { get; }

    public bool PlayerEliminated { get; set; }

    // Combat2.pas:396
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        persister.Object("InitialData", objectValue: InitialData);
        persister.Object("FinalData", objectValue: FinalData);
        persister.Object("Actions", objectValue: Actions);
        PlayerEliminated = persister.Boolean("PlayerEliminated", value: PlayerEliminated);
    }

    // Combat2.pas:374
    public override void Clear()
    {
        FinalData.Clear();
        InitialData.Clear();
        Actions.Clear();
    }

    // Combat2.pas:368
    public void SetInitialData(CombatData data) => InitialData.Assign(data, engine: GetEngine());

    // Combat2.pas:371
    public void SetFinalData(CombatData data) => FinalData.Assign(data, engine: GetEngine());
}
