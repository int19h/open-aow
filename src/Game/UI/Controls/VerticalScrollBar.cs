// Translated from AoWVScroll.pas.
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Rtl;

namespace Aow.Game.UI.Controls;

// the vertical scroll bar, the decrement button at the top and the increment button at the
// bottom
public sealed partial class VerticalScrollBar(Component owner) : ScrollBar(owner)
{

    // AoWVScroll.pas:408
    // { SetSize takes the width from the images and sizes the track and the tab: the tab of a line is
    //   proportional to the visible part of the range, but no shorter than its two end images }
    public override void SetSize()
    {
        PositionCount = Max - Min + 1;
        if (PositionCount < NumberVisible)
        {
            SetNumberVisibleUnclamped(PositionCount);
        }

        switch (ScrollType)
        {
            case Style.Scroll:
                SetWinWidthWithoutInvalidate(ImageDraw.Required(ImageLibraryTileBack, index: ImageLibraryIndexBack).Width);
                LibraryImage decrement = ImageDraw.Required(ImageLibraryImageDecrement, index: ImageLibraryIndexDecrementUp);
                LibraryImage increment = ImageDraw.Required(ImageLibraryImageIncrement, index: ImageLibraryIndexIncrementUp);
                if (decrement.Height + increment.Height > WinHeight)
                {
                    SetWinHeightWithoutInvalidate(decrement.Height + increment.Height);
                }

                TrackLength = WinHeight - decrement.Height - increment.Height;
                if (TrackLength < 1)
                {
                    TrackLength = 1;
                }

                ThumbLength = TrackLength * NumberVisible / PositionCount;
                switch (ThumbStyle)
                {
                    case ScrollBarThumbStyle.Icon:
                        ThumbLength = ImageDraw.Required(ThumbImage, index: ThumbImageIndex).Height;
                        break;
                    case ScrollBarThumbStyle.Bar:
                        LibraryImage thumbTop = ImageDraw.Required(ThumbStrip, index: ThumbImageIndex);
                        LibraryImage thumbBottom = ImageDraw.Required(ThumbStrip, index: ThumbImageIndex + 2);
                        if (ThumbLength < thumbTop.Height + thumbBottom.Height)
                        {
                            ThumbLength = thumbTop.Height + thumbBottom.Height;
                        }

                        break;
                    default:
                        break;
                }

                break;
            case Style.Slider:
                SetWinWidthWithoutInvalidate(ImageDraw.Required(ImageLibraryLineBack, index: ImageLibraryIndexBack).Width);
                TrackLength = WinHeight;
                ThumbLength = TrackLength * NumberVisible / PositionCount;
                switch (ThumbStyle)
                {
                    case ScrollBarThumbStyle.Icon:
                        ThumbLength = ImageDraw.Required(ThumbImage, index: ThumbImageIndex).Height;
                        break;
                    case ScrollBarThumbStyle.Bar:
                        LibraryImage thumbTop = ImageDraw.Required(ThumbStrip, index: ThumbImageIndex);
                        LibraryImage thumbBottom = ImageDraw.Required(ThumbStrip, index: ThumbImageIndex + 2);
                        if (ThumbLength < thumbTop.Height + thumbBottom.Height)
                        {
                            ThumbLength = thumbTop.Height + thumbBottom.Height;
                        }

                        break;
                    default:
                        break;
                }

                break;
            case Style.IncrementDecrement:
                LibraryImage decrementButton = ImageDraw.Required(ImageLibraryImageDecrement, index: ImageLibraryIndexDecrementUp);
                LibraryImage incrementButton = ImageDraw.Required(ImageLibraryImageIncrement, index: ImageLibraryIndexIncrementUp);
                SetWinWidthWithoutInvalidate(decrementButton.Width);
                SetWinHeightWithoutInvalidate(decrementButton.Height + incrementButton.Height);
                break;
            default:
                break;
        }

        if (Position + NumberVisible > PositionCount)
        {
            SetPositionUnclamped(PositionCount - NumberVisible);
        }

        base.SetSize();
    }

