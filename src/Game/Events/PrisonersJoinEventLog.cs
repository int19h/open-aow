// Translated from Dungeon.pas.
using Aow.Engine.Nodes;

using Aow.Game.Audio;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Events;

// FX, FY, FL
public partial class PrisonersJoinEventLog(CustomNode? owner, EngineObject holder) : JoinEventLog(owner, holder: holder)
{
    public MapCoordinate Location { get; init; }

    // Dungeon.pas:292
    public override Verdict Accept()
    {
        StrategicMap strategicMap = Engine.StrategicMap;
        Dungeon? dungeon = strategicMap.MapContainer.GetField(Location.X, Location.Y, Location.MapLevel).FindOwnedChild<Dungeon>(Dungeon.ClassId);
        if (dungeon is not null && !strategicMap.Players[Player].IsBusy)
        {
            dungeon.AddLiberationCommand(Player);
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
        Dungeon? dungeon = Engine.StrategicMap.MapContainer.GetField(Location.X, Location.Y, Location.MapLevel).FindOwnedChild<Dungeon>(Dungeon.ClassId);
        if (dungeon is not null)
        {
            for (int i = 0, last = dungeon.Prisoners.Units.Count - 1; i <= last; i++)
            {
                UnitType unitType = dungeon.Prisoners.Units[i].UnitType;
                if (unitType.IsBeing)
                {
                    int index = dungeon.Prisoners.Units[i].UnitGraphicsResourceIndex;
                    if (Engine.GamePack.UnitGraphicsResources.GetUnitGraphicsResourceOrNull(index) is not null)
                    {
                        // The sample is presentation: it comes from the sound generator (issue 417).
                        int random = SoundRandom.Pick(15);
                        UnitGraphicsResource? unitGraphicsResource = Engine.GamePack.UnitGraphicsResources[index];
                        _ = unitGraphicsResource.SfxLibraries[3].Play(0, volume: 100, looped: false, delay: random, panning: SamplePanning.Center, callback: null);
                    }
                }
            }
        }

        return true;
    }
}
