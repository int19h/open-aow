// Translated from AoWTC.pas.
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Graphics;

namespace Aow.Game.Draw;

// MiscellaneousImages. TargetImages. Frame. FrameCount. Selection. Range
public sealed class RangedPathHexSprite(CustomNode? owner) : FixedVisibleHexSprite(owner)
{

    // AoWTC.pas:4846
    public new const int ClassId = 2_228_485;

    private CustomImageLibrary? _miscellaneousImages;
    private CustomImageLibrary? _targetImages;
    private int _frame;
    private int _frameCount;

    public CombatUnitSelectionControl? Selection { get; set; }
    public int Range { get; set; }

    // The two libraries form a pair and are set together.
    // Test fixture writer for image libraries without Activate linking.
    internal void SetImages(CustomImageLibrary? targetImages, CustomImageLibrary? miscellaneousImages)
    {
        _targetImages = targetImages;
        _miscellaneousImages = miscellaneousImages;
    }

    // AoWTC.pas:4786. $6C000000 is the foreground band above the pixel fields.
    public override int GetShowPriority() => MapObject.ForegroundSpriteLevel << MapObject.ShowPriorityLevelShift;

    // AoWTC.pas:4859
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        if (Selection is not null)
        {
            if (Selection.TacticalBattleUnitHexSprite is null)
            {
                return;
            }

            int pixelX;
            int pixelY;
            if (Range < TacticalBattleUnitHexSprite.WholeMapRange)
            {
                int ringHexCount = HexGeometry.NeighborCount;
                int firstHexNumber = 1;
                for (int i = 0, last = Range - 2; i <= last; i++)
                {
                    TacticalArithmetic.AddTo(ref firstHexNumber, amount: ringHexCount, procedure: "TRangedPathHS.Show");
                    TacticalArithmetic.AddTo(ref ringHexCount, amount: HexGeometry.NeighborCount, procedure: "TRangedPathHS.Show");
                }

                int nextRingStart = TacticalArithmetic.Add(firstHexNumber, right: ringHexCount, procedure: "TRangedPathHS.Show");
                int ringEnd = nextRingStart;
                int lastHexNumber = TacticalArithmetic.Subtract(ringEnd, right: 1, procedure: "TRangedPathHS.Show");
                for (int hexNumber = firstHexNumber; hexNumber <= lastHexNumber; hexNumber++)
                {
                    int unitHexY = Selection.TacticalBattleUnitHexSprite.HexY;
                    (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(Selection.TacticalBattleUnitHexSprite.HexX, unitHexY, hexNumber: hexNumber);
                    (pixelX, pixelY) = HexGeometry.HexToPixel(hexX, hexY);
                    int surfaceY = TacticalArithmetic.Subtract(pixelY, right: pixelYSurface, procedure: "TRangedPathHS.Show");
                    int imageY = TacticalArithmetic.Add(surfaceY, right: 2, procedure: "TRangedPathHS.Show");
                    int surfaceX = TacticalArithmetic.Subtract(pixelX, right: pixelXSurface, procedure: "TRangedPathHS.Show");
                    int imageX = TacticalArithmetic.Subtract(surfaceX, right: 8, procedure: "TRangedPathHS.Show");
                    ImageDraw.Required(_targetImages, index: 2).Show(imageX, imageY, lockedSurface);
                }
            }

            if (Selection.RangedPath.Count > 0)
            {
                _frameCount++;
                if (_frameCount >= 5)
                {
                    _frameCount = 0;
                    _frame++;
                }

                if (_frame > 1)
                {
                    _frame = 0;
                }

                BattleEffectType effectType;
                TacticalBattleUnitHexSprite selectedUnit = Selection.TacticalBattleUnitHexSprite;
                effectType = CombatKind.Resolve(AbilityId.FromInt32(selectedUnit.SelectedAbility), spell: SpellId.FromRawOrNull(selectedUnit.SelectedSpell), engine: Engine).BattleEffect;

                int targetHexX;
                int targetHexY;
                switch (effectType)
                {
                    case BattleEffectType.Breath:
                        int breathPointCountForY = Selection.RangedPath.Count;
                        int breathPointIndexForY = TacticalArithmetic.Subtract(breathPointCountForY, right: 1, procedure: "TRangedPathHS.Show");
                        Point3D? breathPointForY = Selection.RangedPath[breathPointIndexForY];
                        int breathPointCountForX = Selection.RangedPath.Count;
                        int breathPointIndexForX = TacticalArithmetic.Subtract(breathPointCountForX, right: 1, procedure: "TRangedPathHS.Show");
                        (targetHexX, targetHexY) = HexGeometry.PixelToHex(Selection.RangedPath[breathPointIndexForX].X, vertical: breathPointForY.Y);
                        int markerHex = HexGeometry.DeltaHexToHexNumber(Selection.TacticalBattleUnitHexSprite.HexX, Selection.TacticalBattleUnitHexSprite.HexY, targetHexX, targetHexY);
                        if (TacticalTables.TryBreathMarker(markerHex))
                        {
                            for (int column = 0; column <= 11; column++)
                            {
                                int unitHexY = Selection.TacticalBattleUnitHexSprite.HexY;
                                int rowEnd = TacticalArithmetic.Multiply(markerHex, right: 12, procedure: "TRangedPathHS.Show");
                                int shiftedIndex = TacticalArithmetic.Add(rowEnd, right: column, procedure: "TRangedPathHS.Show");
                                int breathIndex = TacticalArithmetic.Subtract(shiftedIndex, right: 12, procedure: "TRangedPathHS.Show");
                                (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(Selection.TacticalBattleUnitHexSprite.HexX, unitHexY, hexNumber: TacticalTables.BreathHexNumber[breathIndex]);
                                (pixelX, pixelY) = HexGeometry.HexToPixel(hexX, hexY);
                                int loweredY = TacticalArithmetic.Add(pixelY, right: 2, procedure: "TRangedPathHS.Show");
                                int imageY = TacticalArithmetic.Subtract(loweredY, right: pixelYSurface, procedure: "TRangedPathHS.Show");
                                int shiftedX = TacticalArithmetic.Subtract(pixelX, right: 8, procedure: "TRangedPathHS.Show");
                                int imageX = TacticalArithmetic.Subtract(shiftedX, right: pixelXSurface, procedure: "TRangedPathHS.Show");
                                ImageDraw.Required(_targetImages, index: 0).ShowClipped(imageX, imageY, lockedSurface);
                            }
                        }

                        break;
                    case BattleEffectType.None:
                    case BattleEffectType.Arrow:
                    case BattleEffectType.Rock:
                    case BattleEffectType.Comet:
                    case BattleEffectType.Touch:
                    case BattleEffectType.CometBall:
                    case BattleEffectType.Effect:
                    case BattleEffectType.FBExplosion:
                    case BattleEffectType.ScreenNESW:
                    case BattleEffectType.ScreenNS:
                    case BattleEffectType.Ray:
                    case BattleEffectType.Chain:
                    case BattleEffectType.Swarm:
                    case BattleEffectType.ScreenSwarm:
                    case BattleEffectType.SFOverlay:
                    case BattleEffectType.DamLightning:
                    case BattleEffectType.DamFire:
                    case BattleEffectType.DamPoison:
                    case BattleEffectType.DamMagic:
                    case BattleEffectType.DamHoly:
                    case BattleEffectType.DamDeath:
                    case BattleEffectType.DamCold:
                    case BattleEffectType.SacredWrath:
                    case BattleEffectType.SWComet:
                    case BattleEffectType.Dispel:
                    case BattleEffectType.WallSmoke:
                    case BattleEffectType.Blood:
                    case BattleEffectType.AltArrow:
                    case BattleEffectType.Tremors:
                    case BattleEffectType.Geyser:
                    case BattleEffectType.GeyserWater:
                    case BattleEffectType.HailImpact:
                    case BattleEffectType.Cloud:
                    case BattleEffectType.CloudPuff:
                    case BattleEffectType.HitGround:
                    case BattleEffectType.HitWater:
                    case BattleEffectType.HighPrayer:
                    case BattleEffectType.PrayerGlow:
                    case BattleEffectType.Resurrect:
                    case BattleEffectType.FrostBeam:
                    case BattleEffectType.Frost:
                    case BattleEffectType.MindDecay:
                    case BattleEffectType.DecayLeg:
                    case BattleEffectType.ShockWave:
                    case BattleEffectType.DecayComet:
                    case BattleEffectType.SacFlame:
                    case BattleEffectType.Winds:
                    case BattleEffectType.SacFire:
                    case BattleEffectType.BreathDam:
                    default:
                        RangedTargetMarker marker = CombatKind.Resolve(AbilityId.FromInt32(selectedUnit.SelectedAbility), spell: SpellId.FromRawOrNull(selectedUnit.SelectedSpell), engine: Engine).RangedTargetMarker;
                        switch (marker)
                        {
                            case RangedTargetMarker.Ring7:
                            case RangedTargetMarker.Ring19:
                                int lastHexNumber = marker == RangedTargetMarker.Ring19 ? 18 : 6;
                                for (int hexNumber = 0; hexNumber <= lastHexNumber; hexNumber++)
                                {
                                    int pointCountForY = Selection.RangedPath.Count;
                                    int lastIndexForY = TacticalArithmetic.Subtract(pointCountForY, right: 1, procedure: "TRangedPathHS.Show");
                                    Point3D? pointForY = Selection.RangedPath[lastIndexForY];
                                    int pointCountForX = Selection.RangedPath.Count;
                                    int lastIndexForX = TacticalArithmetic.Subtract(pointCountForX, right: 1, procedure: "TRangedPathHS.Show");
                                    (targetHexX, targetHexY) = HexGeometry.PixelToHex(Selection.RangedPath[lastIndexForX].X, vertical: pointForY.Y);
                                    (int hexX, int hexY) = HexGeometry.CenterHexNumberToHex(targetHexX, targetHexY, hexNumber: hexNumber);
                                    (pixelX, pixelY) = HexGeometry.HexToPixel(hexX, hexY);
                                    int loweredY = TacticalArithmetic.Add(pixelY, right: 2, procedure: "TRangedPathHS.Show");
                                    int imageY = TacticalArithmetic.Subtract(loweredY, right: pixelYSurface, procedure: "TRangedPathHS.Show");
                                    int shiftedX = TacticalArithmetic.Subtract(pixelX, right: 8, procedure: "TRangedPathHS.Show");
                                    int imageX = TacticalArithmetic.Subtract(shiftedX, right: pixelXSurface, procedure: "TRangedPathHS.Show");
                                    ImageDraw.Required(_targetImages, index: 0).ShowClipped(imageX, imageY, lockedSurface);
                                }

                                break;
                            case RangedTargetMarker.Path:
                            default:
                                int pointCount = Selection.RangedPath.Count;
                                int lastPointIndex = TacticalArithmetic.Subtract(pointCount, right: 1, procedure: "TRangedPathHS.Show");
                                int raisedY = TacticalArithmetic.Subtract(Selection.RangedPath[lastPointIndex].Y, right: 20, procedure: "TRangedPathHS.Show");
                                int markerY = TacticalArithmetic.Subtract(raisedY, right: pixelYSurface, procedure: "TRangedPathHS.Show");
                                int shiftedMarkerX = TacticalArithmetic.Subtract(Selection.RangedPath[lastPointIndex].X, right: 21, procedure: "TRangedPathHS.Show");
                                int markerX = TacticalArithmetic.Subtract(shiftedMarkerX, right: pixelXSurface, procedure: "TRangedPathHS.Show");
                                int markerFrame = _frame + 3;
                                ImageDraw.Required(_miscellaneousImages, index: markerFrame).ShowClipped(markerX, markerY, lockedSurface);
                                break;
                        }

                        break;
                }

                int lastShadowIndex = TacticalArithmetic.Subtract(Selection.RangedPath.Count, right: 1, procedure: "TRangedPathHS.Show");
                for (int i = 0, last = lastShadowIndex; i <= last; i++)
                {
                    Point3D? pointForY = Selection.RangedPath[i];
                    Point3D? pointForX = Selection.RangedPath[i];
                    int imageY = TacticalArithmetic.Subtract(pointForY.Y, right: pixelYSurface, procedure: "TRangedPathHS.Show");
                    int imageX = TacticalArithmetic.Subtract(pointForX.X, right: pixelXSurface, procedure: "TRangedPathHS.Show");
                    ImageDraw.Required(_miscellaneousImages, index: 2).Show(imageX, imageY, lockedSurface);
                }

                int lastPathIndex = TacticalArithmetic.Subtract(Selection.RangedPath.Count, right: 1, procedure: "TRangedPathHS.Show");
                for (int i = 0, last = lastPathIndex; i <= last; i++)
                {
                    Point3D? pointForY = Selection.RangedPath[i];
                    Point3D? pointForZ = Selection.RangedPath[i];
                    Point3D? pointForX = Selection.RangedPath[i];
                    int raisedY = TacticalArithmetic.Subtract(pointForY.Y, right: pointForZ.Z, procedure: "TRangedPathHS.Show");
                    int centeredY = TacticalArithmetic.Subtract(raisedY, right: 8, procedure: "TRangedPathHS.Show");
                    int imageY = TacticalArithmetic.Subtract(centeredY, right: pixelYSurface, procedure: "TRangedPathHS.Show");
                    int imageX = TacticalArithmetic.Subtract(pointForX.X, right: pixelXSurface, procedure: "TRangedPathHS.Show");
                    ImageDraw.Required(_miscellaneousImages, index: 0).Show(imageX, imageY, lockedSurface);
                }

                int lastObstacleIndex = TacticalArithmetic.Subtract(Selection.Obstacles.Count, right: 1, procedure: "TRangedPathHS.Show");
                for (int i = 0, last = lastObstacleIndex; i <= last; i++)
                {
                    // The list holds one entry for each obstacle on the path.
                    RangedObstacle obstacleForY = Selection.Obstacles[i];
                    Point3D? pointForY = Selection.RangedPath[obstacleForY.PathIndex];
                    RangedObstacle obstacleForX = Selection.Obstacles[i];
                    (int hexX, int hexY) = HexGeometry.PixelToHex(Selection.RangedPath[obstacleForX.PathIndex].X, vertical: pointForY.Y);
                    (pixelX, pixelY) = HexGeometry.HexToPixel(hexX, hexY);
                    int loweredY = TacticalArithmetic.Add(pixelY, right: 5, procedure: "TRangedPathHS.Show");
                    int imageY = TacticalArithmetic.Subtract(loweredY, right: pixelYSurface, procedure: "TRangedPathHS.Show");
                    int shiftedX = TacticalArithmetic.Add(pixelX, right: 5, procedure: "TRangedPathHS.Show");
                    int imageX = TacticalArithmetic.Subtract(shiftedX, right: pixelXSurface, procedure: "TRangedPathHS.Show");
                    ImageDraw.Required(_miscellaneousImages, index: 1).Show(imageX, imageY, lockedSurface);
                    Engine.CombatFont.Color = Color.Black;
                    RangedObstacle obstacleForText = Selection.Obstacles[i];
                    int chanceMapY = TacticalArithmetic.Add(pixelY, right: 12, procedure: "TRangedPathHS.Show");
                    int chanceY = TacticalArithmetic.Subtract(chanceMapY, right: pixelYSurface, procedure: "TRangedPathHS.Show");
                    int chanceMapX = TacticalArithmetic.Add(pixelX, right: 16, procedure: "TRangedPathHS.Show");
                    int chanceX = TacticalArithmetic.Subtract(chanceMapX, right: pixelXSurface, procedure: "TRangedPathHS.Show");
                    Engine.CombatFont.SetTextCentered(chanceX, chanceY, text: obstacleForText.Chance.ToString(CultureInfo.InvariantCulture), lockedSurface);
                }
            }
        }
    }

    // AoWTC.pas:4852
    public override void Activate()
    {
        base.Activate();
        GameEngine engine = Engine;
        _miscellaneousImages = engine.GamePack.ImageLibraryManager.LinkToImageLibrary(ImageLibraryManagerCategories.Disk, fileName: "TCombat\\Misc.ILB");
        _targetImages = engine.GamePack.ImageLibraryManager.LinkToImageLibrary(ImageLibraryManagerCategories.Disk, fileName: "TargHex.ILB");
    }
}
