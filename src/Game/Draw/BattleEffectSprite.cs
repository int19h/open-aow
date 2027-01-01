// Translated from AoWTC.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Combat.Actions;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Rtl;
using Aow.Rtl.Host;
using static Aow.Rtl.DelphiRounding;

namespace Aow.Game.Draw;

// Done. Cancelled. Frame. AbilityIndex. SpellIndex. Path. Variant. TargetX. TargetY.
// Target. EffectType
public sealed partial class BattleEffectSprite(CustomNode? owner) : FixedVisibleHexSprite(owner)
{

    // AoWTC.pas:5227
    public new const int ClassId = 2_228_486;

    public bool Done { get; set; }
    public bool Cancelled { get; set; }
    public int Frame { get; private set; } = -1;
    public AbilityId AbilityIndex { get; set; }
    public int SpellIndex { get; set; }

    public Point3DList Path { get; internal set; } = new Point3DList();

    public int Variant { get; set; }

    public int TargetX { get; internal set; }
    public int TargetY { get; internal set; }

    // Every effect that names a target names a tactical battle unit or nothing.
    public TacticalBattleUnit? Target { get; set; }
    public CombatAction? CombatAction { get; set; }
    public BattleEffectType EffectType { get; set; }

    // A full turn in the degree math these effects use for arcs and swarms.
    private const int FullCircleDegrees = 360;

    // Shock wave grows and falls in bands of this many frames. The burst plays the second sound.
    // The last frame stops the shake. AoWTC.pas TfxHS.NewFrame.
    private const int ShockWavePhaseFrames = 30;
    private const int ShockWaveBurstFrame = 150;
    private const int ShockWaveStopFrame = 230;

    // The burst reaches this far from its middle. AoWTC.pas TfxHS.NewFrame.
    private const int ShockWaveReach = 200;

    // The shock swarm stands on this many spokes. AoWTC.pas lines 5529, 5539, 5549 and 5559 write (I mod 6) * 60.
    // A hex has six neighbours as well, and that count is HexGeometry.NeighborCount.
    private const int ShockWaveSpokeCount = 6;

    // The beam travels for this many frames, sprays on impact, then lingers for the same length.
    // AoWTC.pas fxFrostBeam in NewFrame and ShowFrostBeam.
    private const int FrostBeamPhaseFrames = 1_000;
    private const int FrostBeamImpactFrameCount = 30;

    // A ray walks its path this many frames each tick, then the strike sound plays. AoWTC.pas fxRay.
    private const int RayFrameStep = 12;

    // The wind carries a unit after this many frames and stops at the last frame. AoWTC.pas fxWinds.
    private const int WindsCarryDelay = 20;
    private const int WindsLastFrame = 1_999;

    // Sacred flame spreads, then the rain centers the view, then the effect ends. AoWTC.pas fxSacFlame.
    private const int SacFlameSpreadLastFrame = 99;
    private const int SacFlameRainFirstFrame = 125;
    private const int SacFlameEndFrame = 200;

    // Mind decay swarms, then comets strike, then the effect ends. AoWTC.pas fxMindDecay.
    private const int MindDecayCometFirstFrame = 50;

    // The comet phase draws the swarm from index 0 through this index. AoWTC.pas line 5771.
    // The comet starts at frame 50 as well, and that start is MindDecayCometFirstFrame.
    private const int MindDecaySwarmLastIndex = 50;
    private const int MindDecayStrikeStopFrame = 85;
    private const int MindDecayCometLastFrame = 149;
    private const int MindDecayEndFrame = 200;

    // The chain bolt plays its sound and reveals the hex at this path marker. AoWTC.pas line 5853.
    // The walker stores one less than the mark it read, so the countdown starts at this marker plus one and the first stored value is the marker.
    // The case accepts a mark up through that same start. AoWTC.pas lines 5833 and 5837.
    private const int ChainStrikeMarker = 15;

    // Tremors shake until this frame, then the view returns. AoWTC.pas fxTremors.
    private const int TremorsEndFrame = 120;

    // The cloud grows until it is full, holds, shrinks, then ends. AoWTC.pas fxCloud.
    private const int CloudFullSize = 150;
    private const int CloudShrinkFirstFrame = 200;
    private const int CloudEndFrame = 250;

    // High prayer ends by laying the glow. Resurrect ends on its own frame. AoWTC.pas.
    private const int HighPrayerEndFrame = 100;
    private const int ResurrectEndFrame = 100;

    // The trail reads the path at the frame minus this lookback, plus half the sequence step, plus the pad.
    // The in-between picture averages that point with the next one. AoWTC.pas ShowTrail.
    private const int TrailPathLookback = 9;
    private const int TrailPathPad = 5;

    // The geyser lifts, settles, then releases the unit and plays the second sound. AoWTC.pas fxGeyser.
    private const int GeyserLiftLastFrame = 99;
    private const int GeyserSettleFirstFrame = 125;
    private const int GeyserEndFrame = 150;
    private const int GeyserSoundPeriod = 30;

    // The particles of the effects that throw them. AoWTC.pas TfxHS.NewFrame.
    private static readonly ParticleThrow s_frostBeamSpray = new(LeastSpeed: 20, SpeedSpread: 50, LeastRise: 0, RiseSpread: 10, Gravity: 0.5f, StartHeight: 100);
    private static readonly ParticleThrow s_frostBeamSplash = new(LeastSpeed: 20, SpeedSpread: 20, LeastRise: 20, RiseSpread: 50, Gravity: 0.5f);
    private static readonly ParticleThrow s_frostBeamShatter = new(LeastSpeed: 25, SpeedSpread: 25, LeastRise: 40, RiseSpread: 50, Gravity: 0.5f);
    private static readonly ParticleThrow s_burst = new(LeastSpeed: 50, SpeedSpread: 50, LeastRise: 5, RiseSpread: 5, Gravity: 0.1f);
    private static readonly ParticleThrow s_flameRain = new(LeastSpeed: 25, SpeedSpread: 50, LeastRise: 100, RiseSpread: 50, Gravity: 0.5f);

    // AoWTC.pas:5184. $6C000000 is the foreground band above the pixel fields.
    public override int GetShowPriority() => MapObject.ForegroundSpriteLevel << MapObject.ShowPriorityLevelShift;

    // AoWTC.pas:5232
    public override void Activate()
    {
        base.Activate();
        Engine.CombatMap.FrameStarted += NewFrame;
        Frame = -1;
    }

