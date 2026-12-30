// Translated from CenterViewLoc.pas.
using Aow.Engine.Nodes;
using Aow.Game.Draw;

using Aow.Game.World.Map;

namespace Aow.Game.World;

public class CenterViewLocation(CustomNode? owner) : MapObject(owner)
{
    // CenterViewLoc.pas:46
    public new const int ClassId = 2_233_640;

    // CenterViewLoc.pas:80
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        if (Engine.CombatMap.Status.Contains(HexSpriteMapStatuses.Editting))
        {
            base.Show(pixelXSurface, pixelYSurface, lockedSurface);
        }
    }

    // CenterViewLoc.pas:63
    public override void Activate()
    {
        base.Activate();
        if (!EditMode)
        {
            Engine.CombatMap.CenterViewLocation?.Dispose();

            Engine.CombatMap.CenterViewLocation = this;
        }
    }

    // CenterViewLoc.pas:73
    public override void Deactivate()
    {
        base.Deactivate();
        if (!EditMode && FindEngine()?.CombatMapOrNull is { } combatMap && combatMap.CenterViewLocation == this)
        {
            combatMap.CenterViewLocation = null;
        }
    }

    // CenterViewLoc.pas:55
    public override bool CanSelect(int pixelX, int pixelY) => true;

    // CenterViewLoc.pas:49
    public override MapObjectResourceList GetResourceList(GameEngine engine) => engine.GamePack.CombatResources;

    // CenterViewLoc.pas:52
    public override bool CanPlace(MapContainer mapContainer, int hexX, int hexY, int hexLevel) => true;

    public new class Resource : MapObjectResource
    {
        public Resource(CustomNode? owner) : base(owner) => SetLevel(ForegroundSpriteLevel);

        // CenterViewLoc.pas:91
        public new const int ClassId = 2_233_641;

        // CenterViewLoc.pas:102
        public override int ResourceUserClassId() => CenterViewLocation.ClassId;

        // CenterViewLoc.pas:94
        public override void SetLevel(int level) => base.SetLevel(ForegroundSpriteLevel);

        // CenterViewLoc.pas:99
        public override string ResourceEditName() => "Center View Location";
    }
}
