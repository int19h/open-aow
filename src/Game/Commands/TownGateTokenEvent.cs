// Translated from CitySpells.pas.
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Commands;

// army ID. destination coordinates
public class TownGateTokenEvent(CustomNode? owner) : CityTargetSpellTokenEvent(owner)
{

    // CitySpells.pas:397
    public new const int ClassId = 135_950;

    public ArmyId? ArmyId { get; set; }

    public MapCoordinate TeleportLocation { get; internal set; }

    // CitySpells.pas:400
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        TeleportLocation = persister.PackedCoordinate("TeleportLocation", value: TeleportLocation);
        ArmyId = persister.Created("ArmyId", persistable: ArmyId);
    }

    // CitySpells.pas:407
    public override bool Validate(Hero source)
    {
        // The spell gives the event the id, or the load reads it.
        bool result = base.Validate(source) && ArmyId!.Valid();
        if (result)
        {
            // Valid says that the army is there.
            (ArmyHexSprite armyHexSprite, TroopSelection selection) = ArmyId!.RetrieveArmyUnits()!.Value;
            return Engine.GamePack.SpellControl.GetSpell<TownGate>(SpellId.FromInt32(SpellIdExtensions.ToOriginal(EventSpellId))).ValidTeleportLocation(armyHexSprite, units: selection, TeleportLocation.X, TeleportLocation.Y, mapLevel: TeleportLocation.MapLevel);
        }

        return result;
    }
}
