// Translated from Dungeon.pas.
using Aow.Engine.Nodes;

using Aow.Game.Audio;
using Aow.Game.Commands;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Events;

// FX, FY, FL
public partial class PrisonersJoinEventLog(CustomNode? owner, EngineObject holder) : JoinEventLog(owner, holder: holder)
{
    public MapCoordinate Location { get; set; }

    // Dungeon.pas:292
    public override Verdict Accept()
    {
        StrategicMap strategicMap = GetEngine().StrategicMap;
        Dungeon? dungeon = strategicMap.MapContainer.GetField(Location.X, Location.Y, Location.MapLevel).FindOwnedChild<Dungeon>(Dungeon.ClassId);
        if (dungeon is not null && !strategicMap.Players.GetPlayers(Player).GetBusy())
        {
            StructureTokenEvent tokenEvent = dungeon.CreateTokenEvent();
            dungeon.SetupTokenEvent(tokenEvent);
            tokenEvent.Param = PlayerIdExtensions.ToOriginal(Player);
            tokenEvent.Action = 1;
            TokenControl eventControl = GetEngine().StrategicMap.TokenManager.GetTokenControl(Player);
            eventControl.AddEvent(tokenEvent);
            return Verdict.Allow;
        }
        else
        {
            return new Verdict.Refused();
        }
    }

    // Dungeon.pas:311
    public override bool Cancel()
    {
        Dungeon? dungeon = GetEngine().StrategicMap.MapContainer.GetField(Location.X, Location.Y, Location.MapLevel).FindOwnedChild<Dungeon>(Dungeon.ClassId);
        if (dungeon is not null)
        {
            for (int i = 0, last = dungeon.Prisoners.Units.Count - 1; i <= last; i++)
            {
                UnitType unitType = dungeon.Prisoners.Units.GetUnit(i).GetUnitType();
                if (unitType is UnitType.Humanoid or UnitType.Creature)
                {
                    int index = dungeon.Prisoners.Units.GetUnit(i).UnitGraphicsResourceIndex;
                    if (GetEngine().GamePack.UnitGraphicsResources.GetUnitGraphicsResourceOrNull(index) is not null)
                    {
                        // The sample is presentation: it comes from the sound generator (issue 417).
                        int random = SoundRandom.Pick(15);
                        UnitGraphicsResource? unitGraphicsResource = GetEngine().GamePack.UnitGraphicsResources.GetUnitGraphicsResource(index);
                        _ = unitGraphicsResource.SfxLibraries[3].Play(0, volume: 100, looped: false, delay: random, panning: SamplePanning.Center, callback: null);
                    }
                }
            }
        }

        return true;
    }
}
