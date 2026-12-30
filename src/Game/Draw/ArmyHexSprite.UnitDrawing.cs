using Aow.Engine.Collections;
using Aow.Game.Audio;
using Aow.Game.Draw.Images;
using Aow.Game.Host;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Rtl;
using static Aow.Rtl.DelphiAssert;
using static Aow.Rtl.DelphiRounding;
using UnitSheet = Aow.Game.Units.UnitGraphicsResource;

namespace Aow.Game.Draw;

public partial class ArmyHexSprite
{
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        GameEngine engine = Engine;
        if (Owner.FogCount != 0 || !engine.StrategicMap.FogEnabled)
        {
            if (Direction >= UnitGraphicsResource.Sequences.Count)
            {
                Assert(false, message: "Invalid Unit Index", file: @"D:\AoWDev\AoWE\inc\Army.PAS", line: 67_561);
            }

            (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
            pixelXSurface = pixelX - pixelXSurface;
            pixelYSurface = pixelY - pixelYSurface;
            ImageSequence? sequence;
            if (MoveStep is { } step)
            {
                (int deltaX, int deltaY) = HexGeometry.HexNumberToPixel(Direction);
                if ((Status & InstantMoveFlag) == 0)
                {
                    double part = (double)step / MoveSteps;
                    pixelXSurface += Round((double)part * deltaX);
                    pixelYSurface += Round((double)part * deltaY);
                }

                sequence = (Status & PauseMoveFlag) == 0
                    ? Direction == 0 ? UnitGraphicsResource.Sequences.ItemOrNull(UnitSheet.MoveSequenceBand + UnitSheet.UnfacedDirection - 1) : UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.MoveSequenceBand - 1))
                    : Direction == 0 ? UnitGraphicsResource.Sequences[UnitSheet.UnfacedDirection - 1] : UnitGraphicsResource.Sequences[Direction - 1];
            }
            else
            {
                sequence = Direction == 0 ? UnitGraphicsResource.Sequences[UnitSheet.UnfacedDirection - 1] : UnitGraphicsResource.Sequences[Direction - 1];
            }