    // AoWVScroll.pas:457
    // { Draw draws the buttons (pressed while held), the background and the tab. The top of the
    //   increment button is computed from the height of its pressed image in both states (original) }
    public override void Draw(LockedSurface lockedSurface)
    {
        try
        {
            if (Valid && Visible)
            {
                RaisePreDraw(lockedSurface: lockedSurface);

                int thumbPosition;
                switch (ScrollType)
                {
                    case Style.Scroll:
                        if (HeldPart == 4 && HeldUpdateCount > 0)
                        {
                            LibraryImage incrementDown = ImageDraw.Required(ImageLibraryImageIncrement, index: ImageLibraryIndexIncrementDown);
                            SizedRectangle incrementRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop + WinHeight - incrementDown.Height, WinWidth, incrementDown.Height);
                            // Validate accepts the control, and picks its style, by the libraries that it has.
                            ImageLibraryImageIncrement!.DrawTiled(ImageLibraryIndexIncrementDown, area: incrementRectangle, ref lockedSurface);
                        }
                        else
                        {
                            LibraryImage incrementUp = ImageDraw.Required(ImageLibraryImageIncrement, index: ImageLibraryIndexIncrementUp);
                            LibraryImage incrementDown = ImageDraw.Required(ImageLibraryImageIncrement, index: ImageLibraryIndexIncrementDown);
                            SizedRectangle incrementRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop + WinHeight - incrementDown.Height, WinWidth, incrementUp.Height);
                            ImageLibraryImageIncrement!.DrawTiled(ImageLibraryIndexIncrementUp, area: incrementRectangle, ref lockedSurface);
                        }

                        if (HeldPart == 1 && HeldUpdateCount > 0)
                        {
                            LibraryImage decrementDown = ImageDraw.Required(ImageLibraryImageDecrement, index: ImageLibraryIndexDecrementDown);
                            SizedRectangle decrementRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth, decrementDown.Height);
                            ImageLibraryImageDecrement!.DrawTiled(ImageLibraryIndexDecrementDown, area: decrementRectangle, ref lockedSurface);
                        }
                        else
                        {
                            LibraryImage decrementUp = ImageDraw.Required(ImageLibraryImageDecrement, index: ImageLibraryIndexDecrementUp);
                            SizedRectangle decrementRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth, decrementUp.Height);
                            ImageLibraryImageDecrement!.DrawTiled(ImageLibraryIndexDecrementUp, area: decrementRectangle, ref lockedSurface);
                        }

