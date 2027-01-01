using Aow.Engine.Collections;
using Aow.Game.Combat;
using Aow.Game.Draw.Images;
using Aow.Game.Host;
using Aow.Game.Magic.Spells;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Draw;

public sealed partial class BattleEffectSprite
{
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        LockedSurface lockedSurfaceValue = lockedSurface;
        ImageSequence? sequence;
        int index;
        ImageSequence? firstSequence;
        void SelectFrame()
        {
            if (sequence is not null)
            {
                index = sequence.GetUnloopedFrameIndex(Frame);
            }

            firstSequence = sequence;
        }

        void SelectDamageSequence()
        {
            int sequenceIndex = EffectType switch
            {
                BattleEffectType.DamLightning => 40,
                BattleEffectType.DamFire => 41,
                BattleEffectType.DamPoison => 42,
                BattleEffectType.DamMagic => 43,
                BattleEffectType.DamHoly => 44,
                BattleEffectType.DamDeath => 45,
                BattleEffectType.None or BattleEffectType.Arrow or BattleEffectType.Rock or BattleEffectType.Comet or BattleEffectType.Touch or BattleEffectType.Breath or BattleEffectType.CometBall or BattleEffectType.Effect or BattleEffectType.FBExplosion or BattleEffectType.ScreenNESW or BattleEffectType.ScreenNS or BattleEffectType.Ray or BattleEffectType.Chain or BattleEffectType.Swarm or BattleEffectType.ScreenSwarm or BattleEffectType.SFOverlay or BattleEffectType.DamCold or BattleEffectType.SacredWrath or BattleEffectType.SWComet or BattleEffectType.Dispel or BattleEffectType.WallSmoke or BattleEffectType.Blood or BattleEffectType.AltArrow or BattleEffectType.Tremors or BattleEffectType.Geyser or BattleEffectType.GeyserWater or BattleEffectType.HailImpact or BattleEffectType.Cloud or BattleEffectType.CloudPuff or BattleEffectType.HitGround or BattleEffectType.HitWater or BattleEffectType.HighPrayer or BattleEffectType.PrayerGlow or BattleEffectType.Resurrect or BattleEffectType.FrostBeam or BattleEffectType.Frost or BattleEffectType.MindDecay or BattleEffectType.DecayLeg or BattleEffectType.ShockWave or BattleEffectType.DecayComet or BattleEffectType.SacFlame or BattleEffectType.Winds or BattleEffectType.SacFire or BattleEffectType.BreathDam or _ => 46,
            };
            sequence = Engine.GamePack.ImageSequences.ItemOrNull(sequenceIndex);
        }

        // The place on the surface of an image of the sequence that stands at a place on the map.
        PixelPoint PlaceImage(int mapX, int mapY, ImageSequence imageSequence, string procedure)
        {
            int y = TacticalArithmetic.Add(TacticalArithmetic.Subtract(mapY, right: pixelYSurface, procedure: procedure), right: imageSequence.OffsetY, procedure: procedure);
            int x = TacticalArithmetic.Add(TacticalArithmetic.Subtract(mapX, right: pixelXSurface, procedure: procedure), right: imageSequence.OffsetX, procedure: procedure);
            return new(x, y);
        }

        PixelPoint PlaceImageAtPoint(Point3D point, ImageSequence imageSequence, string procedure)
            => PlaceImage(point.X, GetDrawnY(point, procedure: procedure), imageSequence: imageSequence, procedure: procedure);

