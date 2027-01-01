using Aow.Engine.Collections;
using Aow.Game.Combat;
using Aow.Game.Draw.Images;
using Aow.Game.Host;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Game.World.Terrain;
using Aow.Rtl;
using static Aow.Rtl.DelphiRounding;
using UnitSheet = Aow.Game.Units.UnitGraphicsResource;

namespace Aow.Game.Draw;

public partial class TacticalBattleUnitHexSprite
{
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        LockedSurface lockedSurfaceLocal;
        try
        {
            if (!(Direction < UnitGraphicsResource.Sequences.Count))
            {
                OriginalUnitAssert("Invalid Unit Index", fileName: "D:\\AoWDev\\AoWTC\\inc\\TCUnitHS.pas", lineNumber: 4_262);
            }

            (int mapX, int mapY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
            pixelXSurface = TacticalArithmetic.Add(TacticalArithmetic.Subtract(mapX, right: pixelXSurface, procedure: "TTacticalCombatUnitHS.Show"), right: OffsetX, procedure: "TTacticalCombatUnitHS.Show");
            pixelYSurface = TacticalArithmetic.Add(TacticalArithmetic.Subtract(TacticalArithmetic.Subtract(mapY, right: pixelYSurface, procedure: "TTacticalCombatUnitHS.Show"), right: CombatPictureRaise, procedure: "TTacticalCombatUnitHS.Show"), right: OffsetY, procedure: "TTacticalCombatUnitHS.Show");
            int race;
            GameEngine engine = Engine;
            if (PlayerIdExtensions.ToOriginal(Unit.Player) > 0)
            {
                sbyte player = (sbyte)PlayerIdExtensions.ToOriginal(Unit.Player);
                race = RaceNumber.ToOriginal(engine.StrategicMap.Players[player].PlayerRace);
            }
            else
            {
                race = PlayerStructure.IndependentFlag;
            }

            int flyingOffset = Unit.GetAbilityEnabled(AbilityId.Flying) ? -8 : 0;

            if (Unit.GetAbilityEnabled(AbilityId.WallClimbing))
            {
                CityWall? wall = Owner.FindOwnedChild<CityWall>(CityWall.ClassId) ?? Owner.FindOwnedChild(CityWallDoor.ClassId) as CityWall;
                if (MoveStep is not { } step)
                {
                    if (wall is not null && wall.HitPoints > 0)
                    {
                        TacticalArithmetic.SubtractFrom(ref pixelYSurface, amount: HexGeometry.RowPixels, procedure: "TTacticalCombatUnitHS.Show");
                    }
                }
                else
                {
                    (int nextHexX, int nextHexY) = HexGeometry.CenterHexNumberToHex(HexX, HexY, hexNumber: Direction);
                    MapField nextField = engine.CombatMap.MapContainer.MapLevels[0].Field[nextHexX, nextHexY];
                    CityWall? nextWall = nextField.FindOwnedChild<CityWall>(CityWall.ClassId) ?? nextField.FindOwnedChild(CityWallDoor.ClassId) as CityWall;
                    int moveSteps = GetMoveSteps();
                    if (step < moveSteps / 2)
                    {
                        if (wall is not null && wall.HitPoints > 0)
                        {
                            if (nextWall is not null && nextWall.HitPoints > 0)
                            {
                                TacticalArithmetic.SubtractFrom(ref pixelYSurface, amount: HexGeometry.RowPixels, procedure: "TTacticalCombatUnitHS.Show");
                            }
                            else
                            {
                                int descent = TacticalArithmetic.Multiply(moveSteps - step, right: HexGeometry.RowPixels, procedure: "TTacticalCombatUnitHS.Show");
                                TacticalArithmetic.SubtractFrom(ref pixelYSurface, amount: descent / moveSteps, procedure: "TTacticalCombatUnitHS.Show");
                            }
                        }
                    }
                    else
                    {
                        if (nextWall is not null && nextWall.HitPoints > 0)
                        {
                            if (wall is not null && wall.HitPoints > 0)
                            {
                                TacticalArithmetic.SubtractFrom(ref pixelYSurface, amount: HexGeometry.RowPixels, procedure: "TTacticalCombatUnitHS.Show");
                            }
                            else
                            {
                                TacticalArithmetic.SubtractFrom(ref pixelYSurface, amount: step * HexGeometry.RowPixels / moveSteps, procedure: "TTacticalCombatUnitHS.Show");
                            }
                        }
                    }
                }
            }

            ImageSequence? sequence;
            int index;
            switch (Action)
            {
                case SpriteAction.Move:
                case SpriteAction.Busy:
                case SpriteAction.FreeStruck:
                    if (Action == SpriteAction.Move && MoveStep is { } moveStep)
                    {
                        (int deltaX, int deltaY) = HexGeometry.HexNumberToPixel(Direction);
                        double progress = (double)moveStep / GetMoveSteps();
                        TacticalArithmetic.AddTo(ref pixelXSurface, amount: Round(deltaX * progress), procedure: "TTacticalCombatUnitHS.Show");
                        TacticalArithmetic.AddTo(ref pixelYSurface, amount: Round(deltaY * progress), procedure: "TTacticalCombatUnitHS.Show");
                        sequence = UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.MoveSequenceBand - 1));
                    }
                    else
                    {
                        sequence = UnitGraphicsResource.Sequences.ItemOrNull(Direction - 1);
                    }

                    while (sequence is not null)
                    {
                        index = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                        ShowSequenceImage(sequence, imageLibrary: sequence.ImageLibrary, index: index, pixelXSurface, pixelYSurface, shiftX: 0, shiftY: flyingOffset, lockedSurface: lockedSurface);
                        sequence = sequence.Next;
                    }

                    break;
                case SpriteAction.MeleeHit:
                case SpriteAction.MeleeMiss:
                case SpriteAction.Ability:
                case SpriteAction.BreathAttack:
                case SpriteAction.Hit:
                    sequence = UnitGraphicsResource.Sequences.ItemOrNull(Direction + ((Action == SpriteAction.Hit ? UnitSheet.HitSequenceBand : UnitSheet.MeleeSequenceBand) - 1));
                    while (sequence is not null)
                    {
                        index = sequence.GetUnloopedFrameIndex(ActionFrame);
                        ShowSequenceImage(sequence, imageLibrary: sequence.ImageLibrary, index: index, pixelXSurface, pixelYSurface, shiftX: 0, shiftY: flyingOffset, lockedSurface: lockedSurface);
                        sequence = sequence.Next;
                    }

                    break;
                case SpriteAction.StepUp:
                case SpriteAction.StepBack:
                    sequence = UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.MoveSequenceBand - 1));
                    while (sequence is not null)
                    {
                        int stepFrame = TacticalArithmetic.Add(engine.StrategicMap.Frame, right: ActionFrame, procedure: "TTacticalCombatUnitHS.Show");
                        index = sequence.GetFrameIndex(stepFrame, offset: FrameFixtureInputs.AnimationOffset(this));
                        ShowSequenceImage(sequence, imageLibrary: sequence.ImageLibrary, index: index, pixelXSurface, pixelYSurface, shiftX: 0, shiftY: flyingOffset, lockedSurface: lockedSurface);
                        sequence = sequence.Next;
                    }

                    break;
                case SpriteAction.RoundAttack:
                case SpriteAction.RoundAttackHit:
                    sequence = engine.GamePack.ImageSequences.ItemOrNull(Direction + 15);
                    while (sequence is not null)
                    {
                        index = sequence.GetUnloopedFrameIndex(ActionFrame);
                        if (index != -1)
                        {
                            CustomImageLibrary imageLibrary = sequence.ImageLibrary;
                            if (sequence.Layer == 0)
                            {
                                // The unit shows the nearest earlier picture that its own attack has.
                                imageLibrary = UnitGraphicsResource.Sequences.ImageSequences[Direction + (UnitSheet.MeleeSequenceBand - 1)].ImageLibrary;
                                while (index > 0 && !imageLibrary.ImageExist(index))
                                {
                                    index--;
                                }
                            }

                            ShowSequenceImage(sequence, imageLibrary: imageLibrary, index: index, pixelXSurface, pixelYSurface, shiftX: 16, shiftY: flyingOffset + 16, lockedSurface: lockedSurface);
                        }

                        sequence = sequence.Next;
                    }

                    break;
                case SpriteAction.Killed:
                default:
                    break;
            }

            if (Unit.Troop.UnitStatus.Contains(UnitStatuses.Enchanted))
            {
                int glowY = TacticalArithmetic.Add(pixelYSurface, right: flyingOffset + 18, procedure: "TTacticalCombatUnitHS.Show");
                int glowX = TacticalArithmetic.Add(pixelXSurface, right: 16, procedure: "TTacticalCombatUnitHS.Show");
                engine.GamePack.ImageSequences.ShowLooped(70, glowX, glowY, engine.StrategicMap.Frame, lockedSurface);
            }

            foreach (AbilityId statusAbility in StatusAbilities)
            {
                if (Unit.GetAbilityEnabled(statusAbility))
                {
                    sequence = engine.GamePack.AbilityControl[statusAbility].ImageSequences.ItemOrNull(0);
                    while (sequence is not null)
                    {
                        index = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                        ShowSequenceImage(sequence, imageLibrary: sequence.ImageLibrary, index: index, pixelXSurface, pixelYSurface, shiftX: 15, shiftY: flyingOffset + 10, lockedSurface: lockedSurface);
                        sequence = sequence.Next;
                    }
                }
            }

            if (!IsSelected || (engine.CombatMap.Frame & SelectionBlinkMask) != SelectionBlinkMask)
            {
                // The flag moves while the unit of the seated player still has move points.
                int flagIndex = Unit.MovePoints == 0 || Unit.CombatPlayer != engine.CombatMap.SeatedCombatPlayer ? 70 : _moveIndicator + 69;
                int flagY = TacticalArithmetic.Subtract(pixelYSurface, right: 12, procedure: "TTacticalCombatUnitHS.Show");
                int flagX = TacticalArithmetic.Subtract(pixelXSurface, right: 5, procedure: "TTacticalCombatUnitHS.Show");
                CustomImageLibrary? flags = race == PlayerStructure.IndependentFlag ? engine.GamePack.FlagControl.Flags : engine.GamePack.RaceResources.GetRaceResource(race).ImageLibrary;
                ImageDraw.Required(flags, index: flagIndex).Show(flagX, flagY, lockedSurface);

                // The clip rectangle cuts the health bar to the part that the unit still has.
                lockedSurfaceLocal = lockedSurface;
                int barWidth = Unit.HitPoints * 10 / Unit.Hits;
                if (barWidth == 0)
                {
                    barWidth = 1;
                }

                int barX = TacticalArithmetic.Subtract(pixelXSurface, right: 4, procedure: "TTacticalCombatUnitHS.Show");
                int barRight = TacticalArithmetic.Add(barX, right: barWidth, procedure: "TTacticalCombatUnitHS.Show");
                if (barRight < lockedSurfaceLocal.ClipRectangle.Right)
                {
                    Rect clipRectangle = lockedSurfaceLocal.ClipRectangle;
                    clipRectangle.Right = barRight;
                    lockedSurfaceLocal.ClipRectangle = clipRectangle;
                }

                int barY = TacticalArithmetic.Subtract(pixelYSurface, right: 4, procedure: "TTacticalCombatUnitHS.Show");
                ImageDraw.Required(engine.GamePack.CombatImages, index: 1).ShowClipped(barX, barY, lockedSurface: lockedSurfaceLocal);
            }
        }
        catch (Exception error)
        {
            // A checked overflow keeps its warning. The blit that did not run stays skipped (deviations.md section 130).
            if (error is TacticalArithmeticOverflowException)
            {
                HostLog.Warning(RtlHost.Logger, text: error.Message);
            }
            else if (!DrawFault.Record(error, itemKind: nameof(TacticalBattleUnitHexSprite)))
            {
                throw;
            }
        }
    }

    // Shows one image of a sequence. An index of -1 is a frame without an image.
    private static void ShowSequenceImage(ImageSequence sequence, CustomImageLibrary imageLibrary, int index, int x, int y, int shiftX, int shiftY, in LockedSurface lockedSurface)
    {
        if (index != -1)
        {
            int imageY = TacticalArithmetic.Add(TacticalArithmetic.Add(y, right: sequence.OffsetY, procedure: "TTacticalCombatUnitHS.Show"), right: shiftY, procedure: "TTacticalCombatUnitHS.Show");
            int imageX = TacticalArithmetic.Add(TacticalArithmetic.Add(x, right: sequence.OffsetX, procedure: "TTacticalCombatUnitHS.Show"), right: shiftX, procedure: "TTacticalCombatUnitHS.Show");
            ImageDraw.Required(imageLibrary, index: index).Show(imageX, imageY, lockedSurface);
        }
    }

    public override void ShowShadow(int x, int y, in LockedSurface lockedSurface)
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        x = TacticalArithmetic.Add(TacticalArithmetic.Subtract(pixelX, right: x, procedure: "TTacticalCombatUnitHS.ShowShadow"), right: OffsetX, procedure: "TTacticalCombatUnitHS.ShowShadow");
        y = TacticalArithmetic.Subtract(TacticalArithmetic.Subtract(pixelY, right: y, procedure: "TTacticalCombatUnitHS.ShowShadow"), right: CombatPictureRaise, procedure: "TTacticalCombatUnitHS.ShowShadow");
        // The shadow of a unit that an effect lifts stays on the ground.
        if (!Busy)
        {
            TacticalArithmetic.AddTo(ref y, amount: OffsetY, procedure: "TTacticalCombatUnitHS.ShowShadow");
        }

        if (MoveStep is { } step)
        {
            (int deltaX, int deltaY) = HexGeometry.HexNumberToPixel(Direction);
            int moveSteps = GetMoveSteps();
            float progress = (float)((double)step / moveSteps);
            TacticalArithmetic.AddTo(ref x, amount: Round((double)deltaX * progress), procedure: "TTacticalCombatUnitHS.ShowShadow");
            TacticalArithmetic.AddTo(ref y, amount: Round((double)deltaY * progress), procedure: "TTacticalCombatUnitHS.ShowShadow");
        }

        ImageSequence? sequence = UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.ShadowSequenceBand - 1));
        GameEngine engine = Engine;
        while (sequence is not null)
        {
            int index = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
            if (index != -1)
            {
                int shadowY = TacticalArithmetic.Add(y, right: sequence.OffsetY, procedure: "TTacticalCombatUnitHS.ShowShadow");
                int shadowX = TacticalArithmetic.Add(x, right: sequence.OffsetX, procedure: "TTacticalCombatUnitHS.ShowShadow");
                ImageDraw.Required(sequence.ImageLibrary, index: index).Show(shadowX, shadowY, lockedSurface);
            }

            sequence = sequence.Next;
        }
    }

    public void NewFrame(object? sender, EventArgs e)
    {
        if (ActionDone)
        {
            Action = SpriteAction.Move;
        }

        if (_moveIndicator == 0)
        {
            _moveIndicator = (PresentationRandom.Draw(MoveIndicatorPictureCount - 1) + 1).TruncateToInt16();
            _indicatorStep = 1;
        }
        else
        {
            _moveIndicator = (_moveIndicator + _indicatorStep).TruncateToInt16();
            if (_moveIndicator == 1)
            {
                _indicatorStep = 1;
            }
            else
            {
                if (_moveIndicator == MoveIndicatorPictureCount)
                {
                    _indicatorStep = -1;
                }
            }
        }

        ImageSequence? sequence;
        GameEngine engine = Engine;
        switch (Action)
        {
            case SpriteAction.StepUp:
                if (ActionFrame <= GetMoveSteps())
                {
                    SetStepOffset(ActionFrame);
                    ActionFrame += 2;
                }
                else
                {
                    (OffsetX, OffsetY) = HexGeometry.HexNumberToPixel(Direction);
                    OffsetX /= 2;
                    OffsetY /= 2;
                    ActionDone = true;
                }

                break;
            case SpriteAction.StepBack:
                if (ActionFrame <= GetMoveSteps())
                {
                    SetStepOffset(GetMoveSteps() - ActionFrame);
                    ActionFrame += 2;
                }
                else
                {
                    OffsetX = 0;
                    OffsetY = 0;
                    ActionDone = true;
                }

                break;
            case SpriteAction.MeleeHit:
            case SpriteAction.MeleeMiss:
            case SpriteAction.Ability:
                PlayActionFrame(UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.MeleeSequenceBand - 1)));
                break;
            case SpriteAction.BreathAttack:
                sequence = UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.MeleeSequenceBand - 1));
                if (sequence is not null)
                {
                    if (ActionFrame < TacticalArithmetic.Subtract(sequence.TotalSequenceFrames, right: 1, procedure: "TTacticalCombatUnitHS.NewFrame"))
                    {
                        AdvanceActionFrame();
                    }
                    else
                    {
                        ActionDone = true;
                    }
                }

                break;
            case SpriteAction.Hit:
                PlayActionFrame(UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.HitSequenceBand - 1)));
                break;
            case SpriteAction.RoundAttack:
            case SpriteAction.RoundAttackHit:
                PlayActionFrame(engine.GamePack.ImageSequences.ItemOrNull(Direction + 16));
                break;
            case SpriteAction.Move:
            case SpriteAction.Killed:
            case SpriteAction.Busy:
            case SpriteAction.FreeStruck:
            default:
                ActionFrame = -1;
                break;
        }

        switch (Action)
        {
            case SpriteAction.Move:
            case SpriteAction.StepUp:
            case SpriteAction.StepBack:
                if (MoveStep is not null)
                {
                    sequence = UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.MoveSequenceBand - 1));
                    if (sequence is not null && sequence.SpeedCount == sequence.SequenceSpeed && engine.CombatMap.PlaySounds)
                    {
                        int frameIndex = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                        _ = UnitGraphicsResource.SfxLibraries[UnitSheet.MoveSound].Find(frameIndex % 100)?.Play();
                    }
                }

                break;
            case SpriteAction.MeleeHit:
            case SpriteAction.MeleeMiss:
            case SpriteAction.Ability:
            case SpriteAction.BreathAttack:
                if (ActionFrame == 0 && engine.CombatMap.PlaySounds)
                {
                    if (SelectedAbility > -1)
                    {
                        if (SelectedAbility == AbilityId.SpellCasting.Value)
                        {
                            if (CombatKind.Resolve(AbilityId.SpellCasting, spell: SpellId.FromRawOrNull(SelectedSpell), engine: engine).PlayActionCastSound && SpellId.FromRawOrNull(SelectedSpell) is SpellId selectedSpell)
                            {
                                _ = engine.GamePack.SpellControl[selectedSpell].CastSounds.Play(0);
                            }
                        }
                        else
                        {
                            _ = engine.GamePack.AbilityControl[AbilityId.FromInt32(SelectedAbility)].SfxLibrary.Play(0);
                        }
                    }
                    else
                    {
                        _ = UnitGraphicsResource.SfxLibraries[UnitSheet.MeleeSound].Play(Action == SpriteAction.MeleeMiss ? 1 : 0);
                    }
                }

                break;
            case SpriteAction.Hit:
            case SpriteAction.Killed:
                if (ActionFrame == 0 && engine.CombatMap.PlaySounds)
                {
                    _ = (Action == SpriteAction.Hit ? UnitGraphicsResource.SfxLibraries[UnitSheet.HitSound] : UnitGraphicsResource.SfxLibraries[UnitSheet.DeathSound]).Play(0);
                }

                break;
            case SpriteAction.RoundAttack:
            case SpriteAction.RoundAttackHit:
                if (ActionFrame < TacticalTables.RangedAttackDirection.Length && engine.CombatMap.PlaySounds && TacticalTables.RangedAttackDirection[ActionFrame] > 0)
                {
                    _ = UnitGraphicsResource.SfxLibraries[UnitSheet.MeleeSound].Play(Action == SpriteAction.RoundAttack ? 1 : 0);
                }

                break;
            case SpriteAction.Busy:
            case SpriteAction.FreeStruck:
            default:
                break;
        }
    }

    // A step goes half the way to the next hex. The unit stands this many of its steps on that way.
    private void SetStepOffset(int stepCount)
    {
        (OffsetX, OffsetY) = HexGeometry.HexNumberToPixel(Direction);
        int fullStepCount = GetMoveSteps() * 2;
        OffsetX = TacticalArithmetic.Multiply(stepCount, right: OffsetX, procedure: "TTacticalCombatUnitHS.NewFrame") / fullStepCount;
        OffsetY = TacticalArithmetic.Multiply(stepCount, right: OffsetY, procedure: "TTacticalCombatUnitHS.NewFrame") / fullStepCount;
    }

    // The frame keeps the wrapped value before the overflow leaves, as in the original.
    private void AdvanceActionFrame()
    {
        int heldFrame = ActionFrame;
        ActionFrame = TacticalArithmetic.WrappedInt16Add(heldFrame, amount: 1);
        TacticalArithmetic.AddInt16(heldFrame, amount: 1, procedure: "TTacticalCombatUnitHS.NewFrame");
    }

    // The action is done on the last frame of its sequence.
    private void PlayActionFrame(ImageSequence? sequence)
    {
        if (sequence is null)
        {
            return;
        }

        AdvanceActionFrame();
        int lastFrame = TacticalArithmetic.Subtract(sequence.TotalSequenceFrames, right: 1, procedure: "TTacticalCombatUnitHS.NewFrame");
        if (ActionFrame >= lastFrame)
        {
            ActionFrame = lastFrame.TruncateToInt16();
            ActionDone = true;
        }
    }
}
