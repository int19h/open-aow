// Translated from FlagEvents.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.World;

public class FlagEventResource : MapObjectResource
{
    public FlagEventResource(CustomNode? owner) : base(owner) => Level = MapObject.ForegroundSpriteLevel;

    // FlagEvents.pas:175
    public override void SetLevel(int level) => base.SetLevel(MapObject.ForegroundSpriteLevel);
}