    // AoWTC.pas:5208
    public override void Deactivate()
    {
        // The battle can be over before the effect goes. Then nothing calls the effect any more.
        FindEngine()?.CombatMapOrNull?.FrameStarted -= NewFrame;
        base.Deactivate();
    }

    // AoWTC.pas:5244
    public void NewFrame(object? sender, EventArgs e)
    {
        try
        {
            if (Cancelled)
            {
                Frame = -1;
            }
            else
            {
                AdvanceFrame(1);
                GameEngine engine = Engine;
                switch (EffectType)
                {
                    case BattleEffectType.Arrow:
                    case BattleEffectType.Rock:
                    case BattleEffectType.Comet:
                    case BattleEffectType.Breath:
                    case BattleEffectType.CometBall:
                    case BattleEffectType.Swarm:
                        if (CombatKind.Resolve(AbilityIndex, spell: SpellId.FromRawOrNull(SpellIndex), engine: engine).RangedFrameStep > 1)
                        {
                            AdvanceFrame(1);
                        }

                        if (Frame == 0 && engine.CombatMap.PlaySounds && AbilityIndex == AbilityId.SpellCasting && CombatKind.Resolve(AbilityIndex, spell: SpellId.FromRawOrNull(SpellIndex), engine: engine).PlayEffectStartSound)
                        {
                            _ = engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds.Play(0);
                        }

                        if (Frame >= Path.Count - 1)
                        {
                            if (engine.CombatMap.PlaySounds)
                            {
                                _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                            }

                            StopAt(Path.Count - 1);
                            if (Target is null)
                            {
                                MakeImpact();
                            }

                            RevealPathPoint(2);
                        }

                        break;
                    case BattleEffectType.DecayComet:
                        if (Frame == 0 && engine.CombatMap.PlaySounds && AbilityIndex == AbilityId.SpellCasting)
                        {
                            _ = engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds.Play(0);
                        }

                        if (Frame >= Path.Count - 1)
                        {
                            if (engine.CombatMap.PlaySounds)
                            {
                                _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                            }

                            StopAt(Path.Count - 1);
                        }

                        break;
                    case BattleEffectType.AltArrow:
                        if (Frame == 0 && engine.CombatMap.PlaySounds && AbilityIndex == AbilityId.SpellCasting)
                        {
                            _ = engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds.Play(0);
                        }

                        AdvanceFrame(3);
                        if (Frame >= Path.Count - 1)
                        {
                            if (engine.CombatMap.PlaySounds)
                            {
                                _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                            }

                            StopAt(Path.Count - 1);
                            if (Target is null)
                            {
                                MakeImpact();
                            }

                            RevealPathPoint(2);
                        }

                        break;
                    case BattleEffectType.ScreenNS:
                        AdvanceFrame(1);
                        if (Frame >= Path.Count - 1)
                        {
                            if (engine.CombatMap.PlaySounds)
                            {
                                _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                            }

                            StopAt(Path.Count - 1);
                            BattleEffectSprite impact = SpawnEffect(BattleEffectType.HailImpact);
                            Point3D hitPoint = Path[Frame];
                            impact.Path.Add(new Point3D { X = hitPoint.X, Y = hitPoint.Y });
                        }

                        break;
                    case BattleEffectType.HailImpact:
                        StopOnLastFrameOf(FindSequence(2));
                        break;
                    case BattleEffectType.PrayerGlow:
                        StopOnLastFrameOf(FindSequence(1));
                        break;
                    case BattleEffectType.SFOverlay:
                        if (Frame >= Path.Count - 1)
                        {
                            StopAt(Path.Count - 1);
                        }

                        break;
                    case BattleEffectType.ScreenSwarm:
                        if (Frame == 0)
                        {
                            Frame = 1;
                        }

                        if (Frame >= Path.Count - 1)
                        {
                            if (engine.CombatMap.PlaySounds)
                            {
                                _ = (Target is not null && AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                            }

                            StopAt(Path.Count - 1);
                        }

                        break;
                    case BattleEffectType.Ray:
                        AdvanceFrame(RayFrameStep);
                        if (Frame >= Path.Count - 1)
                        {
                            if (engine.CombatMap.PlaySounds)
                            {
                                _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                            }

                            StopAt(Path.Count - 1);
                        }

                        break;
                    case BattleEffectType.FrostBeam:
                        switch (Frame)
                        {
                            case >= 0 and <= FrostBeamPhaseFrames - 1:
                                AdvanceFrame(1);
                                if (Frame >= Path.Count - 1)
                                {
                                    Frame = FrostBeamPhaseFrames - 1;
                                }

                                SpawnFrostBeamWater();
                                break;
                            case >= FrostBeamPhaseFrames and <= FrostBeamPhaseFrames + FrostBeamImpactFrameCount - 1:
                                SpawnFrostBeamWater();
                                SpawnFrostBeamSplash();
                                break;
                            case FrostBeamPhaseFrames + FrostBeamImpactFrameCount:
                                Frame = (FrostBeamPhaseFrames * 2) - 1;
                                break;
                            case >= FrostBeamPhaseFrames * 2 and <= (FrostBeamPhaseFrames * 3) - 1:
                                AdvanceFrame(1);
                                if (Frame >= Path.Count - 1 + (FrostBeamPhaseFrames * 2))
                                {
                                    Frame = (FrostBeamPhaseFrames * 3) - 1;
                                }

                                SpawnFrostBeamSplash();
                                break;
                            case FrostBeamPhaseFrames * 3:
                                if (engine.CombatMap.PlaySounds)
                                {
                                    _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                                }

                                for (int i = 0, last = Path.Count - 1; i <= last; i++)
                                {
                                    SpawnParticle(BattleEffectType.Frost, particleThrow: s_frostBeamShatter, source: Path[i]);
                                }

                                SpawnBurst(leastCount: 101, source: Path.Last);
                                Done = true;
                                Target = null;
                                break;
                            default:
                                break;
                        }

                        break;
                    case BattleEffectType.ShockWave:
                        switch (Frame)
                        {
                            case >= 0 and <= ShockWavePhaseFrames - 1:
                                if (Frame == 0 && engine.CombatMap.PlaySounds)
                                {
                                    _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(0);
                                }

                                SpawnShockWaveSwarm(Frame / 4);
                                break;
                            case >= ShockWavePhaseFrames and <= (ShockWavePhaseFrames * 2) - 1:
                                SpawnShockWaveSwarm(((ShockWavePhaseFrames * 2) - Frame) / 4);
                                break;
                            case >= ShockWavePhaseFrames * 2 and <= (ShockWavePhaseFrames * 3) - 1:
                                SpawnShockWaveSwarm((Frame - (ShockWavePhaseFrames * 2)) / 2);
                                break;
                            case >= ShockWavePhaseFrames * 3 and <= (ShockWavePhaseFrames * 4) - 1:
                                SpawnShockWaveSwarm(((ShockWavePhaseFrames * 4) - Frame) / 2);
                                break;
                            case ShockWaveBurstFrame:
                                if (engine.CombatMap.PlaySounds)
                                {
                                    _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                                }

                                SpawnShockWaveBurst();
                                break;
                            case >= 151 and <= 169:
                            case >= 210 and <= 229:
                                VisitShockedUnits(static (sprite, visit) => sprite.Shake(1, visit: visit));
                                break;
                            case >= 170 and <= 184:
                            case >= 195 and <= 209:
                                VisitShockedUnits(static (sprite, visit) => sprite.Shake(2, visit: visit));
                                break;
                            case >= 185 and <= 194:
                                VisitShockedUnits(static (sprite, visit) => sprite.Shake(3, visit: visit));
                                break;
                            case ShockWaveStopFrame:
                                VisitShockedUnits(static (sprite, visit) => sprite.StopShaking(visit));
                                Frame = -1;
                                break;
                            default:
                                break;
                        }

                        break;
                    case BattleEffectType.Winds:
                        switch (Frame)
                        {
                            case >= 0 and <= WindsLastFrame:
                                if (Frame >= Path.Count + WindsCarryDelay)
                                {
                                    if (Target is not null && Target.IsEnabled)
                                    {
                                        if (engine.CombatMap.PlaySounds)
                                        {
                                            _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                                        }

                                        Point3D landingPoint = Path.Last;
                                        (int hexX, int hexY) = HexGeometry.PixelToHex(landingPoint.X, vertical: landingPoint.Y);
                                        MapField mapField = engine.CombatMap.MapContainer.MapLevels[0].Field[hexX, hexY];
                                        _ = Target.UnitHexSprite.MoveTo(mapField, moveCost: 0);
                                        Target.UnitHexSprite.OffsetX = 0;
                                        Target.UnitHexSprite.OffsetY = 0;
                                        Target.UnitHexSprite.Busy = false;
                                    }

                                    Frame = -1;
                                }
                                else
                                {
                                    if (engine.CombatMap.PlaySounds && (Frame == TargetX || Frame == TargetY))
                                    {
                                        _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(0);
                                    }

                                    CarryTargetInWind();
                                    SpawnWindSwarms();
                                }

                                break;
                            default:
                                break;
                        }

                        break;
                    case BattleEffectType.SacFlame:
                        switch (Frame)
                        {
                            case >= 0 and <= SacFlameSpreadLastFrame:
                                if (Frame == 0 && engine.CombatMap.PlaySounds)
                                {
                                    _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(0);
                                }

                                int angleCount = engine.Random.Next(6) + 10;
                                // The flame burns on its target.
                                Point3D targetCenter = GetUnitCenter(Target!);
                                SpawnFlameRing(angleCount, particleThrow: new(LeastSpeed: 25, SpeedSpread: 25, LeastRise: Frame, RiseSpread: 50, Gravity: 0.5f), source: targetCenter);
                                switch (Frame)
                                {
                                    case 0:
                                    case 20:
                                    case 40:
                                    case 60:
                                    case 75:
                                    case 85:
                                    case 90:
                                    case 94:
                                    case 97:
                                    case SacFlameSpreadLastFrame:
                                        if (engine.CombatMap.PlaySounds)
                                        {
                                            _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                                        }

                                        SpawnBurst(leastCount: 101, source: targetCenter);
                                        break;
                                    default:
                                        break;
                                }

                                break;
                            case >= SacFlameRainFirstFrame and <= SacFlameEndFrame - 1:
                                if (Frame == SacFlameRainFirstFrame)
                                {
                                    (int hexX, int hexY) = HexGeometry.PixelToHex(Path[0].X, vertical: Path[0].Y);
                                    engine.CombatMap.CenterViewTo(hexX, hexY - 3, 0);
                                }

                                if (engine.CombatMap.PlaySounds)
                                {
                                    _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                                }

                                SpawnFlameRain();
                                break;
                            case SacFlameEndFrame:
                                Frame = -1;
                                break;
                            default:
                                break;
                        }

                        break;
                    case BattleEffectType.MindDecay:
                        switch (Frame)
                        {
                            case >= 0 and <= MindDecayCometFirstFrame - 1:
                                if (Frame % 2 > 0)
                                {
                                    SpawnMindDecaySwarms(Frame);
                                }

                                break;
                            case >= MindDecayCometFirstFrame and <= MindDecayCometLastFrame:
                                if (Frame % 2 > 0)
                                {
                                    SpawnMindDecaySwarms(MindDecaySwarmLastIndex);
                                }

                                if (Frame % 5 == 0 && Frame < MindDecayStrikeStopFrame)
                                {
                                    if (!GateSwitches.EmulateOriginalBugs)
                                    {
                                        // The comets strike their units in the order of their path lengths, and each strike rolls. The
                                        // lengths follow the seed of the map, which this event alone moves (deviations.md section 230).
                                        // The frame gives each comet a path of its own.
                                        engine.Random.Seed = engine.StrategicMap.DefendersSeed ^ Frame;
                                    }

                                    SpawnDecayComet();
                                }

                                break;
                            case MindDecayEndFrame:
                                Frame = -1;
                                Target = null;
                                break;
                            default:
                                break;
                        }

                        break;
                    case BattleEffectType.Chain:
                        BuildChainPath();
                        if (Frame >= Path.Count - 1)
                        {
                            Frame = Path.Count - 1;
                            if (Path[Frame].Z <= 1)
                            {
                                Done = true;
                            }
                        }

                        if (Path[Frame].Z == ChainStrikeMarker)
                        {
                            if (engine.CombatMap.PlaySounds)
                            {
                                _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                            }

                            RevealPathPoint(3);
                        }

                        break;
                    case BattleEffectType.Touch:
                    case BattleEffectType.Effect:
                        if (Frame == 0 && engine.CombatMap.PlaySounds && AbilityIndex != AbilityId.SpellCasting && CombatKind.Resolve(AbilityIndex, spell: SpellId.FromRawOrNull(SpellIndex), engine: engine).PlayEffectStartSound)
                        {
                            _ = engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary.Play(0);
                        }

                        if (FindSequence(0) is { } sequence)
                        {
                            int lastFrame = TacticalArithmetic.Subtract(sequence.TotalSequenceFrames, right: 1, procedure: "TfxHS.NewFrame");
                            if (Frame >= lastFrame)
                            {
                                if (engine.CombatMap.PlaySounds)
                                {
                                    _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                                }

                                StopAt(lastFrame);
                            }
                        }
                        else
                        {
                            Frame = -1;
                        }

                        break;
                    case BattleEffectType.SacredWrath:
                        if (FindSequence(1) is null)
                        {
                            Frame = -1;
                        }

                        break;
                    case BattleEffectType.FBExplosion:
                        StopOnLastFrameOf(engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastImages.ItemOrNull(1));
                        break;
                    case BattleEffectType.ScreenNESW:
                        // The point is in percent of the screen. It starts on the right edge or on the top edge.
                        Point3D screenPoint = Path[0];
                        if (Frame == 0)
                        {
                            if (screenPoint.X == 0)
                            {
                                screenPoint.X = 100;
                                screenPoint.Y = engine.Random.Next(50);
                            }
                            else
                            {
                                screenPoint.X = engine.Random.Next(50) + 50;
                                screenPoint.Y = 0;
                            }
                        }
                        else
                        {
                            int heldX = screenPoint.X;
                            screenPoint.X = unchecked(heldX - 3);
                            _ = TacticalArithmetic.Subtract(heldX, right: 3, procedure: "TfxHS.NewFrame");
                            int heldY = screenPoint.Y;
                            screenPoint.Y = unchecked(heldY + 3);
                            _ = TacticalArithmetic.Add(heldY, right: 3, procedure: "TfxHS.NewFrame");
                            if (screenPoint.X < 0 || screenPoint.Y > 100)
                            {
                                Frame = -1;
                            }
                        }

                        break;
                    case BattleEffectType.DamLightning:
                    case BattleEffectType.DamFire:
                    case BattleEffectType.DamPoison:
                    case BattleEffectType.DamMagic:
                    case BattleEffectType.DamHoly:
                    case BattleEffectType.DamDeath:
                    case BattleEffectType.DamCold:
                    case BattleEffectType.GeyserWater:
                    case BattleEffectType.Frost:
                    case BattleEffectType.SacFire:
                        if (Frame >= Path.Count - 1)
                        {
                            StopAt(Path.Count - 1);
                        }

                        break;
                    case BattleEffectType.WallSmoke:
                        StopAfterLastFrameOf(engine.GamePack.ImageSequences.ItemOrNull(5));
                        break;
                    case BattleEffectType.HitGround:
                        StopAfterLastFrameOf(engine.GamePack.ImageSequences.ItemOrNull(9));
                        break;
                    case BattleEffectType.HitWater:
                        StopAfterLastFrameOf(engine.GamePack.ImageSequences.ItemOrNull(10));
                        break;
                    case BattleEffectType.Blood:
                        StopOnLastFrameOf(engine.GamePack.ImageSequences.ItemOrNull(Path[0].Z));
                        break;
                    case BattleEffectType.Tremors:
                        switch (Frame)
                        {
                            case 0:
                                Path.Add(new Point3D());
                                Path[0].X = engine.CombatMap.ViewPixelX;
                                Path[0].Y = engine.CombatMap.ViewPixelY;
                                break;
                            case >= 1 and <= 29:
                                ShakeView(Frame / 3);
                                break;
                            case >= 30 and <= 89:
                                ShakeView(10);
                                break;
                            case >= 90 and <= TremorsEndFrame - 1:
                                ShakeView((TremorsEndFrame - 1 - Frame) / 3);
                                break;
                            case TremorsEndFrame:
                                Frame = -1;
                                break;
                            default:
                                break;
                        }

                        break;
                    case BattleEffectType.Cloud:
                        switch (Frame)
                        {
                            case CloudEndFrame:
                                Frame = -1;
                                break;
                            case >= 1 and <= CloudFullSize - 1:
                                MakeCloud(Frame - 1, width: Frame);
                                break;
                            case >= CloudFullSize and <= CloudShrinkFirstFrame - 1:
                                MakeCloud(CloudFullSize - 1, width: CloudFullSize);
                                break;
                            case >= CloudShrinkFirstFrame and <= CloudEndFrame - 1:
                                MakeCloud(((CloudEndFrame - Frame) * 3) - 1, width: CloudFullSize);
                                break;
                            default:
                                break;
                        }

                        break;
                    case BattleEffectType.CloudPuff:
                        StopOnLastFrameOf(FindSequence(0));
                        break;
                    case BattleEffectType.HighPrayer:
                        switch (Frame)
                        {
                            case 0:
                            case 5:
                            case 10:
                            case 15:
                            case 20:
                            case 25:
                            case 30:
                            case 35:
                            case 40:
                            case 45:
                            case 50:
                            case 55:
                            case 60:
                            case 65:
                            case 70:
                            case 75:
                            case 80:
                            case 85:
                            case 90:
                            case 95:
                                SpawnPrayerRays();
                                break;
                            case HighPrayerEndFrame:
                                SpawnPrayerGlows();
                                Frame = -1;
                                Target = null;
                                break;
                            default:
                                break;
                        }

                        break;
                    case BattleEffectType.Resurrect:
                        if (Frame is ResurrectEndFrame)
                        {
                            Frame = -1;
                        }

                        break;
                    case BattleEffectType.DecayLeg:
                        if (Frame >= Path.Count)
                        {
                            Frame = -1;
                        }

                        break;
                    case BattleEffectType.Geyser:
                        switch (Frame)
                        {
                            case GeyserEndFrame:
                                Frame = -1;
                                if (Target is not null && Target.IsEnabled)
                                {
                                    if (engine.CombatMap.PlaySounds)
                                    {
                                        _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(1);
                                    }

                                    Target.UnitHexSprite.OffsetY = 0;
                                    Target.UnitHexSprite.Busy = false;
                                }

                                if (Target is not null && Target.Troop.MoveTypes.Contains(MoveTypes.Flying))
                                {
                                    Target = null;
                                }

                                break;
                            case >= 0 and <= GeyserLiftLastFrame:
                                if (engine.CombatMap.PlaySounds && Frame % GeyserSoundPeriod == GeyserSoundPeriod - 1)
                                {
                                    _ = (AbilityIndex == AbilityId.SpellCasting ? engine.GamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastSounds : engine.GamePack.AbilityControl[AbilityIndex].SfxLibrary).Play(0);
                                }

                                if (Target is not null && Target.IsEnabled)
                                {
                                    Target.UnitHexSprite.OffsetY = PresentationRandom.Draw(2) - (Frame * 3 / 2) - 1;
                                    Target.UnitHexSprite.Busy = true;
                                }

                                SpawnGeyserFountain();
                                break;
                            case >= GeyserSettleFirstFrame and <= GeyserEndFrame - 1:
                                if (Target is not null && Target.IsEnabled)
                                {
                                    Target.UnitHexSprite.OffsetY = (Frame - GeyserEndFrame) * 6;
                                    Target.UnitHexSprite.SetDirection(((Frame % HexGeometry.NeighborCount) + 1).TruncateToByte());
                                }

                                break;
                            default:
                                break;
                        }

                        break;
                    case BattleEffectType.SWComet:
                        break;
                    case BattleEffectType.None:
                    case BattleEffectType.Dispel:
                    case BattleEffectType.BreathDam:
                    default:
                        Frame = -1;
                        break;
                }
            }

            if (Frame == -1)
            {
                Done = true;
            }
        }
        catch (Exception error)
        {
            // A checked overflow keeps its warning and the effect keeps running (deviations.md section 130).
            // Any other failure finishes the effect. NewFrame draws the rules random stream.
            if (error is TacticalArithmeticOverflowException)
            {
                HostLog.Warning(RtlHost.Logger, text: error.Message);
            }
            else
            {
                Done = true;
                InputFault.MarkStateUnknown();
                if (!DrawFault.Record(error, itemKind: nameof(BattleEffectSprite)))
                {
                    throw;
                }
            }
        }
    }

    // The Y on the map where a point is drawn. A point with a height stands that much higher.
    private static int GetDrawnY(Point3D point, string procedure) => TacticalArithmetic.Subtract(point.Y, right: point.Z, procedure: procedure);

    // The frame keeps the wrapped value before the overflow leaves, as in the original.
    private void AdvanceFrame(int step)
    {
        int heldFrame = Frame;
        Frame = unchecked(heldFrame + step);
        _ = TacticalArithmetic.Add(heldFrame, right: step, procedure: "TfxHS.NewFrame");
    }

    private void StopAt(int lastFrame)
    {
        Frame = lastFrame;
        Done = true;
    }

    private void StopOnLastFrameOf(ImageSequence? sequence)
    {
        if (sequence is null)
        {
            Frame = -1;
            return;
        }

        int lastFrame = TacticalArithmetic.Subtract(sequence.TotalSequenceFrames, right: 1, procedure: "TfxHS.NewFrame");
        if (Frame >= lastFrame)
        {
            StopAt(lastFrame);
        }
    }

    // The smoke and the marks of a hit stop one frame later than the other effects.
    private void StopAfterLastFrameOf(ImageSequence? sequence)
    {
        if (sequence is null)
        {
            Frame = -1;
        }
        else if (Frame >= sequence.TotalSequenceFrames)
        {
            StopAt(TacticalArithmetic.Subtract(sequence.TotalSequenceFrames, right: 1, procedure: "TfxHS.NewFrame"));
        }
    }

    // The pictures of this effect come from the spell or from the ability that made it.
    private ImageSequence? FindSequence(int index)
    {
        GamePack gamePack = Engine.GamePack;
        return AbilityIndex == AbilityId.SpellCasting
            ? gamePack.SpellControl[SpellId.FromRawOrNull(SpellIndex)].CastImages.ItemOrNull(index)
            : gamePack.AbilityControl[AbilityIndex].ImageSequences.ItemOrNull(index);
    }

    // An effect that this one makes takes its pictures and sounds from the same spell or ability.
    private BattleEffectSprite SpawnEffect(BattleEffectType effectType)
    {
        BattleEffectSprite effect = Engine.CombatMap.AddEffect(effectType);
        effect.AbilityIndex = AbilityIndex;
        effect.SpellIndex = SpellIndex;
        return effect;
    }

    // The draws keep their order: the speed, the rise, then the angle when the caller gives none. The
    // rise sets the length of the path, so it comes from the seed of the game.
    private void SpawnParticle(BattleEffectType effectType, ParticleThrow particleThrow, Point3D source, int? angle = null)
    {
        BattleEffectSprite effect = SpawnEffect(effectType);
        float speed = (float)((double)(PresentationRandom.Draw(particleThrow.SpeedSpread) + particleThrow.LeastSpeed) / 10);
        float verticalSpeed = (float)((double)(Engine.Random.Next(particleThrow.RiseSpread) + particleThrow.LeastRise) / 10);
        int startY = GetDrawnY(source, procedure: "TfxHS.NewFrame");
        EffectPaths.MakeArcPath(source.X, startY, angle: angle ?? PresentationRandom.Draw(FullCircleDegrees), z: particleThrow.StartHeight, speed: speed, verticalSpeed: verticalSpeed, gravity: particleThrow.Gravity, list: effect.Path);
    }

    // The frost beam and the sacred flame burst in every direction.
    private void SpawnBurst(int leastCount, Point3D source)
    {
        for (int particle = 0, count = Engine.Random.Next(10) + leastCount; particle < count; particle++)
        {
            SpawnParticle(BattleEffectType.Frost, particleThrow: s_burst, source: source);
        }
    }

    // The angles divide the circle into equal parts. The ring has one flame less, because the first angle is left out.
    private void SpawnFlameRing(int angleCount, ParticleThrow particleThrow, Point3D source)
    {
        for (int flame = 1; flame < angleCount; flame++)
        {
            SpawnParticle(BattleEffectType.Frost, particleThrow: particleThrow, source: source, angle: flame * FullCircleDegrees / angleCount);
        }
    }

    private void SpawnFlameRain()
    {
        int angleCount = Engine.Random.Next(6) + 10;
        int shiftX = PresentationRandom.Draw(160) - 80;
        int startX = TacticalArithmetic.Add(Path[0].X, right: shiftX, procedure: "TfxHS.NewFrame");
        int shiftY = PresentationRandom.Draw(80) - 40;
        int startY = TacticalArithmetic.Add(Path[0].Y, right: shiftY, procedure: "TfxHS.NewFrame");
        Point3D startPoint = new() { X = startX, Y = startY };
        SpawnFlameRing(angleCount, particleThrow: s_flameRain, source: startPoint);
        SpawnBurst(leastCount: 51, source: startPoint);
    }

    // The beam comes from a place up and left of the target hex. Jets of water go with it to the hex,
    // and drops spray where it starts.
    private void SpawnFrostBeamWater()
    {
        GameEngine engine = Engine;
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(TargetX, TargetY);
        for (int jet = 0, last = engine.Random.Next(5) + 5; jet <= last; jet++)
        {
            BattleEffectSprite effect = SpawnEffect(BattleEffectType.GeyserWater);
            int endY = pixelY + engine.Random.Next(100) - 50;
            int stepSize = engine.Random.Next(5) + 5;
            int endX = pixelX + engine.Random.Next(100) - 50;
            EffectPaths.MakeArcPathXY((pixelX - 200).TruncateToInt16(), (pixelY - 200).TruncateToInt16(), endX.TruncateToInt16(), endY.TruncateToInt16(), stepSize: stepSize, height: 100, list: effect.Path);
        }

        Point3D sprayPoint = new() { X = pixelX - 200, Y = pixelY - 100 };
        for (int drop = 0, last = engine.Random.Next(10) + 10; drop <= last; drop++)
        {
            SpawnParticle(BattleEffectType.GeyserWater, particleThrow: s_frostBeamSpray, source: sprayPoint);
        }
    }

    private void SpawnFrostBeamSplash()
    {
        for (int drop = 0, last = Engine.Random.Next(5) + 5; drop <= last; drop++)
        {
            SpawnParticle(BattleEffectType.GeyserWater, particleThrow: s_frostBeamSplash, source: Path.Last);
        }
    }

    private void SpawnShockWaveSwarm(int leastRadius)
    {
        for (int spoke = 1; spoke <= 20; spoke++)
        {
            BattleEffectSprite effect = SpawnEffect(BattleEffectType.GeyserWater);
            int angle = PresentationRandom.Draw(FullCircleDegrees);
            SwarmDirection direction = PresentationRandom.Draw(2) == 0 ? SwarmDirection.Forward : SwarmDirection.Backward;
            int swarmRadius = PresentationRandom.Draw(10) + leastRadius;
            int step = Engine.Random.Next(10) + 10;
            int phase = (spoke % ShockWaveSpokeCount * (FullCircleDegrees / ShockWaveSpokeCount)) + Frame;
            EffectPaths.MakeSwarmPath(step, radius: swarmRadius, phase: phase, angle: angle, Path[0].X, Path[0].Y, direction: direction, list: effect.Path);
        }
    }

    // One line for each degree of the circle. The reach to the side changes its sign for each line. Ten
    // slower lines follow every tenth one.
    private void SpawnShockWaveBurst()
    {
        int reachX = ShockWaveReach;
        Point3D center = Path[0];
        int startAngle = PresentationRandom.Draw(5);
        for (int angle = 0; angle <= FullCircleDegrees - 1; angle++)
        {
            BattleEffectSprite effect = SpawnEffect(BattleEffectType.GeyserWater);
            reachX = -reachX;
            double radians = (angle + startAngle) * Math.PI / 180;
            int lengthY = PresentationRandom.Draw(10) + ShockWaveReach;
            int lengthX = PresentationRandom.Draw(10) + reachX;
            int endY = TacticalArithmetic.Add(center.Y, right: Round(Math.Sin(radians) * lengthY) / 2, procedure: "TfxHS.NewFrame");
            int endX = TacticalArithmetic.Add(center.X, right: Round(Math.Cos(radians) * lengthX), procedure: "TfxHS.NewFrame");
            EffectPaths.MakeLinePath(center.X, center.Y, endX, endY, steps: 75, list: effect.Path);
            if (angle % 10 == 0)
            {
                for (int follower = 1; follower <= 10; follower++)
                {
                    BattleEffectSprite followingEffect = SpawnEffect(BattleEffectType.GeyserWater);
                    EffectPaths.MakeLinePath(center.X, center.Y, effect.Path.Last.X, effect.Path.Last.Y, steps: (follower * 5) + 75, list: followingEffect.Path);
                }
            }
        }
    }

    // The 36 hexes are the three rings around the middle of the wave.
    private void VisitShockedUnits(Action<TacticalBattleUnitHexSprite, MapFieldVisit> visit)
    {
        CombatMap combatMap = Engine.CombatMap;
        (int centerX, int centerY) = HexGeometry.PixelToHex(Path[0].X, vertical: Path[0].Y);
        for (int hexNumber = 1; hexNumber <= 36; hexNumber++)
        {
            (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(centerX, centerY, hexNumber: hexNumber);
            combatMap.MapContainer.MapLevels[0].Field[hexX, hexY].Visit(visit);
        }
    }

    // The unit follows the path some frames behind the front of the wind and turns in each frame.
    private void CarryTargetInWind()
    {
        int pathIndex = Frame - WindsCarryDelay;
        if (Target is null || !Target.IsEnabled || pathIndex < 0 || pathIndex >= Path.Count)
        {
            return;
        }

        Point3D startPoint = Path[0];
        Point3D carriedPoint = Path[pathIndex];
        Target.UnitHexSprite.OffsetX = TacticalArithmetic.Subtract(carriedPoint.X, right: startPoint.X, procedure: "TfxHS.NewFrame");
        Target.UnitHexSprite.OffsetY = TacticalArithmetic.Subtract(GetDrawnY(carriedPoint, procedure: "TfxHS.NewFrame"), right: startPoint.Y, procedure: "TfxHS.NewFrame");
        Target.UnitHexSprite.SetDirection((Target.UnitHexSprite.Direction + 1).TruncateToByte());
        if (Target.UnitHexSprite.Direction > HexGeometry.NeighborCount)
        {
            Target.UnitHexSprite.SetDirection(1);
        }

        Target.UnitHexSprite.Busy = true;
    }

    // The swarms get smaller toward the end of the path.
    private void SpawnWindSwarms()
    {
        for (int i = Math.Max(Frame - WindsCarryDelay, 0), last = Math.Min(Frame, Path.Count - 1); i <= last; i++)
        {
            BattleEffectSprite effect = SpawnEffect(BattleEffectType.GeyserWater);
            int angle = PresentationRandom.Draw(FullCircleDegrees);
            int shiftX = PresentationRandom.Draw(10) - 5;
            int shiftY = PresentationRandom.Draw(10) - 5;
            SwarmDirection direction = PresentationRandom.Draw(2) == 0 ? SwarmDirection.Forward : SwarmDirection.Backward;
            int swarmY = TacticalArithmetic.Add(GetDrawnY(Path[i], procedure: "TfxHS.NewFrame"), right: shiftY, procedure: "TfxHS.NewFrame");
            int swarmX = TacticalArithmetic.Add(Path[i].X, right: shiftX, procedure: "TfxHS.NewFrame");
            EffectPaths.MakeSwarmPath(Engine.Random.Next(5) + 20, radius: (Path.Count - i) / 5, phase: 0, angle: angle, swarmX, swarmY, direction: direction, list: effect.Path);
        }
    }

    // The swarms stand on a line that starts above the middle and goes down and left. They get larger and
    // closer on the way.
    private void SpawnMindDecaySwarms(int lastOffset)
    {
        for (int offset = 0; offset <= lastOffset; offset++)
        {
            for (int swarm = 0; swarm <= offset / 25; swarm++)
            {
                BattleEffectSprite effect = SpawnEffect(BattleEffectType.GeyserWater);
                int angle = PresentationRandom.Draw(FullCircleDegrees);
                SwarmDirection direction = PresentationRandom.Draw(2) == 0 ? SwarmDirection.Forward : SwarmDirection.Backward;
                int swarmX = TacticalArithmetic.Add(Path[0].X, right: 100 - offset, procedure: "TfxHS.NewFrame");
                int swarmY = TacticalArithmetic.Add(Path[0].Y, right: offset - 250, procedure: "TfxHS.NewFrame");
                EffectPaths.MakeSwarmPath(Engine.Random.Next(10) + 10, radius: offset / 2, phase: 45, angle: angle, swarmX, swarmY, direction: direction, list: effect.Path);
            }
        }
    }

    // The comet falls, bounces, and then strikes the unit of the other side on its hex of the ring. The
    // length of its path orders the strikes, so every draw here comes from the seed of the game.
    private void SpawnDecayComet()
    {
        GameEngine engine = Engine;
        BattleEffectSprite comet = SpawnEffect(BattleEffectType.DecayComet);
        int endShiftY = engine.Random.Next(50) - 25;
        int fallStepSize = engine.Random.Next(5) + 5;
        int endShiftX = engine.Random.Next(50) - 25;
        int startShiftY = engine.Random.Next(50) - 225;
        int startShiftX = engine.Random.Next(50) + 25;
        int endY = TacticalArithmetic.Add(Path[0].Y, right: endShiftY, procedure: "TfxHS.NewFrame");
        int endX = TacticalArithmetic.Add(Path[0].X, right: endShiftX, procedure: "TfxHS.NewFrame");
        int startY = TacticalArithmetic.Add(Path[0].Y, right: startShiftY, procedure: "TfxHS.NewFrame");
        int startX = TacticalArithmetic.Add(Path[0].X, right: startShiftX, procedure: "TfxHS.NewFrame");
        EffectPaths.MakeArcPathXY(startX.TruncateToInt16(), startY.TruncateToInt16(), endX.TruncateToInt16(), endY.TruncateToInt16(), stepSize: fallStepSize, height: 100, list: comet.Path);
        for (int bounce = 0; bounce <= 10; bounce++)
        {
            // The speed and the angle place the start of the next arc, and with it its length.
            float speed = (float)((double)(engine.Random.Next(50) + 50) / 10);
            float verticalSpeed = (float)((double)(engine.Random.Next(25) + 25) / 10);
            Point3D bouncePoint = comet.Path.Last;
            int bounceY = GetDrawnY(bouncePoint, procedure: "TfxHS.NewFrame");
            EffectPaths.MakeArcPath(bouncePoint.X, bounceY, angle: engine.Random.Next(FullCircleDegrees), z: 0, speed: speed, verticalSpeed: verticalSpeed, gravity: 1.5f, list: comet.Path);
        }

        (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(TargetX, TargetY, hexNumber: (Frame - MindDecayCometFirstFrame) / 5);
        // { Original swaps the converted hex coordinates. }
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(hexX, hexY);
        TacticalBattleUnitHexSprite? unitHexSprite = engine.CombatMap.MapContainer.MapLevels[0].Field[hexX, hexY].FindOwnedChild<TacticalBattleUnitHexSprite>(TacticalBattleUnitHexSprite.ClassId);
        // The effect that strikes the ring around it has a target.
        comet.Target = unitHexSprite is not null && unitHexSprite.Unit.Side != Target!.Side
            ? unitHexSprite.Unit
            : null;

        if (comet.Target is not null)
        {
            int strikeStepSize = engine.Random.Next(3) + 6;
            Point3D strikePoint = comet.Path.Last;
            int strikeY = GetDrawnY(strikePoint, procedure: "TfxHS.NewFrame");
            EffectPaths.MakeArcPathXY(strikePoint.X.TruncateToInt16(), strikeY.TruncateToInt16(), (pixelX + 16).TruncateToInt16(), (pixelY - 8).TruncateToInt16(), stepSize: strikeStepSize, height: 100, list: comet.Path);
            for (int hop = 0, last = engine.Random.Next(3) + 5; hop <= last; hop++)
            {
                AddVerticalLine(comet.Path, distance: -6);
                AddVerticalLine(comet.Path, distance: 6);
            }
        }
    }

    // Three points from the end of the path straight up or down.
    private static void AddVerticalLine(Point3DList path, int distance)
    {
        Point3D startPoint = path.Last;
        int startY = GetDrawnY(startPoint, procedure: "TfxHS.NewFrame");
        int endY = TacticalArithmetic.Add(startY, right: distance, procedure: "TfxHS.NewFrame");
        EffectPaths.MakeLinePath(startPoint.X, startY, startPoint.X, endY, steps: 3, list: path);
    }

    // The bolt gets a new random path in every frame. The Z of a point above zero marks a unit of the
    // chain. A mark above one counts down by one in each frame while the bolt strikes that unit. After a
    // mark of two the next unit starts its own countdown.
    private void BuildChainPath()
    {
        GameEngine engine = Engine;
        Point3DList newPath = new();
        int previousIndex = 0;
        int countdown = 0;
        for (int i = 0; i < Path.Count; i++)
        {
            if (Path[i].Z > 0)
            {
                if (Path[i].Z > 1)
                {
                    countdown = Path[i].Z;
                }

                EffectPaths.MakeLightningPath(Path[previousIndex].X, Path[previousIndex].Y, Path[i].X, Path[i].Y, list: newPath, engine: engine);
                switch (countdown)
                {
                    case -1:
                        newPath.Last.Z = ChainStrikeMarker + 1;
                        Frame = newPath.Count - 1;
                        countdown = 0;
                        break;
                    case >= 2 and <= ChainStrikeMarker + 1:
                        newPath.Last.Z = countdown - 1;
                        Frame = newPath.Count - 1;
                        countdown = countdown == 2 ? -1 : 0;
                        break;
                    default:
                        break;
                }

                previousIndex = i;
            }
        }

        Path = newPath;
    }

    private void RevealPathPoint(int radius)
    {
        int drawnY = GetDrawnY(Path[Frame], procedure: "TfxHS.NewFrame");
        (int hexX, int hexY) = HexGeometry.PixelToHex(Path[Frame].X, vertical: drawnY);
        Engine.CombatMap.MakeVisible(hexX, hexY, 0, radius: radius);
    }

    // The view moves around the place where it stood when the tremors started.
    private void ShakeView(int range)
    {
        CombatMap combatMap = Engine.CombatMap;
        int shiftY = PresentationRandom.Draw(range) - (range / 2);
        int shiftX = PresentationRandom.Draw(range) - (range / 2);
        int viewY = TacticalArithmetic.Add(Path[0].Y, right: shiftY, procedure: "TfxHS.NewFrame");
        int viewX = TacticalArithmetic.Add(Path[0].X, right: shiftX, procedure: "TfxHS.NewFrame");
        combatMap.ChangeViewTo(viewX, viewY, mapLevel: combatMap.ViewMapLevel);
    }

    private void MakeCloud(int puffCount, int width)
    {
        for (int puff = 1; puff <= puffCount; puff++)
        {
            Point3D puffPoint = new();
            SpawnEffect(BattleEffectType.CloudPuff).Path.Add(puffPoint);
            double radians = (PresentationRandom.Draw(70) + 10) * Math.PI / 180;
            int distanceX = PresentationRandom.Draw(width) - (width / 2);
            puffPoint.X = TacticalArithmetic.Add(Path[0].X, right: Round(Math.Cos(radians) * distanceX), procedure: "NewFrame.MakeCloud");
            int distanceY = PresentationRandom.Draw(width) - (width / 2);
            puffPoint.Y = TacticalArithmetic.Add(Path[0].Y, right: Round(Math.Sin(radians) * distanceY) / 2, procedure: "NewFrame.MakeCloud");
        }
    }

    // A shot that hits no unit leaves a mark on the water or on the open ground.
    private void MakeImpact()
    {
        Point3D hitPoint = Path[Frame];
        (int hexX, int hexY) = HexGeometry.PixelToHex(hitPoint.X, vertical: hitPoint.Y);
        CombatMap combatMap = Engine.CombatMap;
        MapField mapField = combatMap.MapContainer.MapLevels[0].Field[hexX, hexY];
        BattleEffectSprite? impact = null;
        if (mapField.TerrainNumber == TerrainType.Water.ToOriginal())
        {
            impact = combatMap.AddEffect(BattleEffectType.HitWater);
        }
        else if (mapField.OverlayType != OverlayType.Obstacle && mapField.FindOwnedChild(World.Terrain.CityWall.ClassId) is null && mapField.FindOwnedChild(World.Terrain.CityWallDoor.ClassId) is null)
        {
            impact = combatMap.AddEffect(BattleEffectType.HitGround);
        }

        impact?.Path.Add(new Point3D { X = hitPoint.X, Y = hitPoint.Y });
    }

    private static Point3D GetUnitCenter(TacticalBattleUnit unit)
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(unit.UnitHexSprite.HexX, unit.UnitHexSprite.HexY);
        return new Point3D { X = pixelX + 16, Y = pixelY + 16 };
    }

    // The target of the prayer names one unit of the side that it helps.
    private bool IsHelpedUnit(CombatObject combatObject)
        => combatObject is CombatUnit && combatObject.IsEnabled && combatObject.CombatPlayer == Target!.CombatPlayer;

    private void SpawnPrayerRays()
    {
        CombatData combatData = Engine.CombatMap.Combat.CombatData;
        for (int i = 0, last = combatData.Count - 1; i <= last; i++)
        {
            if (IsHelpedUnit(combatData[i]))
            {
                BattleEffectSprite effect = SpawnEffect(BattleEffectType.GeyserWater);
                TacticalBattleUnitHexSprite sprite = combatData.GetObjects<TacticalBattleUnit>(i).UnitHexSprite;
                (int pixelX, int pixelY) = HexGeometry.HexToPixel(sprite.HexX, sprite.HexY);
                int rayX = pixelX + PresentationRandom.Draw(20) + 6;
                int rayEndY = pixelY + PresentationRandom.Draw(20) + 6;
                EffectPaths.MakeLinePath(rayX, rayEndY - 100, rayX, rayEndY, steps: 50, list: effect.Path);
            }
        }
    }

    private void SpawnPrayerGlows()
    {
        CombatData combatData = Engine.CombatMap.Combat.CombatData;
        for (int i = 0, last = combatData.Count - 1; i <= last; i++)
        {
            if (IsHelpedUnit(combatData[i]))
            {
                BattleEffectSprite effect = SpawnEffect(BattleEffectType.PrayerGlow);
                TacticalBattleUnit unit = combatData.GetObjects<TacticalBattleUnit>(i);
                effect.Path.Add(GetUnitCenter(unit));
                effect.Target = unit;
            }
        }
    }

    // The ring has one drop less than it has angles. The water rises higher in each frame.
    private void SpawnGeyserFountain()
    {
        GameEngine engine = Engine;
        int angleCount = engine.Random.Next(6) + 20;
        for (int drop = 1; drop < angleCount; drop++)
        {
            BattleEffectSprite effect = SpawnEffect(BattleEffectType.GeyserWater);
            float speed = (float)((double)(PresentationRandom.Draw(10) + 10) / 10);
            float verticalSpeed = (float)((engine.Random.Next(50) + (Frame * 3 * 0.5)) / 10);
            EffectPaths.MakeArcPath(Path[0].X, Path[0].Y, angle: drop * FullCircleDegrees / angleCount, z: 0, speed: speed, verticalSpeed: verticalSpeed, gravity: 0.5f, list: effect.Path);
        }
    }

    // The draws that throw one particle on an arc. The speeds are in tenths of a pixel for each frame.
    private readonly record struct ParticleThrow(int LeastSpeed, int SpeedSpread, int LeastRise, int RiseSpread, float Gravity, float StartHeight = 0);
}