        void ShowMovingLoop()
        {
            GameEngine gameEngine = Engine;
            while (sequence is not null)
            {
                index = sequence.GetFrameIndex(gameEngine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                if (index != -1 && ImageDraw.Optional(sequence.ImageLibrary, index: index) is { } drawnImage)
                {
                    (int imageX, int imageY) = PlaceImageAtPoint(Path[Frame], imageSequence: sequence, procedure: "Show.ShowMovingLoop");
                    drawnImage.ShowClipped(imageX, imageY, lockedSurface: lockedSurfaceValue);
                }

                sequence = sequence.Next;
            }
        }

        void ShowSecondaryFrame()
        {
            while (sequence is not null)
            {
                index = sequence.GetUnloopedFrameIndex(Variant);
                if (index != -1 && ImageDraw.Optional(sequence.ImageLibrary, index: index) is { } drawnImage)
                {
                    (int imageX, int imageY) = PlaceImageAtPoint(Path[Frame], imageSequence: sequence, procedure: "Show.ShowSecondaryFrame");
                    drawnImage.ShowClipped(imageX, imageY, lockedSurface: lockedSurfaceValue);
                }

                sequence = sequence.Next;
            }
        }

        void ShowTrail()
        {
            if (sequence is not null)
            {
                int lastFrame = TacticalArithmetic.Subtract(sequence.TotalSequenceFrames, right: 1, procedure: "Show.ShowTrail");
                for (int trailFrame = 0; trailFrame <= lastFrame; trailFrame++)
                {
                    // Two frames of the trail share one point of the path. The odd one stands between that point and the next.
                    int pathIndex = TacticalArithmetic.Add(TacticalArithmetic.Add(Frame - TrailPathLookback, right: trailFrame / 2, procedure: "Show.ShowTrail"), right: TrailPathPad, procedure: "Show.ShowTrail");
                    if (pathIndex >= 0 && pathIndex < Path.Count)
                    {
                        index = sequence.GetUnloopedFrameIndex(lastFrame - trailFrame);
                        if (index != -1 && ImageDraw.Optional(sequence.ImageLibrary, index: index) is { } drawnImage)
                        {
                            Point3D point = Path[pathIndex];
                            int mapY = GetDrawnY(point, procedure: "Show.ShowTrail");
                            int mapX = point.X;
                            if (pathIndex != Path.Count - 1 && trailFrame % 2 != 0)
                            {
                                Point3D nextPoint = Path[pathIndex + 1];
                                mapY = TacticalArithmetic.Subtract(TacticalArithmetic.Add(mapY, right: nextPoint.Y, procedure: "Show.ShowTrail"), right: nextPoint.Z, procedure: "Show.ShowTrail") / 2;
                                mapX = TacticalArithmetic.Add(mapX, right: nextPoint.X, procedure: "Show.ShowTrail") / 2;
                            }

                            (int imageX, int imageY) = PlaceImage(mapX, mapY, imageSequence: sequence, procedure: "Show.ShowTrail");
                            drawnImage.ShowClipped(imageX, imageY, lockedSurface: lockedSurfaceValue);
                        }
                    }
                }
            }
        }

        void ShowRay()
        {
            if (sequence is not null)
            {
                for (int i = 0, last = Frame; i <= last; i++)
                {
                    index = sequence.GetUnloopedFrameIndex(0);
                    if (index != -1 && ImageDraw.Optional(sequence.ImageLibrary, index: index) is { } drawnImage)
                    {
                        (int imageX, int imageY) = PlaceImageAtPoint(Path[i], imageSequence: sequence, procedure: "Show.ShowRay");
                        drawnImage.ShowClipped(imageX, imageY, lockedSurface: lockedSurfaceValue);
                    }
                }
            }
        }

        void ShowFrostBeam()
        {
            sequence = Frame switch
            {
                >= 0 and <= (FrostBeamPhaseFrames * 2) - 1 => FindSequence(0),
                _ => FindSequence(1),
            };

            if (sequence is not null)
            {
                for (int i = 0; i <= Frame && i < Path.Count; i++)
                {
                    int alpha;
                    switch (Frame)
                    {
                        case >= 0 and <= (FrostBeamPhaseFrames * 2) - 1:
                            alpha = 25;
                            // { Original uses the object address as the animation phase. }
                            index = sequence.GetUnloopedFrameIndex(FrameFixtureInputs.PhaseModulo(this, divisor: sequence.TotalSequenceFrames));
                            break;
                        // The rising blend stops on the frame before the linger hold. The hold frame uses full alpha.
                        case >= FrostBeamPhaseFrames * 2 and <= (FrostBeamPhaseFrames * 3) - 2:
                            int lastFrozenIndex = Frame - (FrostBeamPhaseFrames * 2);
                            if (i <= lastFrozenIndex)
                            {
                                alpha = (lastFrozenIndex * 75 / (Path.Count - 1)) + 25;
                                index = sequence.GetUnloopedFrameIndex(0);
                            }
                            else
                            {
                                if (i == lastFrozenIndex + 1)
                                {
                                    sequence = FindSequence(0);
                                }

                                alpha = 25;
                                index = sequence!.GetUnloopedFrameIndex(FrameFixtureInputs.PhaseModulo(this, divisor: sequence.TotalSequenceFrames));
                            }

                            break;
                        default:
                            alpha = 100;
                            index = sequence.GetUnloopedFrameIndex(0);
                            break;
                    }

                    // { Stop at the path end in the loop condition. }
                    if (index != -1)
                    {
                        (int imageX, int imageY) = PlaceImageAtPoint(Path[i], imageSequence: sequence, procedure: "Show.ShowFrostBeam");
                        ImageDraw.Required(sequence.ImageLibrary, index: index).ShowBlended(imageX, imageY, lockedSurface: lockedSurfaceValue, table: GraphicsState.IntensityBlendTable.LookupTables[alpha]);
                    }
                }
            }
        }

        void ShowAtStart()
        {
            while (sequence is not null)
            {
                index = sequence.GetUnloopedFrameIndex(Frame);
                if (index != -1 && ImageDraw.Optional(sequence.ImageLibrary, index: index) is { } drawnImage)
                {
                    (int imageX, int imageY) = PlaceImage(Path[0].X, Path[0].Y, imageSequence: sequence, procedure: "Show.ShowAtStart");
                    drawnImage.ShowClipped(imageX, imageY, lockedSurface: lockedSurfaceValue);
                }

                sequence = sequence.Next;
            }
        }

        void ShowAtStartLooped()
        {
            GameEngine gameEngine = Engine;
            while (sequence is not null)
            {
                index = sequence.GetFrameIndex(gameEngine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                if (index != -1 && ImageDraw.Optional(sequence.ImageLibrary, index: index) is { } drawnImage)
                {
                    (int imageX, int imageY) = PlaceImage(Path[0].X, Path[0].Y, imageSequence: sequence, procedure: "Show.ShowAtStartLooped");
                    drawnImage.ShowClipped(imageX, imageY, lockedSurface: lockedSurfaceValue);
                }

                sequence = sequence.Next;
            }
        }

        // The point is in percent of the way that the image takes from one edge of the screen to the other.
        void ShowScreen()
        {
            while (sequence is not null)
            {
                if (index != -1 && ImageDraw.Optional(sequence.ImageLibrary, index: index) is { } drawnImage)
                {
                    int distanceY = TacticalArithmetic.Multiply(drawnImage.Height + lockedSurfaceValue.Height, right: Path[0].Y, procedure: "Show.ShowScreen") / 100;
                    int distanceX = TacticalArithmetic.Multiply(drawnImage.Width + lockedSurfaceValue.Width, right: Path[0].X, procedure: "Show.ShowScreen") / 100;
                    drawnImage.ShowClipped(distanceX - drawnImage.Width, distanceY - drawnImage.Height, lockedSurface: lockedSurfaceValue);
                }

                sequence = sequence.Next;
            }
        }

        // The swarm flies from a place outside the upper right corner of the screen to the unit. The Z of a
        // point is the rest of the way in percent, and its X and Y move the swarm around its line.
        void ShowScreenSwarm()
        {
            int flicker = TacticalArithmetic.Add(Frame % 10 * 2, right: FrameFixtureInputs.Address(this), procedure: "Show.ShowScreenSwarm") % 20;
            int alpha = Math.Max((TacticalArithmetic.Subtract(100, right: Path[Frame].Z, procedure: "Show.ShowScreenSwarm") / 2) - flicker, 0);
            GameEngine gameEngine = Engine;
            while (sequence is not null)
            {
                index = sequence.GetFrameIndex(gameEngine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                if (index != -1 && ImageDraw.Optional(sequence.ImageLibrary, index: index) is { } drawnImage)
                {
                    Point3D unitPoint = Path[0];
                    Point3D swarmPoint = Path[Frame];
                    int unitY = TacticalArithmetic.Subtract(unitPoint.Y, right: pixelYSurface, procedure: "Show.ShowScreenSwarm");
                    int wayY = TacticalArithmetic.Multiply(TacticalArithmetic.Add(unitY, right: 100, procedure: "Show.ShowScreenSwarm"), right: TacticalArithmetic.Subtract(100, right: swarmPoint.Z, procedure: "Show.ShowScreenSwarm"), procedure: "Show.ShowScreenSwarm") / 100;
                    int imageY = TacticalArithmetic.Subtract(TacticalArithmetic.Add(wayY, right: swarmPoint.Y, procedure: "Show.ShowScreenSwarm"), right: 100, procedure: "Show.ShowScreenSwarm");
                    int edgeX = TacticalArithmetic.Add(pixelXSurface, right: lockedSurfaceValue.Width, procedure: "Show.ShowScreenSwarm");
                    int wayX = TacticalArithmetic.Multiply(TacticalArithmetic.Add(TacticalArithmetic.Subtract(edgeX, right: unitPoint.X, procedure: "Show.ShowScreenSwarm"), right: 100, procedure: "Show.ShowScreenSwarm"), right: swarmPoint.Z, procedure: "Show.ShowScreenSwarm") / 100;
                    int unitX = TacticalArithmetic.Subtract(unitPoint.X, right: pixelXSurface, procedure: "Show.ShowScreenSwarm");
                    int imageX = TacticalArithmetic.Add(TacticalArithmetic.Add(wayX, right: unitX, procedure: "Show.ShowScreenSwarm"), right: swarmPoint.X, procedure: "Show.ShowScreenSwarm");
                    drawnImage.ShowBlended(imageX, imageY, lockedSurface: lockedSurfaceValue, table: GraphicsState.IntensityBlendTable.LookupTables[alpha]);
                }

                sequence = sequence.Next;
            }
        }

        // The particle fades on its way and flickers.
        void ShowParticle(bool shadow)
        {
            int playedPercent = TacticalArithmetic.Multiply(Frame, right: 100, procedure: "Show.ShowParticle") / Path.Count;
            int flicker = TacticalArithmetic.Add(Frame % 10 * 2, right: FrameFixtureInputs.Address(this), procedure: "Show.ShowParticle") % 20;
            int alpha = Math.Max(100 - playedPercent - flicker, 0);
            if (shadow)
            {
                alpha += 20;
            }

            alpha = Math.Min(alpha, 100);
            LookupBlendTableCollection100 blendTables = shadow ? GraphicsState.ShadowBlendTable : GraphicsState.IntensityBlendTable;
            while (sequence is not null)
            {
                // { Original uses the object address rather than the current frame. }
                index = sequence.GetUnloopedFrameIndex(FrameFixtureInputs.PhaseModulo(this, divisor: 3));
                if (index != -1 && ImageDraw.Optional(sequence.ImageLibrary, index: index) is { } drawnImage)
                {
                    (int imageX, int imageY) = PlaceImageAtPoint(Path[Frame], imageSequence: sequence, procedure: "Show.ShowParticle");
                    drawnImage.ShowBlended(imageX, imageY, lockedSurface: lockedSurfaceValue, table: blendTables.LookupTables[alpha]);
                }

                sequence = sequence.Next;
            }
        }

        void FinishPath()
        {
            if (Frame >= Path.Count - 1)
            {
                Done = true;
                Frame = -1;
            }
        }

        void FinishSequence()
        {
            if (firstSequence is null || Frame >= TacticalArithmetic.Subtract(firstSequence.TotalSequenceFrames, right: 1, procedure: "Show.FinishSequence"))
            {
                Done = true;
                Frame = -1;
            }
        }

        try
        {
            if (Frame >= 0)
            {
                sequence = null;
                index = 0;
                GameEngine engine = Engine;
                switch (EffectType)
                {
                    case BattleEffectType.Arrow:
                        sequence = FindSequence(Variant);
                        ShowMovingLoop();
                        FinishPath();
                        break;
                    case BattleEffectType.AltArrow:
                        sequence = FindSequence(0);
                        ShowSecondaryFrame();
                        sequence = FindSequence(1);
                        ShowTrail();
                        FinishPath();
                        break;
                    case BattleEffectType.Rock:
                        sequence = FindSequence(0);
                        ShowMovingLoop();
                        FinishPath();
                        break;
                    case BattleEffectType.Breath:
                        sequence = FindSequence(0);
                        ShowTrail();
                        FinishPath();
                        break;
                    case BattleEffectType.CometBall:
                    case BattleEffectType.ScreenNS:
                        sequence = FindSequence(0);
                        ShowMovingLoop();
                        sequence = FindSequence(1);
                        ShowTrail();
                        FinishPath();
                        break;
                    case BattleEffectType.Comet:
                    case BattleEffectType.DecayComet:
                        sequence = FindSequence(0);
                        ShowTrail();
                        FinishPath();
                        break;
                    case BattleEffectType.Touch:
                    case BattleEffectType.Effect:
                        sequence = FindSequence(0);
                        SelectFrame();
                        ShowAtStart();
                        FinishSequence();
                        break;
                    case BattleEffectType.FBExplosion:
                        sequence = FindSequence(1);
                        if (sequence is not null)
                        {
                            SelectFrame();
                            ShowAtStart();
                            FinishSequence();
                        }

                        break;
                    case BattleEffectType.SFOverlay:
                        sequence = FindSequence(2);
                        if (sequence is not null)
                        {
                            index = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                            ShowAtStart();
                            FinishPath();
                        }

                        break;
                    case BattleEffectType.ScreenNESW:
                        sequence = FindSequence(FrameFixtureInputs.PhaseModulo(this, divisor: 3));
                        // The spell of a screen effect has an image sequence for each of the three phases.
                        index = sequence!.GetUnloopedFrameIndex(0);
                        ShowScreen();
                        break;
                    case BattleEffectType.Ray:
                        sequence = FindSequence(0);
                        ShowRay();
                        FinishPath();
                        break;
                    case BattleEffectType.FrostBeam:
                        ShowFrostBeam();
                        break;
                    case BattleEffectType.Chain:
                        sequence = FindSequence(0);
                        ShowRay();
                        if (Frame >= Path.Count - 1 && Path[Frame].Z == 1)
                        {
                            Frame = -1;
                        }

                        break;
                    case BattleEffectType.Swarm:
                        sequence = FindSequence(0);
                        ShowMovingLoop();
                        FinishPath();
                        break;
                    case BattleEffectType.ScreenSwarm:
                        sequence = FindSequence(0);
                        ShowScreenSwarm();
                        FinishPath();
                        break;
                    case BattleEffectType.DamLightning:
                    case BattleEffectType.DamFire:
                    case BattleEffectType.DamPoison:
                    case BattleEffectType.DamMagic:
                    case BattleEffectType.DamHoly:
                    case BattleEffectType.DamDeath:
                    case BattleEffectType.DamCold:
                        SelectDamageSequence();
                        ShowParticle(EffectType == BattleEffectType.DamDeath);
                        FinishPath();
                        break;
                    case BattleEffectType.SacredWrath:
                        if ((byte)Frame is 5 or 6)
                        {
                            sequence = FindSequence(2);
                            while (sequence is not null)
                            {
                                index = sequence.GetUnloopedFrameIndex(0);
                                if (index != -1 && ImageDraw.Optional(sequence.ImageLibrary, index: index) is { } drawnImage)
                                {
                                    for (int column = 0, lastColumn = lockedSurfaceValue.Width / drawnImage.Width; column <= lastColumn; column++)
                                    {
                                        for (int row = 0, lastRow = lockedSurfaceValue.Height / drawnImage.Height; row <= lastRow; row++)
                                        {
                                            drawnImage.ShowClipped(drawnImage.Width * column, drawnImage.Height * row, lockedSurface: lockedSurfaceValue);
                                        }
                                    }
                                }

                                sequence = sequence.Next;
                            }
                        }

                        sequence = FindSequence(1);
                        if (sequence is not null)
                        {
                            SelectFrame();
                            ShowAtStart();
                            FinishSequence();
                        }

                        break;
                    case BattleEffectType.SWComet:
                        // The comet falls on its target.
                        TacticalBattleUnitHexSprite targetSprite = Target!.UnitHexSprite;
                        (int targetPixelX, int targetPixelY) = HexGeometry.HexToPixel(targetSprite.HexX, targetSprite.HexY);
                        int startY = TacticalArithmetic.Add(lockedSurfaceValue.Height / 2, right: pixelYSurface, procedure: "TfxHS.Show");
                        int startX = TacticalArithmetic.Add(lockedSurfaceValue.Width / 2, right: pixelXSurface, procedure: "TfxHS.Show");
                        EffectPaths.MakeArcPathXY(startX.TruncateToInt16(), startY.TruncateToInt16(), targetPixelX.TruncateToInt16(), targetPixelY.TruncateToInt16(), stepSize: 25, height: 50, list: Path);
                        EffectType = BattleEffectType.Comet;
                        sequence = FindSequence(0);
                        ShowTrail();
                        break;
                    case BattleEffectType.WallSmoke:
                        sequence = engine.GamePack.ImageSequences.ItemOrNull(5);
                        SelectFrame();
                        ShowAtStart();
                        FinishSequence();
                        break;
                    case BattleEffectType.HitGround:
                        sequence = engine.GamePack.ImageSequences.ItemOrNull(9);
                        SelectFrame();
                        ShowAtStart();
                        FinishSequence();
                        break;
                    case BattleEffectType.HitWater:
                        sequence = engine.GamePack.ImageSequences.ItemOrNull(10);
                        SelectFrame();
                        ShowAtStart();
                        FinishSequence();
                        break;
                    case BattleEffectType.Blood:
                        sequence = engine.GamePack.ImageSequences.ItemOrNull(Path[0].Z);
                        SelectFrame();
                        ShowAtStart();
                        FinishSequence();
                        break;
                    case BattleEffectType.Geyser:
                        if (Frame < 5)
                        {
                            sequence = FindSequence(1);
                            ShowAtStart();
                        }
                        else
                        {
                            sequence = FindSequence(2);
                            ShowAtStartLooped();
                        }

                        break;
                    case BattleEffectType.HailImpact:
                        sequence = FindSequence(2);
                        SelectFrame();
                        ShowAtStart();
                        FinishSequence();
                        break;
                    case BattleEffectType.PrayerGlow:
                        sequence = FindSequence(1);
                        SelectFrame();
                        ShowAtStart();
                        FinishSequence();
                        break;
                    case BattleEffectType.CloudPuff:
                        sequence = FindSequence(0);
                        SelectFrame();
                        ShowAtStart();
                        FinishSequence();
                        break;
                    case BattleEffectType.GeyserWater:
                        sequence = FindSequence(0);
                        ShowParticle(CombatKind.Resolve(AbilityIndex, spell: SpellId.FromRawOrNull(SpellIndex), engine: Engine).BattleParticleStyle != BattleParticleStyle.Default);
                        FinishPath();
                        break;
                    case BattleEffectType.Frost:
                        sequence = FindSequence(1);
                        ShowParticle(CombatKind.Resolve(AbilityIndex, spell: SpellId.FromRawOrNull(SpellIndex), engine: Engine).BattleParticleStyle == BattleParticleStyle.Death);
                        FinishPath();
                        break;
                    case BattleEffectType.DecayLeg:
                        sequence = FindSequence(0);
                        ShowRay();
                        Cancelled = true;
                        break;
                    case BattleEffectType.SacFire:
                        sequence = FindSequence(0);
                        ShowMovingLoop();
                        FinishPath();
                        break;
                    case BattleEffectType.None:
                    case BattleEffectType.Dispel:
                    case BattleEffectType.Tremors:
                    case BattleEffectType.Cloud:
                    case BattleEffectType.HighPrayer:
                    case BattleEffectType.Resurrect:
                    case BattleEffectType.MindDecay:
                    case BattleEffectType.ShockWave:
                    case BattleEffectType.SacFlame:
                    case BattleEffectType.Winds:
                    case BattleEffectType.BreathDam:
                    default:
                        break;
                }
            }
        }
        catch (Exception error)
        {
            // A checked overflow keeps its warning. The blit that did not run stays skipped (deviations.md section 130).
            if (error is TacticalArithmeticOverflowException)
            {
                HostLog.Warning(RtlHost.Logger, text: error.Message);
            }
            else if (!DrawFault.Record(error, itemKind: nameof(BattleEffectSprite)))
            {
                throw;
            }
        }
    }
}