                        LibraryImage tileBack = ImageDraw.Required(ImageLibraryTileBack, index: ImageLibraryIndexBack);
                        LibraryImage decrementUpFace = ImageDraw.Required(ImageLibraryImageDecrement, index: ImageLibraryIndexDecrementUp);
                        SizedRectangle trackRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop + decrementUpFace.Height, tileBack.Width, TrackLength);
                        ImageLibraryTileBack!.DrawTiled(ImageLibraryIndexBack, area: trackRectangle, ref lockedSurface);
                        thumbPosition = TrackLength * Position / PositionCount;
                        if (ThumbLength + thumbPosition > TrackLength)
                        {
                            thumbPosition = TrackLength - ThumbLength;
                        }

                        switch (ThumbStyle)
                        {
                            case ScrollBarThumbStyle.Icon:
                                SizedRectangle iconRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop + decrementUpFace.Height + thumbPosition, WinWidth, ThumbLength);
                                ThumbImage!.DrawTiled(ThumbImageIndex, area: iconRectangle, ref lockedSurface);
                                break;
                            case ScrollBarThumbStyle.Bar:
                                SizedRectangle thumbRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop + decrementUpFace.Height + thumbPosition, WinWidth, ThumbLength);
                                ThumbStrip!.DrawVerticalStrip(ThumbImageIndex, area: thumbRectangle, ref lockedSurface);
                                break;
                            default:
                                break;
                        }

                        break;
                    case Style.Slider:
                        SizedRectangle sliderTrackRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth, WinHeight);
                        ImageLibraryLineBack!.DrawVerticalStrip(ImageLibraryIndexBack, area: sliderTrackRectangle, ref lockedSurface);
                        thumbPosition = TrackLength * Position / PositionCount;
                        if (ThumbLength + thumbPosition > TrackLength)
                        {
                            thumbPosition = TrackLength - ThumbLength;
                        }

                        switch (ThumbStyle)
                        {
                            case ScrollBarThumbStyle.Icon:
                                SizedRectangle iconRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop + thumbPosition, WinWidth, ThumbLength);
                                ThumbImage!.DrawTiled(ThumbImageIndex, area: iconRectangle, ref lockedSurface);
                                break;
                            case ScrollBarThumbStyle.Bar:
                                SizedRectangle thumbRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop + thumbPosition, WinWidth, ThumbLength);
                                ThumbStrip!.DrawVerticalStrip(ThumbImageIndex, area: thumbRectangle, ref lockedSurface);
                                break;
                            default:
                                break;
                        }

                        break;
                    case Style.IncrementDecrement:
                        if (HeldPart == 4 && HeldUpdateCount > 0)
                        {
                            LibraryImage incrementDown = ImageDraw.Required(ImageLibraryImageIncrement, index: ImageLibraryIndexIncrementDown);
                            SizedRectangle incrementRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop + WinHeight - incrementDown.Height, WinWidth, incrementDown.Height);
                            ImageLibraryImageIncrement!.DrawTiled(ImageLibraryIndexIncrementDown, area: incrementRectangle, ref lockedSurface);
                        }
                        else
                        {
                            LibraryImage incrementUp = ImageDraw.Required(ImageLibraryImageIncrement, index: ImageLibraryIndexIncrementUp);
                            LibraryImage incrementDown = ImageDraw.Required(ImageLibraryImageIncrement, index: ImageLibraryIndexIncrementDown);
                            SizedRectangle incrementRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop + WinHeight - incrementDown.Height, WinWidth, incrementUp.Height);
                            ImageLibraryImageIncrement!.DrawTiled(ImageLibraryIndexIncrementUp, area: incrementRectangle, ref lockedSurface);
                        }

                        if (HeldPart == 1 && HeldUpdateCount > 0)
                        {
                            LibraryImage decrementDown = ImageDraw.Required(ImageLibraryImageDecrement, index: ImageLibraryIndexDecrementDown);
                            SizedRectangle decrementRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth, decrementDown.Height);
                            ImageLibraryImageDecrement!.DrawTiled(ImageLibraryIndexDecrementDown, area: decrementRectangle, ref lockedSurface);
                        }
                        else
                        {
                            LibraryImage decrementUp = ImageDraw.Required(ImageLibraryImageDecrement, index: ImageLibraryIndexDecrementUp);
                            SizedRectangle decrementRectangle = new(Window.AbsoluteLeft + WinLeft, Window.AbsoluteTop + WinTop, WinWidth, decrementUp.Height);
                            ImageLibraryImageDecrement!.DrawTiled(ImageLibraryIndexDecrementUp, area: decrementRectangle, ref lockedSurface);
                        }

                        break;
                    default:
                        break;
                }

                RaiseDraw(lockedSurface: lockedSurface);
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(VerticalScrollBar)))
            {
                throw;
            }
        }
    }

    // AoWVScroll.pas:549
    // { CheckMouseDown: a click on a button steps the position, a click in the track pages towards
    //   the click, a click on the tab starts dragging it (F151 stays 5). The track before the tab ends
    //   at the height of the increment button (original) }
    public override void CheckMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        base.CheckMouseDown(button, shift, x, y);
        Handled = false;
        if (Visible && x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            if (button == MouseButton.Left)
            {
                HeldUpdateCount = 1;
                HeldPart = 5;
                int thumbPosition = TrackLength * Position / PositionCount;
                if (thumbPosition + ThumbLength > TrackLength)
                {
                    thumbPosition = TrackLength - ThumbLength;
                }

                if (ScrollType != Style.Slider)
                {
                    LibraryImage decrementUp = ImageDraw.Required(ImageLibraryImageDecrement, index: ImageLibraryIndexDecrementUp);
                    if (y < Window.AbsoluteTop + WinTop + decrementUp.Height - 1)
                    {
                        HeldPart = 1;
                        ApplySmallStep(true);
                    }

                    LibraryImage incrementUp = ImageDraw.Required(ImageLibraryImageIncrement, index: ImageLibraryIndexIncrementUp);
                    if (y > Window.AbsoluteTop + WinTop + WinHeight - incrementUp.Height)
                    {
                        HeldPart = 4;
                        ApplySmallStep(false);
                    }
                }

                if (HeldPart == 5)
                {
                    switch (ScrollType)
                    {
                        case Style.Scroll:
                            LibraryImage decrementUp = ImageDraw.Required(ImageLibraryImageDecrement, index: ImageLibraryIndexDecrementUp);
                            bool isOnTrackBeforeThumb = y > Window.AbsoluteTop + WinTop + decrementUp.Height;
                            if (isOnTrackBeforeThumb)
                            {
                                isOnTrackBeforeThumb = y < Window.AbsoluteTop + WinTop + thumbPosition + ImageDraw.Required(ImageLibraryImageIncrement, index: ImageLibraryIndexIncrementUp).Height;
                            }

                            if (isOnTrackBeforeThumb)
                            {
                                TrackClickTarget = ((y - Window.AbsoluteTop - WinTop - decrementUp.Height) * PositionCount / TrackLength) + Min;
                                HeldPart = 2;
                                SetPositionUnclamped(Position - LargeChange);
                                if (Min > Position)
                                {
                                    SetPositionUnclamped(Min);
                                }

                                IsDrawn = false;
                                RaiseChange();
                            }

                            bool isOnTrackAfterThumb = y > Window.AbsoluteTop + WinTop + decrementUp.Height + thumbPosition + ThumbLength;
                            if (isOnTrackAfterThumb)
                            {
                                isOnTrackAfterThumb = y < Window.AbsoluteTop + WinTop + WinHeight - ImageDraw.Required(ImageLibraryImageIncrement, index: ImageLibraryIndexIncrementUp).Height;
                            }

                            if (isOnTrackAfterThumb)
                            {
                                TrackClickTarget = ((y - Window.AbsoluteTop - WinTop - decrementUp.Height) * PositionCount / TrackLength) + Min;
                                HeldPart = 3;
                                SetPositionUnclamped(Position + LargeChange);
                                if (Max + 1 - NumberVisible < Position)
                                {
                                    SetPositionUnclamped(Max + 1 - NumberVisible);
                                }

                                IsDrawn = false;
                                RaiseChange();
                            }

                            if (HeldPart == 5)
                            {
                                TrackClickTarget = y - thumbPosition;
                            }

                            break;
                        case Style.Slider:
                            if (y > Window.AbsoluteTop + WinTop && y < Window.AbsoluteTop + WinTop + thumbPosition)
                            {
                                TrackClickTarget = ((y - Window.AbsoluteTop - WinTop) * PositionCount / TrackLength) + Min;
                                HeldPart = 2;
                                SetPositionUnclamped(Position - LargeChange);
                                if (Min > Position)
                                {
                                    SetPositionUnclamped(Min);
                                }

                                IsDrawn = false;
                                RaiseChange();
                            }

                            if (y > Window.AbsoluteTop + WinTop + thumbPosition + ThumbLength && y < Window.AbsoluteTop + WinTop + WinHeight)
                            {
                                TrackClickTarget = ((y - Window.AbsoluteTop - WinTop) * PositionCount / TrackLength) + Min;
                                HeldPart = 3;
                                SetPositionUnclamped(Position + LargeChange);
                                if (Max + 1 - NumberVisible < Position)
                                {
                                    SetPositionUnclamped(Max + 1 - NumberVisible);
                                }

                                IsDrawn = false;
                                RaiseChange();
                            }

                            if (HeldPart == 5)
                            {
                                TrackClickTarget = y - thumbPosition;
                            }

                            break;
                        case Style.IncrementDecrement:
                        default:
                            break;
                    }
                }
            }

            RaiseMouseDown(button, shift, x, y);
        }
    }

    // AoWVScroll.pas:661
    public override void CheckMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        Handled = false;
        if (HeldPart != 0)
        {
            IsDrawn = false;
        }

        HeldUpdateCount = 0;
        HeldPart = 0;
        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            RaiseMouseUp(button, shift, x, y);
        }
    }

    // AoWVScroll.pas:680
    // { CheckMouseMove drags the tab }
    public override void CheckMouseMove(ShiftStates shift, int x, int y)
    {
        base.CheckMouseMove(shift, x, y);
        Handled = false;
        if (HeldPart == 5 && HeldUpdateCount > 0)
        {
            SetPositionUnclamped(((y - TrackClickTarget) * PositionCount / TrackLength) + Min);
            if (Position < Min)
            {
                SetPositionUnclamped(Min);
            }

            if (Max + 1 - NumberVisible < Position)
            {
                SetPositionUnclamped(Max + 1 - NumberVisible);
            }

            IsDrawn = false;
            RaiseChange();
        }

        if (x > Window.AbsoluteLeft + WinLeft - 1 && x < Window.AbsoluteLeft + WinLeft + WinWidth && y > Window.AbsoluteTop + WinTop - 1 && y < Window.AbsoluteTop + WinTop + WinHeight)
        {
            Handled = true;
            RaiseMouseMove(shift, x, y);
        }
    }
}
