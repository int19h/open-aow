// Translated from PrdPlace.pas.
using Aow.Engine.Nodes;
using Aow.Game.World.Structures;

namespace Aow.Game.Events;

public partial class ProductionPlaceEventLog(CustomNode? owner, EngineObject holder) : ProductionEventLog(owner, holder: holder)
{

    // PrdPlace.pas:736
    public new const int ClassId = 131_835;

    // PrdPlace.pas:744
    public override bool Execute(bool isImmediate, ExecuteTrigger trigger, ExecuteDoneEvent? done)
    {
        if (trigger == ExecuteTrigger.User)
        {
            ProductionPlace? place = GetProductionPlace();
            if (place is not null && Engine.StrategicMap.SeatedPlayer == place.Player)
            {
                Engine.StrategicMap.CenterViewTo(Location.X, Location.Y, Location.MapLevel);
                Engine.StrategicMap.TriggerExecuteEventLog(this, isImmediate: true, done);
            }
        }

        return false;
    }

    // PrdPlace.pas:739
    public ProductionPlace? GetProductionPlace() => Engine.StrategicMap.MapContainer.GetField(Location.X, Location.Y, Location.MapLevel).FindNoneTransparentHexSprite<ProductionPlace>();

}
