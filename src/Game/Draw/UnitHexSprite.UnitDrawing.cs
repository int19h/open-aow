using Aow.Engine.Collections;
using Aow.Game.Draw.Images;
using Aow.Game.Host;
using Aow.Game.World.Map;
using static Aow.Rtl.DelphiAssert;
using static Aow.Rtl.DelphiRounding;
using UnitSheet = Aow.Game.Units.UnitGraphicsResource;

namespace Aow.Game.Draw;

public partial class UnitHexSprite
{
    public override void Show(int pixelXSurface, int pixelYSurface, in LockedSurface lockedSurface)
    {
        Assert(Direction < UnitGraphicsResource.Sequences.Count, message: "Invalid Unit Index", file: "UnitHS.PAS", line: 853);
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        pixelXSurface = pixelX - pixelXSurface;
        pixelYSurface = pixelY - pixelYSurface;
        ImageSequence? sequence;
        int index;
        GameEngine engine = Engine;
        if (MoveStep is { } step)
        {
            (int deltaX, int deltaY) = HexGeometry.HexNumberToPixel(Direction);
            if ((Status & InstantMoveFlag) == 0)
            {
                int moveSteps = GetMoveSteps();
                float progress = (float)((double)step / moveSteps);
                pixelXSurface += Round((double)deltaX * progress);
                pixelYSurface += Round((double)deltaY * progress);
            }

            if ((Status & PauseMoveFlag) == 0)
            {
                sequence = UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.MoveSequenceBand - 1));
                if (sequence is not null && IsSelected)
                {
                    index = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                    // sound timing gate
                    if (sequence.SpeedCount == sequence.SequenceSpeed)
                    {
                        _ = UnitGraphicsResource.SfxLibraries[UnitSheet.MoveSound].Find(index % 100)?.Play();
                    }
                }
            }
            else
            {
                sequence = UnitGraphicsResource.Sequences[Direction - 1];
            }
        }
        else
        {
            sequence = UnitGraphicsResource.Sequences[Direction - 1];
        }

        if (!IsSelected || (engine.StrategicMap.Frame & SelectionBlinkMask) != SelectionBlinkMask)
        {
            while (sequence is not null)
            {
                index = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
                if (index != -1)
                {
                    ImageDraw.Required(sequence.ImageLibrary, index: index).Show(pixelXSurface + sequence.OffsetX, pixelYSurface + sequence.OffsetY, lockedSurface);
                }

                sequence = sequence.Next;
            }
        }
    }

    public virtual void ShowShadow(int x, int y, in LockedSurface lockedSurface)
    {
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(Owner.HexX, Owner.HexY);
        x = pixelX - x;
        y = pixelY - y;
        if (MoveStep is { } step)
        {
            (int deltaX, int deltaY) = HexGeometry.HexNumberToPixel(Direction);
            int moveSteps = GetMoveSteps();
            float progress = (float)((double)step / moveSteps);
            x += Round((double)deltaX * progress);
            y += Round((double)deltaY * progress);
        }

        ImageSequence? sequence = Direction == 0
            ? UnitGraphicsResource.Sequences.ItemOrNull(UnitSheet.ShadowSequenceBand + UnitSheet.UnfacedDirection - 1)
            : UnitGraphicsResource.Sequences.ItemOrNull(Direction + (UnitSheet.ShadowSequenceBand - 1));

        GameEngine engine = Engine;
        while (sequence is not null)
        {
            int index = sequence.GetFrameIndex(engine.StrategicMap.Frame, offset: FrameFixtureInputs.AnimationOffset(this));
            ImageDraw.Required(sequence.ImageLibrary, index: index).Show(x + sequence.OffsetX, y + sequence.OffsetY, lockedSurface);
            sequence = sequence.Next;
        }
    }
}
