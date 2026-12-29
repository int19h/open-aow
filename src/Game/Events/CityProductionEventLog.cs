// Translated from City.pas.
using Aow.Engine.Nodes;

using Aow.Game.World.Structures;

namespace Aow.Game.Events;

public partial class CityProductionEventLog(CustomNode? owner, EngineObject holder) : ProductionEventLog(owner, holder: holder)
{

    // City.pas:3195
    public new const int ClassId = 131_834;

    // City.pas:3205
    public override bool Execute(bool isImmediate, ExecuteTrigger trigger, ExecuteDoneEvent? done)
    {
        if (trigger == ExecuteTrigger.User)
        {
            City? city = GetCity();
            if (city is not null && Engine.StrategicMap.SeatedPlayer == city.Player)
            {
                Engine.StrategicMap.CenterViewTo(Location.X, Location.Y, Location.MapLevel);
                Engine.StrategicMap.TriggerExecuteEventLog(this, isImmediate: true, done);
            }
        }

        return false;
    }

    // City.pas:3200
    public City? GetCity() => Engine.StrategicMap.MapContainer.GetField(Location.X, Location.Y, Location.MapLevel).FindNoneTransparentHexSprite<City>();

}
