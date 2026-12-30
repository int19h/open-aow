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

            (int x, int y) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
            int difference = TacticalArithmetic.Subtract(x, right: pixelXSurface, procedure: "TTacticalCombatUnitHS.Show");
            int sum = TacticalArithmetic.Add(difference, right: OffsetX, procedure: "TTacticalCombatUnitHS.Show");
            pixelXSurface = sum;
            int difference2 = TacticalArithmetic.Subtract(y, right: pixelYSurface, procedure: "TTacticalCombatUnitHS.Show");
            int difference3 = TacticalArithmetic.Subtract(difference2, right: CombatPictureRaise, procedure: "TTacticalCombatUnitHS.Show");
            int sum2 = TacticalArithmetic.Add(difference3, right: OffsetY, procedure: "TTacticalCombatUnitHS.Show");
            pixelYSurface = sum2;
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

            int hexX;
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
                    int yhx = HexY;
                    (hexX, int hexY) = HexGeometry.CenterHexNumberToHex(HexX, yhx, hexNumber: Direction);
                    CombatMap combatMap = engine.CombatMap;
                    CityWall? nextWall = combatMap.MapContainer.MapLevels[0].Field[hexX, hexY].FindOwnedChild<CityWall>(CityWall.ClassId) ?? combatMap.MapContainer.MapLevels[0].Field[hexX, hexY].FindOwnedChild(CityWallDoor.ClassId) as CityWall;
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
                                int moveSteps2 = GetMoveSteps();
                                int moveSteps3 = GetMoveSteps();
                                int difference4 = TacticalArithmetic.Subtract(moveSteps2, right: step, procedure: "TTacticalCombatUnitHS.Show");
                                int product = TacticalArithmetic.Multiply(difference4, right: HexGeometry.RowPixels, procedure: "TTacticalCombatUnitHS.Show");
                                TacticalArithmetic.SubtractFrom(ref pixelYSurface, amount: product / moveSteps3, procedure: "TTacticalCombatUnitHS.Show");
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
                                int moveSteps2 = GetMoveSteps();
                                TacticalArithmetic.SubtractFrom(ref pixelYSurface, amount: step * HexGeometry.RowPixels / moveSteps2, procedure: "TTacticalCombatUnitHS.Show");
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
                        int moveSteps = GetMoveSteps();
                        double progress = (double)moveStep / moveSteps;
                        TacticalArithmetic.AddTo(ref pixelXSurface, amount: Round(deltaX * progress), procedure: "TTacticalCombatUnitHS.Show");
                        TacticalArithmetic.AddTo(ref pixelYSurface, amount: Round(deltaY * progress), procedure: "TTacticalCombatUnitHS.Show");
                        int sum3 = TacticalArithmetic.Add(Direction, right: UnitSheet.MoveSequenceBand - 1, procedure: "TTacticalCombatUnitHS.Show");
                        sequence = UnitGraphicsResource.Sequences.ItemOrNull(sum3);
                    }
                    else
                    {
                        int difference5 = TacticalArithmetic.Subtract(Direction, right: 1, procedure: "TTacticalCombatUnitHS.Show");
                        sequence = UnitGraphicsResource.Sequences.ItemOrNull(difference5);
                    }

                    while (sequence is not null)
                    {
                        index = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                        if (index != -1)
                        {
                            int sum5 = TacticalArithmetic.Add(pixelYSurface, right: sequence.OffsetY, procedure: "TTacticalCombatUnitHS.Show");
                            int sum6 = TacticalArithmetic.Add(sum5, right: flyingOffset, procedure: "TTacticalCombatUnitHS.Show");
                            int sum4 = TacticalArithmetic.Add(pixelXSurface, right: sequence.OffsetX, procedure: "TTacticalCombatUnitHS.Show");
                            ImageDraw.Required(sequence.ImageLibrary, index: index).Show(sum4, sum6, lockedSurface);
                        }

                        sequence = sequence.Next;
                    }

                    break;
                case SpriteAction.MeleeHit:
                case SpriteAction.MeleeMiss:
                case SpriteAction.Ability:
                case SpriteAction.BreathAttack:
                    int sum7 = TacticalArithmetic.Add(Direction, right: UnitSheet.MeleeSequenceBand - 1, procedure: "TTacticalCombatUnitHS.Show");
                    sequence = UnitGraphicsResource.Sequences.ItemOrNull(sum7);
                    if (sequence is not null)
                    {
                        while (sequence is not null)
                        {
                            index = sequence.GetUnloopedFrameIndex(ActionFrame);
                            if (index != -1)
                            {
                                int sum9 = TacticalArithmetic.Add(pixelYSurface, right: sequence.OffsetY, procedure: "TTacticalCombatUnitHS.Show");
                                int sum10 = TacticalArithmetic.Add(sum9, right: flyingOffset, procedure: "TTacticalCombatUnitHS.Show");
                                int sum8 = TacticalArithmetic.Add(pixelXSurface, right: sequence.OffsetX, procedure: "TTacticalCombatUnitHS.Show");
                                ImageDraw.Required(sequence.ImageLibrary, index: index).Show(sum8, sum10, lockedSurface);
                            }

                            sequence = sequence.Next;
                        }
                    }

                    break;
                case SpriteAction.Hit:
                    int sum11 = TacticalArithmetic.Add(Direction, right: UnitSheet.HitSequenceBand - 1, procedure: "TTacticalCombatUnitHS.Show");
                    sequence = UnitGraphicsResource.Sequences.ItemOrNull(sum11);
                    if (sequence is not null)
                    {
                        while (sequence is not null)
                        {
                            index = sequence.GetUnloopedFrameIndex(ActionFrame);
                            if (index != -1)
                            {
                                int sum13 = TacticalArithmetic.Add(pixelYSurface, right: sequence.OffsetY, procedure: "TTacticalCombatUnitHS.Show");
                                int sum14 = TacticalArithmetic.Add(sum13, right: flyingOffset, procedure: "TTacticalCombatUnitHS.Show");
                                int sum12 = TacticalArithmetic.Add(pixelXSurface, right: sequence.OffsetX, procedure: "TTacticalCombatUnitHS.Show");
                                ImageDraw.Required(sequence.ImageLibrary, index: index).Show(sum12, sum14, lockedSurface);
                            }

                            sequence = sequence.Next;
                        }
                    }

                    break;
                case SpriteAction.StepUp:
                case SpriteAction.StepBack:
                    int sum15 = TacticalArithmetic.Add(Direction, right: UnitSheet.MoveSequenceBand - 1, procedure: "TTacticalCombatUnitHS.Show");
                    sequence = UnitGraphicsResource.Sequences.ItemOrNull(sum15);
                    if (sequence is not null)
                    {
                        while (sequence is not null)
                        {
                            int sum16 = TacticalArithmetic.Add(engine.StrategicMap.Frame, right: ActionFrame, procedure: "TTacticalCombatUnitHS.Show");
                            index = sequence.GetFrameIndex(sum16, offset: FrameFixtureInputs.AnimationOffset(this));
                            if (index != -1)
                            {
                                int sum18 = TacticalArithmetic.Add(pixelYSurface, right: sequence.OffsetY, procedure: "TTacticalCombatUnitHS.Show");
                                int sum19 = TacticalArithmetic.Add(sum18, right: flyingOffset, procedure: "TTacticalCombatUnitHS.Show");
                                int sum17 = TacticalArithmetic.Add(pixelXSurface, right: sequence.OffsetX, procedure: "TTacticalCombatUnitHS.Show");
                                ImageDraw.Required(sequence.ImageLibrary, index: index).Show(sum17, sum19, lockedSurface);
                            }

                            sequence = sequence.Next;
                        }
                    }

                    break;
                case SpriteAction.RoundAttack:
                case SpriteAction.RoundAttackHit:
                    int sum20 = TacticalArithmetic.Add(Direction, right: 15, procedure: "TTacticalCombatUnitHS.Show");
                    sequence = engine.GamePack.ImageSequences.ItemOrNull(sum20);
                    if (sequence is not null)
                    {
                        while (sequence is not null)
                        {
                            index = sequence.GetUnloopedFrameIndex(ActionFrame);
                            if (index != -1)
                            {
                                if (sequence.Layer == 0)
                                {
                                    int sum21 = TacticalArithmetic.Add(Direction, right: UnitSheet.MeleeSequenceBand - 1, procedure: "TTacticalCombatUnitHS.Show");
                                    while (index > 0 && !UnitGraphicsResource.Sequences.ImageSequences[sum21].ImageLibrary.ImageExist(index))
                                    {
                                        TacticalArithmetic.SubtractFrom(ref index, amount: 1, procedure: "TTacticalCombatUnitHS.Show");
                                    }

                                    int sum22 = TacticalArithmetic.Add(Direction, right: UnitSheet.MeleeSequenceBand - 1, procedure: "TTacticalCombatUnitHS.Show");
                                    int sum25 = TacticalArithmetic.Add(pixelYSurface, right: flyingOffset, procedure: "TTacticalCombatUnitHS.Show");
                                    int sum26 = TacticalArithmetic.Add(sum25, right: sequence.OffsetY, procedure: "TTacticalCombatUnitHS.Show");
                                    int sum27 = TacticalArithmetic.Add(sum26, right: 16, procedure: "TTacticalCombatUnitHS.Show");
                                    int sum23 = TacticalArithmetic.Add(pixelXSurface, right: sequence.OffsetX, procedure: "TTacticalCombatUnitHS.Show");
                                    int sum24 = TacticalArithmetic.Add(sum23, right: 16, procedure: "TTacticalCombatUnitHS.Show");
                                    ImageDraw.Required(UnitGraphicsResource.Sequences.ImageSequences[sum22].ImageLibrary, index: index).Show(sum24, sum27, lockedSurface);
                                }
                                else
                                {
                                    int sum30 = TacticalArithmetic.Add(pixelYSurface, right: sequence.OffsetY, procedure: "TTacticalCombatUnitHS.Show");
                                    int sum31 = TacticalArithmetic.Add(sum30, right: flyingOffset, procedure: "TTacticalCombatUnitHS.Show");
                                    int sum32 = TacticalArithmetic.Add(sum31, right: 16, procedure: "TTacticalCombatUnitHS.Show");
                                    int sum28 = TacticalArithmetic.Add(pixelXSurface, right: sequence.OffsetX, procedure: "TTacticalCombatUnitHS.Show");
                                    int sum29 = TacticalArithmetic.Add(sum28, right: 16, procedure: "TTacticalCombatUnitHS.Show");
                                    ImageDraw.Required(sequence.ImageLibrary, index: index).Show(sum29, sum32, lockedSurface);
                                }
                            }

                            sequence = sequence.Next;
                        }
                    }

                    break;
                case SpriteAction.Killed:
                default:
                    break;
            }

            if (Unit.Troop.UnitStatus.Contains(UnitStatuses.Enchanted))
            {
                int sum34 = TacticalArithmetic.Add(pixelYSurface, right: 18, procedure: "TTacticalCombatUnitHS.Show");
                int sum35 = TacticalArithmetic.Add(sum34, right: flyingOffset, procedure: "TTacticalCombatUnitHS.Show");
                int sum33 = TacticalArithmetic.Add(pixelXSurface, right: 16, procedure: "TTacticalCombatUnitHS.Show");
                engine.GamePack.ImageSequences.ShowLooped(70, sum33, sum35, engine.StrategicMap.Frame, lockedSurface);
            }

            hexX = 0;
            for (; hexX <= 13; hexX += 1)
            {
                if (Unit.GetAbilityEnabled(StatusAbilities[hexX]))
                {
                    sequence = engine.GamePack.AbilityControl[StatusAbilities[hexX]].ImageSequences.ItemOrNull(0);
                    while (sequence is not null)
                    {
                        index = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                        if (index != -1)
                        {
                            int sum38 = TacticalArithmetic.Add(pixelYSurface, right: sequence.OffsetY, procedure: "TTacticalCombatUnitHS.Show");
                            int sum39 = TacticalArithmetic.Add(sum38, right: 10, procedure: "TTacticalCombatUnitHS.Show");
                            int sum40 = TacticalArithmetic.Add(sum39, right: flyingOffset, procedure: "TTacticalCombatUnitHS.Show");
                            int sum36 = TacticalArithmetic.Add(pixelXSurface, right: sequence.OffsetX, procedure: "TTacticalCombatUnitHS.Show");
                            int sum37 = TacticalArithmetic.Add(sum36, right: 15, procedure: "TTacticalCombatUnitHS.Show");
                            ImageDraw.Required(sequence.ImageLibrary, index: index).Show(sum37, sum40, lockedSurface);
                        }

                        sequence = sequence.Next;
                    }
                }
            }

            if (!IsSelected || (engine.CombatMap.Frame & SelectionBlinkMask) != SelectionBlinkMask)
            {
                if (race == PlayerStructure.IndependentFlag)
                {
                    if (Unit.MovePoints == 0 || Unit.CombatPlayer != engine.CombatMap.SeatedCombatPlayer)
                    {
                        int difference7 = TacticalArithmetic.Subtract(pixelYSurface, right: 12, procedure: "TTacticalCombatUnitHS.Show");
                        int difference6 = TacticalArithmetic.Subtract(pixelXSurface, right: 5, procedure: "TTacticalCombatUnitHS.Show");
                        ImageDraw.Required(engine.GamePack.FlagControl.Flags, index: 70).Show(difference6, difference7, lockedSurface);
                    }
                    else
                    {
                        int difference9 = TacticalArithmetic.Subtract(pixelYSurface, right: 12, procedure: "TTacticalCombatUnitHS.Show");
                        int difference8 = TacticalArithmetic.Subtract(pixelXSurface, right: 5, procedure: "TTacticalCombatUnitHS.Show");
                        ImageDraw.Required(engine.GamePack.FlagControl.Flags, index: _moveIndicator + 69).Show(difference8, difference9, lockedSurface);
                    }
                }
                else
                {
                    if (Unit.MovePoints == 0 || Unit.CombatPlayer != engine.CombatMap.SeatedCombatPlayer)
                    {
                        int difference11 = TacticalArithmetic.Subtract(pixelYSurface, right: 12, procedure: "TTacticalCombatUnitHS.Show");
                        int difference10 = TacticalArithmetic.Subtract(pixelXSurface, right: 5, procedure: "TTacticalCombatUnitHS.Show");
                        ImageDraw.Required(engine.GamePack.RaceResources.GetRaceResource(race).ImageLibrary, index: 70).Show(difference10, difference11, lockedSurface);
                    }
                    else
                    {
                        int difference13 = TacticalArithmetic.Subtract(pixelYSurface, right: 12, procedure: "TTacticalCombatUnitHS.Show");
                        int difference12 = TacticalArithmetic.Subtract(pixelXSurface, right: 5, procedure: "TTacticalCombatUnitHS.Show");
                        ImageDraw.Required(engine.GamePack.RaceResources.GetRaceResource(race).ImageLibrary, index: _moveIndicator + 69).Show(difference12, difference13, lockedSurface);
                    }
                }

                lockedSurfaceLocal = lockedSurface;
                hexX = Unit.HitPoints * 10 / Unit.Hits;
                if (hexX == 0)
                {
                    hexX = 1;
                }

                int difference14 = TacticalArithmetic.Subtract(pixelXSurface, right: 4, procedure: "TTacticalCombatUnitHS.Show");
                int sum41 = TacticalArithmetic.Add(difference14, right: hexX, procedure: "TTacticalCombatUnitHS.Show");
                if (sum41 < lockedSurfaceLocal.ClipRectangle.Right)
                {
                    Rect clipRectangle = lockedSurfaceLocal.ClipRectangle;
                    int difference15 = TacticalArithmetic.Subtract(pixelXSurface, right: 4, procedure: "TTacticalCombatUnitHS.Show");
                    int sum42 = TacticalArithmetic.Add(difference15, right: hexX, procedure: "TTacticalCombatUnitHS.Show");
                    clipRectangle.Right = sum42;
                    lockedSurfaceLocal.ClipRectangle = clipRectangle;
                }

                int difference17 = TacticalArithmetic.Subtract(pixelYSurface, right: 4, procedure: "TTacticalCombatUnitHS.Show");
                int difference16 = TacticalArithmetic.Subtract(pixelXSurface, right: 4, procedure: "TTacticalCombatUnitHS.Show");
                ImageDraw.Required(engine.GamePack.CombatImages, index: 1).ShowClipped(difference16, difference17, lockedSurface: lockedSurfaceLocal);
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

    public override void ShowShadow(int x, int y, in LockedSurface lockedSurface)
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        int difference18 = TacticalArithmetic.Subtract(pixelX, right: x, procedure: "TTacticalCombatUnitHS.ShowShadow");
        int sum43 = TacticalArithmetic.Add(difference18, right: OffsetX, procedure: "TTacticalCombatUnitHS.ShowShadow");
        x = sum43;
        if (Busy)
        {
            int difference19 = TacticalArithmetic.Subtract(pixelY, right: y, procedure: "TTacticalCombatUnitHS.ShowShadow");
            int difference20 = TacticalArithmetic.Subtract(difference19, right: CombatPictureRaise, procedure: "TTacticalCombatUnitHS.ShowShadow");
            y = difference20;
        }
        else
        {
            int difference21 = TacticalArithmetic.Subtract(pixelY, right: y, procedure: "TTacticalCombatUnitHS.ShowShadow");
            int difference22 = TacticalArithmetic.Subtract(difference21, right: CombatPictureRaise, procedure: "TTacticalCombatUnitHS.ShowShadow");
            int sum44 = TacticalArithmetic.Add(difference22, right: OffsetY, procedure: "TTacticalCombatUnitHS.ShowShadow");
            y = sum44;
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
                int sum46 = TacticalArithmetic.Add(y, right: sequence.OffsetY, procedure: "TTacticalCombatUnitHS.ShowShadow");
                int sum45 = TacticalArithmetic.Add(x, right: sequence.OffsetX, procedure: "TTacticalCombatUnitHS.ShowShadow");
                ImageDraw.Required(sequence.ImageLibrary, index: index).Show(sum45, sum46, lockedSurface);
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
            _moveIndicator = (PresentationRandom.Draw(HexGeometry.NeighborCount - 1) + 1).TruncateToInt16();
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
                if (_moveIndicator == HexGeometry.NeighborCount)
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
                int moveSteps = GetMoveSteps();
                if (ActionFrame <= moveSteps)
                {
                    (OffsetX, OffsetY) = HexGeometry.HexNumberToPixel(Direction);
                    int moveSteps2 = GetMoveSteps();
                    int product3 = TacticalArithmetic.Multiply(moveSteps2, right: 2, procedure: "TTacticalCombatUnitHS.NewFrame");
                    int product2 = TacticalArithmetic.Multiply(ActionFrame, right: OffsetX, procedure: "TTacticalCombatUnitHS.NewFrame");
                    OffsetX = product2 / product3;
                    int moveSteps3 = GetMoveSteps();
                    int product5 = TacticalArithmetic.Multiply(moveSteps3, right: 2, procedure: "TTacticalCombatUnitHS.NewFrame");
                    int product4 = TacticalArithmetic.Multiply(ActionFrame, right: OffsetY, procedure: "TTacticalCombatUnitHS.NewFrame");
                    OffsetY = product4 / product5;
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
                int moveSteps4 = GetMoveSteps();
                if (ActionFrame <= moveSteps4)
                {
                    (OffsetX, OffsetY) = HexGeometry.HexNumberToPixel(Direction);
                    int moveSteps2 = GetMoveSteps();
                    int moveSteps3 = GetMoveSteps();
                    int difference23 = TacticalArithmetic.Subtract(moveSteps2, right: ActionFrame, procedure: "TTacticalCombatUnitHS.NewFrame");
                    int product6 = TacticalArithmetic.Multiply(difference23, right: OffsetX, procedure: "TTacticalCombatUnitHS.NewFrame");
                    int product7 = TacticalArithmetic.Multiply(moveSteps3, right: 2, procedure: "TTacticalCombatUnitHS.NewFrame");
                    OffsetX = product6 / product7;
                    int moveSteps5 = GetMoveSteps();
                    int moveSteps6 = GetMoveSteps();
                    int difference24 = TacticalArithmetic.Subtract(moveSteps5, right: ActionFrame, procedure: "TTacticalCombatUnitHS.NewFrame");
                    int product8 = TacticalArithmetic.Multiply(difference24, right: OffsetY, procedure: "TTacticalCombatUnitHS.NewFrame");
                    int product9 = TacticalArithmetic.Multiply(moveSteps6, right: 2, procedure: "TTacticalCombatUnitHS.NewFrame");
                    OffsetY = product8 / product9;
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
                sequence = UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.MeleeSequenceBand - 1));
                if (sequence is not null)
                {
                    {
                        int heldFrame = ActionFrame;
                        ActionFrame = TacticalArithmetic.WrappedInt16Add(heldFrame, amount: 1);
                        TacticalArithmetic.AddInt16(heldFrame, amount: 1, procedure: "TTacticalCombatUnitHS.NewFrame");
                    }

                    int totalSequenceFrames = sequence.TotalSequenceFrames;
                    int difference25 = TacticalArithmetic.Subtract(totalSequenceFrames, right: 1, procedure: "TTacticalCombatUnitHS.NewFrame");
                    if (ActionFrame >= difference25)
                    {
                        int difference26 = TacticalArithmetic.Subtract(sequence.TotalSequenceFrames, right: 1, procedure: "TTacticalCombatUnitHS.NewFrame");
                        ActionFrame = difference26.TruncateToInt16();
                        ActionDone = true;
                    }
                }

                break;
            case SpriteAction.BreathAttack:
                sequence = UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.MeleeSequenceBand - 1));
                if (sequence is not null)
                {
                    int totalSequenceFrames = sequence.TotalSequenceFrames;
                    int difference27 = TacticalArithmetic.Subtract(totalSequenceFrames, right: 1, procedure: "TTacticalCombatUnitHS.NewFrame");
                    if (ActionFrame < difference27)
                    {
                        int heldFrame = ActionFrame;
                        ActionFrame = TacticalArithmetic.WrappedInt16Add(heldFrame, amount: 1);
                        TacticalArithmetic.AddInt16(heldFrame, amount: 1, procedure: "TTacticalCombatUnitHS.NewFrame");
                    }
                    else
                    {
                        ActionDone = true;
                    }
                }

                break;
            case SpriteAction.Hit:
                sequence = UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.HitSequenceBand - 1));
                if (sequence is not null)
                {
                    {
                        int heldFrame = ActionFrame;
                        ActionFrame = TacticalArithmetic.WrappedInt16Add(heldFrame, amount: 1);
                        TacticalArithmetic.AddInt16(heldFrame, amount: 1, procedure: "TTacticalCombatUnitHS.NewFrame");
                    }

                    int totalSequenceFrames = sequence.TotalSequenceFrames;
                    int difference28 = TacticalArithmetic.Subtract(totalSequenceFrames, right: 1, procedure: "TTacticalCombatUnitHS.NewFrame");
                    if (ActionFrame >= difference28)
                    {
                        int difference29 = TacticalArithmetic.Subtract(sequence.TotalSequenceFrames, right: 1, procedure: "TTacticalCombatUnitHS.NewFrame");
                        ActionFrame = difference29.TruncateToInt16();
                        ActionDone = true;
                    }
                }

                break;
            case SpriteAction.RoundAttack:
            case SpriteAction.RoundAttackHit:
                sequence = engine.GamePack.ImageSequences.ItemOrNull(Direction + 16);
                if (sequence is not null)
                {
                    {
                        int heldFrame = ActionFrame;
                        ActionFrame = TacticalArithmetic.WrappedInt16Add(heldFrame, amount: 1);
                        TacticalArithmetic.AddInt16(heldFrame, amount: 1, procedure: "TTacticalCombatUnitHS.NewFrame");
                    }

                    int totalSequenceFrames = sequence.TotalSequenceFrames;
                    int difference30 = TacticalArithmetic.Subtract(totalSequenceFrames, right: 1, procedure: "TTacticalCombatUnitHS.NewFrame");
                    if (ActionFrame >= difference30)
                    {
                        int difference31 = TacticalArithmetic.Subtract(sequence.TotalSequenceFrames, right: 1, procedure: "TTacticalCombatUnitHS.NewFrame");
                        ActionFrame = difference31.TruncateToInt16();
                        ActionDone = true;
                    }
                }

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
}
