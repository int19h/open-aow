// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Commands;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.World.Structures;

// { Interface declaration run owned by P1. }
public class StructureConstructionControl(CustomNode? owner) : ConstructionControl(owner)
{

    // Structur.PAS:3195
    public override Verdict CanConstruct(Troop troop)
    {
        Verdict locationVerdict = ValidateLocation(troop);
        if (!locationVerdict.IsAllowed)
        {
            return locationVerdict;
        }

        Verdict costVerdict = base.CanConstruct(troop);
        return costVerdict.IsAllowed && StructureResource(troop) is null ? new Verdict.Refused() : costVerdict;
    }

    // Structur.PAS:3201
    public override bool Construct(Troop troop)
    {
        if (CanConstruct(troop).IsAllowed && !GetEngine().StrategicMap.Players.GetPlayers(troop.Player).GetBusy())
        {
            ConstructStructureTokenEvent tokenEvent = new(null)
            {
                Holder = CreationHolder(),
                UnitId = troop.UnitId,
                Player = troop.Player,
                ControlId = Id(),
            };
            TokenControl tokenControl = GetEngine().StrategicMap.TokenManager.GetTokenControl(troop.Player);
            tokenControl.AddEvent(tokenEvent);
            return true;
        }
        else
        {
            return false;
        }
    }

    // Structur.PAS:3162
    public virtual Verdict ValidateLocation(Troop troop)
    {
        bool result = true;
        StructureResource? resource = StructureResource(troop);
        MapCoordinate location = troop.GetLocation();
        int x = location.X;
        int y = location.Y;
        int mapLevel = location.MapLevel;
        MapLevel level = GetEngine().StrategicMap.MapContainer.GetMapLevel(mapLevel);
        HexNumberWalkData walk = new(x, y, radius: 0);
        // Every construction control that runs names a resource of the game set.
        while (resource!.TerrainList.Count > walk.HexNumber && result)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                if (resource.TerrainList.GetUsed(walk.HexNumber))
                {
                    MapField mapField = level.GetField(walk.X, walk.Y);
                    result = mapField.GetPlayer() is null || mapField.GetPlayer() == troop.Player;
                    result = result && mapField.FindNoneTransparentHexSprite(typeof(Structure)) is null;
                    result = result && mapField.OverlayType is not (OverlayType.Mountain or OverlayType.Hill);
                    result = result && mapField.TerrainNumber is (>= (sbyte)TerrainType.Grass and <= (sbyte)TerrainType.Wasteland) or (sbyte)TerrainType.Dirt;
                }
            }
            else
            {
                result = false;
            }

            walk.Advance();
        }

        return result
            ? Verdict.Allow
            : new Verdict.Refused(AbilityRules.TranslateResourceString(GetEngine(), text: s_cannotBuildOnCurrentLocationText));
    }

    // Structur.PAS:3158
    public virtual StructureResource? StructureResource(Troop troop) => null;

    private static readonly string s_cannotBuildOnCurrentLocationText = "Cannot build on current location";
}
