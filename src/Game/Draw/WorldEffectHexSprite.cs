// Translated from AoWE.pas.
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Draw.Images;
using Aow.Game.Host;
using Aow.Game.Magic.Spells;
using Aow.Game.World;
using Aow.Rtl;
using static Aow.Rtl.DelphiRounding;
using static Aow.Rtl.RtlHost;

namespace Aow.Game.Draw;

// { Interface declaration run owned by P2. }
// FFinished, Frame, FX, FY, Layer, Path, EffectType
public sealed class WorldEffectHexSprite(CustomNode? owner) : FixedVisibleHexSprite(owner)
{

    public bool Done { get; private set; }
    public int Frame { get; set; } = -1;
    public int X { get; set; }
    public int Y { get; set; }
    public int Layer { get; set; }

    public Point3DList Path { get; } = new Point3DList();

    public WorldEffectType EffectType { get; set; }

    // The global spells stop on these frames and the sprite marks itself done. Army.PAS NewFrame.
    private const int HatredEndFrame = 90;
    private const int TranquilityEndFrame = 90;
    private const int CrusadeEndFrame = 75;
    private const int WaterMasteryEndFrame = 200;
    private const int EarthMasterySpawnLastFrame = 49;
    private const int EarthMasteryEndFrame = 200;
    private const int SpellWardRingLastFrame = 14;
    private const int SpellWardBeamFirstFrame = SpellWardRingLastFrame + 1;
    private const int SpellWardBeamLastFrame = 44;
    private const int SpellWardEndFrame = 120;

    // Show steps the shimmer by this many frames. Both particle draws use it.
    private const int ShimmerPhase = 3;

    // Army.PAS:5355. $6C000000 is the foreground band above the pixel fields.
    public override int GetShowPriority() => MapObject.ForegroundSpriteLevel << MapObject.ShowPriorityLevelShift;

    // Army.PAS:5524
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        LockedSurface lockedSurfaceValue = lockedSurface;
        ImageSequence? sequence;

        // The particle fades on its way and shimmers. The blend tables have an index for each percent.
        int GetBrightness(bool shadow)
        {
            int brightness = Math.Max(100 - (Frame * 100 / Path.Count) - FrameFixtureInputs.ShimmerOffset(this, Frame), 0);
            return Math.Min(shadow ? brightness + 20 : brightness, 100);
        }

        void ShowParticle(int originX, int originY, LookupBlendTableCollection100 blendTables, int brightness)
        {
            while (sequence is not null)
            {
                // { Original uses the instance address as the animation phase. }
                int index = sequence.GetUnloopedFrameIndex(FrameFixtureInputs.PhaseModulo(this, divisor: ShimmerPhase));
                if (index != -1 && ImageDraw.Optional(sequence.ImageLibrary, index: index) is { } drawnImage)
                {
                    Point3D point = Path[Frame];
                    drawnImage.ShowBlended(originX + point.X + sequence.OffsetX, originY + point.Y - point.Z + sequence.OffsetY, lockedSurface: lockedSurfaceValue, table: blendTables.LookupTables[brightness]);
                }

                sequence = sequence.Next;
            }
        }

        // X and Y are in percent of the screen.
        void ShowGlobal(bool shadow, bool inverse)
        {
            int brightness = GetBrightness(shadow);
            ShowParticle(lockedSurfaceValue.Width * X / 100, lockedSurfaceValue.Height * Y / 100, blendTables: shadow ? GraphicsState.ShadowBlendTable : GraphicsState.IntensityBlendTable, brightness: inverse ? 100 - brightness : brightness);
        }

        // The path is in pixels of the map.
        void ShowLocal() => ShowParticle(-pixelXSurface, -pixelYSurface, blendTables: GraphicsState.IntensityBlendTable, brightness: GetBrightness(false));

