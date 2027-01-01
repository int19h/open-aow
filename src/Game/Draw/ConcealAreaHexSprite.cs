// Translated from GlobalSpells.pas.
using Aow.Engine.Nodes;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl.Host;
namespace Aow.Game.Draw;

// X/Y/layer explored hexagons, animation frame
public sealed class ConcealAreaHexSprite(CustomNode? owner) : FixedVisibleHexSprite(owner)
{

    private int _x;
    private int _y;
    private int _layer;
    private readonly List<int> _hexes = [];
    private int _frame;

    // GlobalSpells.pas:227 returns $78000000.
    public override int GetShowPriority() => MapObject.SpellAreaSpriteLevel << MapObject.ShowPriorityLevelShift;

    // GlobalSpells.pas:244
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        GameEngine engine = Engine;
        StrategicMap strategicMap = engine.StrategicMap;
        if (strategicMap.ViewMapLevel == _layer)
        {
            _frame += 1;
            int pixelX = default;
            int pixelY = default;
            // The original assigns the center only at high detail, and the particle loop reads it anyway.
            bool highDetail = engine.AnimationDetail == 2;
            if (highDetail || !GateSwitches.EmulateOriginalBugs)
            {
                (pixelX, pixelY) = HexGeometry.HexToPixel(_x, _y);
                pixelX = pixelX - pixelXSurface - HexGeometry.PixelOrigin;
                pixelY -= pixelYSurface;
            }

            if (highDetail)
            {
                int intensity = 60 - Math.Abs((_frame * 3) - 60);
                for (int i = _hexes.Count - 1; i >= 0; i--)
                {
                    (int imageX, int imageY) = HexGeometry.HexNumberToPixel(_hexes[i]);
                    imageX += pixelX;
                    imageY += pixelY;
                    ImageDraw.Required(engine.GamePack.GeneralImages, index: 5).ShowBlended(imageX, imageY, lockedSurface, table: GraphicsState.AlphaBlendTable.LookupTables[intensity]);
                }
            }

            // { Original bug: Xhp/Yhp are uninitialized outside high detail. }
            PresentationRandom.Seed = engine.StrategicMap.InitialRandomSeed;
            for (int i = 0; i <= 200; i++)
            {
                int radius = PresentationRandom.Draw(448);
                int direction = PresentationRandom.Draw(EffectPaths.FullCircleDegrees);
                int delay = PresentationRandom.Draw(20);
                if (_frame - delay >= 0)
                {
                    (int x, int y) = AbilityRules.PolarToCartesian(direction, radius);
                    _ = engine.GamePack.SpellControl[SpellId.Watcher].CastImages.Show(0, pixelX + x, pixelY + y, frame: _frame - delay, lockedSurface);
                }
            }

            if (_frame == 40)
            {
                StopAnimation();
            }
        }
    }

    // GlobalSpells.pas:214
    public void StartAnimation(int x, int y, int layer, int radius)
    {
        _x = x;
        _y = y;
        _layer = layer;
        _frame = 0;
        GameEngine engine = Engine;
        _ = engine.GamePack.SpellControl[SpellId.ConcealArea].CastSounds.Play(0);
        StrategicMap strategicMap = engine.StrategicMap;
        _ = strategicMap.DynamicFixedVisibleHexSprite.AddChild(this);
        HexNumberWalkData walk = new(_x, _y, radius: 0);
        MapLevel level = strategicMap.MapContainer.MapLevels[_layer];
        while (walk.Radius <= radius)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                if (level.GetField(walk.X, walk.Y).GetExplored(strategicMap.SeatedPlayer))
                {
                    _hexes.Add(walk.HexNumber);
                }
            }

            walk.Advance();
        }
    }

    // GlobalSpells.pas:237
    public void StopAnimation()
    {
        // The map can be gone before the animation stops.
        if (FindEngine()?.StrategicMapOrNull is { } strategicMap)
        {
            _ = strategicMap.DynamicFixedVisibleHexSprite.RemoveChild(this);
            _ = strategicMap.DynamicVisibleHexSprite.RemoveChild(this);
        }

        Dispose();
    }
}
