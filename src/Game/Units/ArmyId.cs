// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Draw;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Units;

// UnitIds. Player. FX, FY, FL
public sealed partial class ArmyId(CustomNode? owner) : EngineObject(owner)
{

    public new const int ClassId = 131_616;

    public List<int> UnitIds { get; } = [];

    /// <summary>The stored default of <see cref="UnitIds"/>, 0 from the constructor. A load keeps a different one.</summary>
    public int UnitIdsDefault { get; private set; }

    public PlayerId? Player { get; set; } = PlayerId.Independent;

    public MapCoordinate Location { get; set; }

    // Army.PAS:7
    public override void Dispose() => base.Dispose();

    // Army.PAS:24
    public bool Valid()
    {
        bool result;
        if (Location.IsPlaced)
        {
            ArmyHexSprite? armyHexSprite = GetEngine().StrategicMap.MapContainer.GetField(Location.X, Location.Y, Location.MapLevel).GetArmyHexSprite();
            if (armyHexSprite is not null && armyHexSprite.Army.Player == Player)
            {
                int idIndex = UnitIds.Count;
                result = true;
                while (result && idIndex != 0)
                {
                    idIndex -= 1;
                    int unitId = UnitIds[idIndex];
                    result = armyHexSprite.Army.Units.IndexOfId(unitId) != -1;
                }
            }
            else
            {
                return false;
            }
        }
        else
        {
            return false;
        }

        return result;
    }

    // Army.PAS:45
    public (ArmyHexSprite Sprite, int Selection)? RetrieveArmy()
    {
        if (!Location.IsPlaced)
        {
            return null;
        }

        ArmyHexSprite? armyHexSprite = GetEngine().StrategicMap.MapContainer.GetField(Location.X, Location.Y, Location.MapLevel).GetArmyHexSprite();
        if (armyHexSprite is null || armyHexSprite.Army.Player != Player)
        {
            return null;
        }

        int selection = 0;
        for (int i = UnitIds.Count - 1; i >= 0; i--)
        {
            int index = armyHexSprite.Army.Units.IndexOfId(UnitIds[i]);
            if (index == -1)
            {
                return null;
            }

            selection = (selection | (1 << index)).TruncateToByte();
        }

        return (armyHexSprite, selection);
    }
}
