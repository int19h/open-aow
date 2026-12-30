// Translated from ExploreS.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.World.Structures;

// { ot=1 }
public sealed class DefendersArmy(CustomNode? owner) : Army(owner)
{

    // ExploreS.pas:71
    public override bool CanAddUnit(Troop troop)
    {
        bool result = base.CanAddUnit(troop);
        return result && !troop.IsTransporter() && troop.ValidTerrain(terrainType: TerrainType.Grass.ToOriginal(), overlayType: (int)OverlayType.Road);
    }
}