        try
        {
            if (Frame >= 0)
            {
                GameEngine engine = Engine;
                switch (EffectType)
                {
                    case WorldEffectType.EMParticle:
                        sequence = engine.GamePack.SpellControl[SpellId.EarthMastery].CastImages.ItemOrNull(0);
                        ShowGlobal(false, inverse: false);
                        break;
                    case WorldEffectType.WMParticle:
                        sequence = engine.GamePack.SpellControl[SpellId.WaterMastery].CastImages.ItemOrNull(0);
                        ShowGlobal(false, inverse: false);
                        break;
                    case WorldEffectType.WMLParticle:
                        if (engine.StrategicMap.ViewMapLevel == Layer)
                        {
                            sequence = engine.GamePack.SpellControl[SpellId.Crusade].CastImages.ItemOrNull(1);
                            ShowLocal();
                        }

                        break;
                    case WorldEffectType.HatredParticle:
                        sequence = engine.GamePack.SpellControl[SpellId.Hatred].CastImages.ItemOrNull(0);
                        ShowGlobal(true, inverse: false);
                        break;
                    case WorldEffectType.TranqParticle:
                        sequence = engine.GamePack.SpellControl[SpellId.Harmony].CastImages.ItemOrNull(0);
                        ShowGlobal(false, inverse: false);
                        break;
                    case WorldEffectType.SWParticle:
                        sequence = engine.GamePack.SpellControl[SpellId.SpellWard].CastImages.ItemOrNull(1);
                        ShowGlobal(false, inverse: true);
                        break;
                    case WorldEffectType.SWBeamParticle:
                        sequence = engine.GamePack.SpellControl[SpellId.SpellWard].CastImages.ItemOrNull(1);
                        ShowGlobal(false, inverse: false);
                        break;
                    case WorldEffectType.Hatred:
                    case WorldEffectType.Crusade:
                    case WorldEffectType.WaterMastery:
                    case WorldEffectType.SpellWard:
                    case WorldEffectType.EarthMastery:
                    case WorldEffectType.Tranquility:
                    default:
                        break;
                }
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(WorldEffectHexSprite)))
            {
                throw;
            }
        }
    }

    // Army.PAS:5340
    public override void Activate()
    {
        base.Activate();
        Engine.StrategicMap.FrameStarted += NewFrame;
        Frame = -1;
    }

    // Army.PAS:5347
    public override void Deactivate()
    {
        // The map can be gone before the effect goes. Then nothing calls the effect any more.
        FindEngine()?.StrategicMapOrNull?.FrameStarted -= NewFrame;
        base.Deactivate();
    }

    // Army.PAS:5358
    public void NewFrame(object? sender, EventArgs e)
    {
        try
        {
            Frame += 1;
            GameEngine engine = Engine;
            switch (EffectType)
            {
                case WorldEffectType.Hatred:
                    switch (Frame)
                    {
                        case >= 0 and <= HatredEndFrame - 1:
                            if (Frame % 3 == 0)
                            {
                                SpawnGlobalRing(WorldEffectType.HatredParticle);
                            }

                            break;
                        case HatredEndFrame:
                            Frame = -1;
                            break;
                        default:
                            break;
                    }

                    break;
                case WorldEffectType.Tranquility:
                    switch (Frame)
                    {
                        case >= 0 and <= TranquilityEndFrame - 1:
                            if (Frame % 3 == 0)
                            {
                                SpawnGlobalRing(WorldEffectType.TranqParticle);
                            }

                            break;
                        case TranquilityEndFrame:
                            Frame = -1;
                            break;
                        default:
                            break;
                    }

                    break;
                case WorldEffectType.Crusade:
                    switch (Frame)
                    {
                        case >= 0 and <= CrusadeEndFrame - 1:
                            if (Frame % 3 == 0)
                            {
                                SpawnCrusadeRing();
                            }

                            break;
                        case CrusadeEndFrame:
                            Frame = -1;
                            break;
                        default:
                            break;
                    }

                    break;
                case WorldEffectType.WaterMastery:
                    switch (Frame)
                    {
                        case >= 0 and <= WaterMasteryEndFrame - 1:
                            if (Frame % 5 == 0)
                            {
                                _ = engine.GamePack.SpellControl[SpellId.WaterMastery].CastSounds.Play(1);
                                SpawnGlobalBurst(WorldEffectType.WMParticle, startY: 0);
                            }

                            SpawnWaterFountain(false);
                            SpawnWaterFountain(true);
                            break;
                        case WaterMasteryEndFrame:
                            Frame = -1;
                            break;
                        default:
                            break;
                    }

                    break;
                case WorldEffectType.SpellWard:
                    switch (Frame)
                    {
                        case >= 0 and <= SpellWardRingLastFrame:
                            SpawnSpellWardRing();
                            break;
                        case >= SpellWardBeamFirstFrame and <= SpellWardBeamLastFrame:
                            if (Frame % 5 == 0)
                            {
                                SpawnGlobalBurst(WorldEffectType.SWBeamParticle, startY: -150);
                            }

                            break;
                        case SpellWardEndFrame:
                            Frame = -1;
                            break;
                        default:
                            break;
                    }

                    break;
                case WorldEffectType.EarthMastery:
                    switch (Frame)
                    {
                        case >= 0 and <= EarthMasterySpawnLastFrame:
                            SpawnEarthRing();
                            break;
                        case EarthMasteryEndFrame:
                            Frame = -1;
                            break;
                        default:
                            break;
                    }

                    break;
                case WorldEffectType.WMParticle:
                case WorldEffectType.WMLParticle:
                case WorldEffectType.HatredParticle:
                case WorldEffectType.SWParticle:
                case WorldEffectType.SWBeamParticle:
                case WorldEffectType.EMParticle:
                case WorldEffectType.TranqParticle:
                    if (Frame >= Path.Count - 1)
                    {
                        Frame = Path.Count - 1;
                        Done = true;
                    }

                    break;
                default:
                    break;
            }

            if (Frame == -1)
            {
                Done = true;
            }
        }
        catch (Exception error)
        {
            // The dialog text is "Error during NewFrame" and the caption names the effect (deviations.md section 130).
            string caption = $"Error - WorldfxHS {((int)EffectType).ToString(CultureInfo.InvariantCulture)}";
            HostLog.CaughtFailureAtSite(Logger, error: error, text: caption);
            _ = MessageBox(0, text: "Error during NewFrame", caption: caption, flags: 0);
        }
    }

    // A particle that starts in the middle of the screen.
    private WorldEffectHexSprite SpawnCenterParticle(WorldEffectType particleType)
    {
        WorldEffectHexSprite particle = Engine.StrategicMap.AddEffect(particleType);
        particle.X = 50;
        particle.Y = 50;
        return particle;
    }

    // The lines turn with the frame. The reach to the side changes its sign for each line. The angle of Y
    // goes half as far around the circle as the angle of X.
    private void SpawnGlobalRing(WorldEffectType particleType)
    {
        int reachX = 200;
        for (int line = 0; line <= 29; line++)
        {
            WorldEffectHexSprite particle = SpawnCenterParticle(particleType);
            reachX = -reachX;
            double radiansY = ((line * 6) + (Frame * 4)) * Math.PI / 180;
            int lengthY = PresentationRandom.Draw(10) + 200;
            double radiansX = (PresentationRandom.Draw(12) + (line * 12) + (Frame * 4)) * Math.PI / 180;
            int lengthX = PresentationRandom.Draw(10) + reachX;
            EffectPaths.MakeLinePath(0, 0, Round(Math.Cos(radiansX) * lengthX), Round(Math.Sin(radiansY) * lengthY) / 2, steps: 75, list: particle.Path);
        }
    }

    private void SpawnCrusadeRing()
    {
        int reachX = 150;
        for (int line = 0; line <= 59; line++)
        {
            WorldEffectHexSprite particle = Engine.StrategicMap.AddEffect(WorldEffectType.WMLParticle);
            particle.Layer = Layer;
            reachX = -reachX;
            double radians = ((line * 6) + (Frame * 4)) * Math.PI / 180;
            int lengthY = PresentationRandom.Draw(10) + 150;
            int lengthX = PresentationRandom.Draw(10) + reachX;
            EffectPaths.MakeLinePath(X, Y, X + Round(Math.Cos(radians) * lengthX), Y + (Round(Math.Sin(radians) * lengthY) / 2), steps: 50, list: particle.Path);
        }
    }

    private void SpawnGlobalBurst(WorldEffectType particleType, int startY)
    {
        for (int drop = 0, last = PresentationRandom.Draw(10) + 100; drop <= last; drop++)
        {
            WorldEffectHexSprite particle = SpawnCenterParticle(particleType);
            float speed = (float)((PresentationRandom.Draw(50) + 50) * 0.1);
            float verticalSpeed = (float)((PresentationRandom.Draw(5) + 5) * 0.1);
            EffectPaths.MakeArcPath(0, startY, angle: PresentationRandom.Draw(EffectPaths.FullCircleDegrees), z: 0, speed: speed, verticalSpeed: verticalSpeed, gravity: 0.1f, list: particle.Path);
        }
    }

    // Two fountains go around the middle of the screen in a spiral, one opposite the other.
    private void SpawnWaterFountain(bool opposite)
    {
        double radians = Frame * EffectPaths.FullCircleDegrees * 0.005 * Math.PI / 180;
        int fountainX = 50 + (Round(Math.Cos(radians) * Frame) / 4);
        int fountainY = 50 + (Round(Math.Sin(radians) * Frame) / 8);
        int angleCount = PresentationRandom.Draw(3) + 7;
        for (int drop = 1; drop < angleCount; drop++)
        {
            WorldEffectHexSprite particle = Engine.StrategicMap.AddEffect(WorldEffectType.WMParticle);
            particle.X = opposite ? 100 - fountainX : fountainX;
            particle.Y = opposite ? 100 - fountainY : fountainY;
            float speed = (float)((PresentationRandom.Draw(10) + 30) * 0.1);
            float verticalSpeed = (float)((PresentationRandom.Draw(50) + (Frame / 2)) * 0.1);
            EffectPaths.MakeArcPath(0, 0, angle: drop * EffectPaths.FullCircleDegrees / angleCount, z: 0, speed: speed, verticalSpeed: verticalSpeed, gravity: 0.5f, list: particle.Path);
        }
    }

    // The particles go from the ring to the place where the beam stands. The arc goes down and not up.
    private void SpawnSpellWardRing()
    {
        int reachX = 200;
        for (int spoke = 0; spoke <= 29; spoke++)
        {
            WorldEffectHexSprite particle = SpawnCenterParticle(WorldEffectType.SWParticle);
            reachX = -reachX;
            double radians = ((spoke * 12) + (Frame * 5)) * Math.PI / 180;
            int lengthY = PresentationRandom.Draw(10) + 200;
            int lengthX = PresentationRandom.Draw(10) + reachX;
            EffectPaths.MakeArcPathXY(Round(Math.Cos(radians) * lengthX).TruncateToInt16(), (Round(Math.Sin(radians) * lengthY) / 2).TruncateToInt16(), 0, -150, stepSize: 10, height: 100, list: particle.Path);
            for (int i = 0; i < particle.Path.Count; i++)
            {
                particle.Path[i].Z = -particle.Path[i].Z;
            }
        }
    }

    // The ring gets wider in each frame, and its particles go up from it.
    private void SpawnEarthRing()
    {
        for (int spoke = 0; spoke <= 29; spoke++)
        {
            WorldEffectHexSprite particle = Engine.StrategicMap.AddEffect(WorldEffectType.EMParticle);
            double radians = ((spoke * 12) + PresentationRandom.Draw(12)) * Math.PI / 180;
            particle.X = Round(Math.Cos(radians) * Frame) + 50;
            particle.Y = (Round(Math.Sin(radians) * Frame) / 2) + 50;
            EffectPaths.MakeLinePath(0, 0, 0, (Frame * 3) - 200, steps: 30, list: particle.Path);
        }
    }
}