            int frame;
            if (!Army.Status.Contains(ArmyStatuses.Concealed))
            {
                StrategicMap strategicMap = engine.StrategicMap;
                if (strategicMap.Status.Contains(HexSpriteMapStatuses.Editting) || strategicMap.SeatedPlayer != Army.Player || Army.Units.Count != Army.ConcealedUnitsCount())
                {
                    while (sequence is not null)
                    {
                        frame = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                        if (frame != -1)
                        {
                            ImageDraw.Required(sequence.ImageLibrary, index: frame).Show(pixelXSurface + sequence.OffsetX, pixelYSurface + sequence.OffsetY + _unitYOffset, lockedSurface);
                        }

                        sequence = sequence.Next;
                    }

                    ShowEnchantments(pixelXSurface, pixelYSurface + _unitYOffset, lockedSurface);
                    if (!Army.Status.Contains(ArmyStatuses.Selected) || (engine.StrategicMap.Frame & SelectionBlinkMask) != SelectionBlinkMask)
                    {
                        if (FlagId == PlayerStructure.IndependentFlag)
                        {
                            int count = Army.Units.Count;
                            ImageDraw.Required(engine.GamePack.FlagControl.Flags, index: count + 39).Show(pixelXSurface - 5, pixelYSurface - 12, lockedSurface);
                        }
                        else
                        {
                            int count = Army.Units.Count;
                            ImageDraw.Required(engine.GamePack.RaceResources.GetRaceResource(FlagId).ImageLibrary, index: count + 29).Show(pixelXSurface - 5, pixelYSurface - 12, lockedSurface);
                            if (Army.Status.Contains(ArmyStatuses.ShowCrown))
                            {
                                ImageDraw.Required(engine.GamePack.FlagControl.Flags, index: FlagId + 80).Show(pixelXSurface - 5, pixelYSurface - 14, lockedSurface);
                            }
                        }
                    }
                }
                else
                {
                    while (sequence is not null)
                    {
                        frame = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                        if (frame != -1)
                        {
                            ImageDraw.Required(sequence.ImageLibrary, index: frame).Show(pixelXSurface + sequence.OffsetX, pixelYSurface + sequence.OffsetY + _unitYOffset, lockedSurface);
                        }

                        sequence = sequence.Next;
                    }

                    ShowEnchantments(pixelXSurface, pixelYSurface + _unitYOffset, lockedSurface);
                    if (Army.Status.Contains(ArmyStatuses.Selected))
                    {
                        if ((engine.StrategicMap.Frame & SelectionBlinkMask) != SelectionBlinkMask)
                        {
                            if (FlagId != PlayerStructure.IndependentFlag)
                            {
                                int count = Army.Units.Count;
                                ImageDraw.Required(engine.GamePack.RaceResources.GetRaceResource(FlagId).ImageLibrary, index: count + 29).ShowBlended(pixelXSurface - 5, pixelYSurface - 12, lockedSurface, table: GraphicsState.AlphaBlendTable.LookupTables[50]);
                                if (Army.Status.Contains(ArmyStatuses.ShowCrown))
                                {
                                    ImageDraw.Required(engine.GamePack.FlagControl.Flags, index: FlagId + 80).Show(pixelXSurface - 5, pixelYSurface - 14, lockedSurface);
                                }
                            }
                            else
                            {
                                int count = Army.Units.Count;
                                ImageDraw.Required(engine.GamePack.FlagControl.Flags, index: count + 39).ShowBlended(pixelXSurface - 5, pixelYSurface - 12, lockedSurface, table: GraphicsState.AlphaBlendTable.LookupTables[50]);
                            }
                        }
                    }
                    else
                    {
                        if (FlagId != PlayerStructure.IndependentFlag)
                        {
                            int count = Army.Units.Count;
                            ImageDraw.Required(engine.GamePack.RaceResources.GetRaceResource(FlagId).ImageLibrary, index: count + 29).ShowBlended(pixelXSurface - 5, pixelYSurface - 12, lockedSurface, table: GraphicsState.AlphaBlendTable.LookupTables[Math.Abs(((engine.StrategicMap.Frame << 2) % 60) - 30) + 40]);
                            if (Army.Status.Contains(ArmyStatuses.ShowCrown))
                            {
                                ImageDraw.Required(engine.GamePack.FlagControl.Flags, index: FlagId + 80).Show(pixelXSurface - 5, pixelYSurface - 14, lockedSurface);
                            }
                        }
                        else
                        {
                            int count = Army.Units.Count;
                            ImageDraw.Required(engine.GamePack.FlagControl.Flags, index: count + 39).ShowBlended(pixelXSurface - 5, pixelYSurface - 12, lockedSurface, table: GraphicsState.AlphaBlendTable.LookupTables[Math.Abs(((engine.StrategicMap.Frame << 2) % 60) - 30) + 40]);
                        }
                    }
                }
            }
            else
            {
                if (!Army.Status.Contains(ArmyStatuses.FullyConcealed))
                {
                    while (sequence is not null)
                    {
                        frame = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                        if (frame != -1)
                        {
                            ImageDraw.Required(sequence.ImageLibrary, index: frame).Show(pixelXSurface + sequence.OffsetX, pixelYSurface + sequence.OffsetY + _unitYOffset, lockedSurface);
                        }

                        sequence = sequence.Next;
                    }

                    if (!Army.Status.Contains(ArmyStatuses.Selected) || (engine.StrategicMap.Frame & SelectionBlinkMask) != SelectionBlinkMask)
                    {
                        if (FlagId == PlayerStructure.IndependentFlag)
                        {
                            int count = Army.Units.Count;
                            int concealedUnitsCount = Army.ConcealedUnitsCount();
                            ImageDraw.Required(engine.GamePack.FlagControl.Flags, index: count - concealedUnitsCount + 39).Show(pixelXSurface - 5, pixelYSurface - 12, lockedSurface);
                        }
                        else
                        {
                            int count = Army.Units.Count;
                            int concealedUnitsCount = Army.ConcealedUnitsCount();
                            ImageDraw.Required(engine.GamePack.RaceResources.GetRaceResource(FlagId).ImageLibrary, index: count - concealedUnitsCount + 29).Show(pixelXSurface - 5, pixelYSurface - 12, lockedSurface);
                            if (Army.Status.Contains(ArmyStatuses.ShowCrown))
                            {
                                ImageDraw.Required(engine.GamePack.FlagControl.Flags, index: FlagId + 80).Show(pixelXSurface - 5, pixelYSurface - 14, lockedSurface);
                            }
                        }
                    }
                }
            }
        }
    }

    public override void ShowShadow(int x, int y, in LockedSurface lockedSurface)
    {
        GameEngine engine = Engine;
        if ((Owner.FogCount != 0 || !engine.StrategicMap.FogEnabled) && !Army.Status.Contains(ArmyStatuses.FullyConcealed))
        {
            (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
            x = pixelX - x;
            y = pixelY - y;
            if (MoveStep is { } step)
            {
                (int deltaX, int deltaY) = HexGeometry.HexNumberToPixel(Direction);
                if ((Status & InstantMoveFlag) == 0)
                {
                    int moveSteps = GetMoveSteps();
                    float part = (float)((double)step / moveSteps);
                    x += Round((double)part * deltaX);
                    y += Round((double)part * deltaY);
                }
            }

            ImageSequence? sequence = Direction == 0
                ? UnitGraphicsResource.Sequences.ItemOrNull(UnitSheet.ShadowSequenceBand + UnitSheet.UnfacedDirection - 1)
                : UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.ShadowSequenceBand - 1));

            while (sequence is not null)
            {
                int frame = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                ImageDraw.Required(sequence.ImageLibrary, index: frame).Show(x + sequence.OffsetX, y + sequence.OffsetY, lockedSurface);
                sequence = sequence.Next;
            }
        }
    }

    public void PlayMoveSfx()
    {
        if (MoveStep is not null && (Status & PauseMoveFlag) == 0)
        {
            ImageSequence? sequence = Direction == 0 ? UnitGraphicsResource.Sequences[UnitSheet.MoveSequenceBand + UnitSheet.UnfacedDirection - 1] : UnitGraphicsResource.Sequences[Direction + (UnitSheet.MoveSequenceBand - 1)];

            if (sequence is not null)
            {
                GameEngine engine = Engine;
                if (engine.Hooks.MoveSfxOpportunity is { } moveSfxOpportunity)
                {
                    try
                    {
                        StrategicMap currentMap = engine.StrategicMap;
                        moveSfxOpportunity(
                            PlayerIdExtensions.ToOriginal(currentMap.SeatedPlayer),
                            viewHexX: currentMap.ViewHexX,
                            viewHexY: currentMap.ViewHexY,
                            viewWidthHex: currentMap.ViewWidthHex,
                            viewHeightHex: currentMap.ViewHeightHex,
                            viewMapLevel: currentMap.ViewMapLevel);
                    }
                    catch (Exception error)
                    {
                        HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                    }
                }

                int frame = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                if (sequence.SpeedCount == sequence.SequenceSpeed)
                {
                    int sfxId = frame % 100;
                    SfxSequence? sfxSequence = UnitGraphicsResource.SfxLibraries[UnitSheet.MoveSound].Find(sfxId);
                    int childCount = sfxSequence?.Count ?? 0;
                    _ = sfxSequence?.Play();
                    if (engine.Hooks.MoveSfxPlayed is { } moveSfxPlayed)
                    {
                        try
                        {
                            // The draw is SoundRandom.Pick inside Play, and it runs only for a sequence that holds children.
                            // Headless audio returns no sample after that draw, so the hook reports the child count.
                            moveSfxPlayed(sfxId, childCount: childCount);
                        }
                        catch (Exception error)
                        {
                            HostLog.FallbackAtCallSite(RtlHost.Logger, error: error);
                        }
                    }
                }
            }
        }
    }
}
