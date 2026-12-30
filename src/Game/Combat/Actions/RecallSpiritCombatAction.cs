// Translated from CombatSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Magic.Abilities;
using Aow.Game.Units;

namespace Aow.Game.Combat.Actions;

// inherited source ID, target ID, mana, success, spell ID
public class RecallSpiritCombatAction(CustomNode? owner) : ExclusiveCombatSpellCombatAction(owner)
{
    // CombatSpells.pas:1950
    public new const int ClassId = 131_781;

    private const int SpiritPuppetResourceIndex = 130;

    // Replaces a destroyed corpse slot with a newly created unit without mutating the old troop.
    protected override bool AllowsRetiredTarget(CombatObject target)
        => target.Status.Contains(CombatObjectStatuses.Destroyed);

    // CombatSpells.pas:1953
    protected override void ExecuteCore(Battle combat)
    {
        base.ExecuteCore(combat);
        if (Succeeded)
        {
            // The action names two objects of the battle, which keeps its objects until it ends.
            CombatUnit source = combat.CombatData.FindId<CombatUnit>(SourceId)!;
            CombatUnit target = combat.CombatData.FindId<CombatUnit>(TargetId)!;
            Unit newUnit = new(null) { Holder = CreationHolder() };
            newUnit.SetUnitResource(Engine.GamePack.UnitResources.GetUnitResourceOrNull(SpiritPuppetResourceIndex));
            newUnit.SetPlayer(source.Troop.Player);
            _ = newUnit.ExpandAbility(AbilityId.CombatResurrected);
            newUnit.Activate();
            target.SetUnit(newUnit);
            newUnit.EndCreationHold();
            target.SetStatus(target.Status & ~CombatObjectStatuses.Destroyed);
            target.SetCombatPlayer(source.CombatPlayer);
        }
    }
}
