// Translated from AoWBaseWin.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.UI.Controls;
using Aow.Rtl;
using static Aow.Rtl.RtlHost;

namespace Aow.Game.UI.Windows;

// { The AoWBaseWin unit of aowInt.dpl: TAOWBaseWindow, a window of the window manager. It draws
//   itself and its controls into its back surface (DrawSurface) or straight into the display surface
//   (DrawSurfDesc), redrawing only the dirty rectangles, and passes invalidated rectangles on to the
//   windows above it and to its owner. }
// Fields: FBuffer (freed by TAOWGenericWindow.Destroy), FFreeSurfaceOnHide, FWinManager,
// OnShow, OnHide
public partial class BaseWindow(Component? owner) : WindowControl(owner)
{
    // Nothing sets it. The original freed it with the window.
    public object? Buffer { get; }

    [Published]
    public bool FreeSurfaceOnHide { get; set; }

    // The manager that shows the window. A window has none until its form gives it one.
    [Published]
    [AllowNull]
    public virtual WindowManager WindowManager { get; set; }

    public WindowManager? WindowManagerOrNull => WindowManager;

    [Published]
    public event EventHandler? Shown;

    protected void RaiseShow() => Shown?.Invoke(this, e: EventArgs.Empty);

    [Published]
    public event EventHandler? Hidden;

    protected void RaiseHide() => Hidden?.Invoke(this, e: EventArgs.Empty);

    /// <summary>
    /// Tells whether what the window is about, such as its unit or its caster, is still in the game. The window
    /// closes at its next update when the answer is no (deviations.md section 141). A window without this test
    /// stays open.
    /// </summary>
    public Func<bool>? HasSubject { get; set; }

    /// <summary>
    /// Closes the window when its subject is gone, and tells whether the subject is there. A handler that acts on
    /// the subject asks this first, because an event can run between the last update and the click.
    /// </summary>
    public bool ValidateSubject()
    {
        if (HasSubject is null || HasSubject())
        {
            return true;
        }

        Visible = false;
        return false;
    }

    protected override void RaiseUpdate()
    {
        if (ValidateSubject())
        {
            base.RaiseUpdate();
        }
    }

    // AoWBaseWin.pas:56
    public override Rect InvalidateRectangle(int index, Rect rectangle, UIComponent? sender)
    {
        if (index > -1 && Valid && Visible)
        {
            for (int i = index, last = Children.Count - 1; i <= last; i++)
            {
                UIComponent? child = Children[i];
                // No slot of the child list is empty.
                if (child.Valid && child.Visible && rectangle.Right >= child.WinLeft && child.WinLeft + child.WinWidth >= rectangle.Left && rectangle.Bottom >= child.WinTop && child.WinTop + child.WinHeight >= rectangle.Top && child != sender)
                {
                    if (child is BaseWindow)
                    {
                        rectangle = child.InvalidateRectangle(0, rectangle, sender: this);
                    }
                    else
                    {
                        child.IsDrawn = false;
                    }
                }
            }

            if (OwnerComponent != sender && OwnerComponent is BaseWindow)
            {
                int indexOf = OwnerComponent.Children.IndexOf(this);
                rectangle = OwnerComponent.InvalidateRectangle(indexOf + 1, rectangle, sender: this);
            }
        }

        return rectangle;
    }

    // AoWBaseWin.pas:50
    public override Rect AddBlitRectangle(Rect rectangle, UIComponent? sender)
        => DoubleBuffered && SurfaceValid ? base.AddBlitRectangle(rectangle, sender) : rectangle;

    // AoWBaseWin.pas:367
    // { SetVisible: a hidden window marks itself hidden (the window manager redraws the place it
    //   covered) and may free its back surface; a shown window is redrawn from scratch, remembers its
    //   place in FBackRect, and is put back at its place in the window order. }
    public override void SetVisible(bool isVisible)
    {
        if (isVisible != Visible)
        {
            SetVisibleWithoutUpdate(isVisible);
            if (!Visible)
            {
                IsHidden = true;
                Hidden?.Invoke(this, e: EventArgs.Empty);

                if (FreeSurfaceOnHide && BackSurface is not null)
                {
                    BackSurface = null;
                }
            }
            else
            {
                if (DoubleBuffered)
                {
                    SurfaceValid = false;
                }
                else
                {
                    IsDrawn = false;
                }

                if (!IsHidden)
                {
                    BackRectangle = new SizedRectangle(WinLeft, WinTop, WinWidth, WinHeight);
                }

                if (!Valid || !Aligned || !Sized)
                {
                    Setup();
                }

                ClearBlitList();
                ClearDrawList();
                Shown?.Invoke(this, e: EventArgs.Empty);
            }
        }

        if (Visible)
        {
            SetPriority(Priority);
        }
    }

    // AoWBaseWin.pas:102
    // { DrawSurface draws the window and its controls. A double-buffered window draws into its back
    //   surface (at 0, 0: the position is restored afterwards), redrawing everything when it is not
    //   drawn or only the rectangles of its draw list, then lets the controls draw themselves and
    //   blits the dirty rectangles of its blit list to Surface, telling the window manager about each
    //   one. A window without a back surface draws itself and its controls straight into Surface. }
    public override void DrawSurface(Surface? surface)
    {
        LockedSurface lockedSurface = default;
        try
        {
            if (Valid && Visible)
            {
                int oldLeft = WinLeft;
                int oldTop = WinTop;
                bool locked;
                try
                {
                    if (DoubleBuffered)
                    {
                        IsDrawn = !VerifyBackSurface(surface) && IsDrawn;
                        SetWinLeftWithoutInvalidate(0);
                        SetWinTopWithoutInvalidate(0);
                        // VerifyBackSurface has made the back surface, and the caller passes the display's surface.
                        if (BackSurface!.Lock() is { IsReady: true, Surface: var backSurface })
                        {
                            lockedSurface = backSurface;
                            locked = true;
                        }
                        else
                        {
                            locked = false;
                        }
                    }
                    else
                    {
                        if (surface!.Lock() is { IsReady: true, Surface: var drawnSurface })
                        {
                            lockedSurface = drawnSurface;
                            locked = true;
                        }
                        else
                        {
                            locked = false;
                        }
                    }
                }
                catch (Exception error)
                {
                    locked = false;
                    if (!DrawFault.Record(error, itemKind: nameof(BaseWindow)))
                    {
                        throw;
                    }
                }

                if (locked)
                {
                    DirtyRectangle entry;
                    try
                    {
                        if (!IsDrawn)
                        {
                            SurfaceValid = false;
                            ClearDrawList();
                        }

                        if (!SurfaceValid)
                        {
                            ClearBlitList();
                        }

                        if (!IsDrawn)
                        {
                            Draw(lockedSurface);
                        }
                        else
                        {
                            if (Priority >= WindowManager.OverlayPriority)
                            {
                                for (int j = 0, last = DrawCount - 1; j <= last; j++)
                                {
                                    entry = DrawList[j];
                                    Rect savedClip = lockedSurface.ClipRectangle;
                                    // A child can reach past a window smaller than its layout (issue 663). Only the
                                    // part on the surface is drawn.
                                    Rect entryRectangle = new(entry.Rectangle.Left, entry.Rectangle.Top, entry.Rectangle.Right + 1, entry.Rectangle.Bottom + 1);
                                    if (entryRectangle.Intersect(lockedSurface.Bounds) is { } drawnRectangle)
                                    {
                                        lockedSurface.ClipRectangle = drawnRectangle;
                                        Draw(lockedSurface);
                                        lockedSurface.ClipRectangle = savedClip;
                                    }

                                    entry.Rectangle = InvalidateRectangle(0, entry.Rectangle, sender: null);
                                }
                            }
                        }

                        DrawCount = 0;
                    }
                    catch (Exception error)
                    {
                        if (!DrawFault.Record(error, itemKind: nameof(BaseWindow)))
                        {
                            throw;
                        }
                    }

                    UIComponent? child;
                    if (DoubleBuffered)
                    {
                        if (Priority >= WindowManager.OverlayPriority || !IsDrawn)
                        {
                            for (int childIndex = 0, lastI = Children.Count - 1; childIndex <= lastI; childIndex++)
                            {
                                child = Children[childIndex];
                                // No slot of the child list is empty.
                                if (child.Valid && child.Visible && (!IsDrawn || !child.IsDrawn))
                                {
                                    if (!IsDrawn && child is BaseWindow)
                                    {
                                        child.SurfaceValid = false;
                                    }

                                    child.IsDrawn = false;
                                    try
                                    {
                                        child.Draw(lockedSurface);
                                    }
                                    catch (Exception error)
                                    {
                                        if (!DrawFault.Record(error, itemKind: child.GetType().Name))
                                        {
                                            throw;
                                        }
                                    }

                                    for (int j = 0, last = DrawCount - 1; j <= last; j++)
                                    {
                                        entry = DrawList[j];
                                        entry.Rectangle = InvalidateRectangle(childIndex + 1, entry.Rectangle, sender: null);
                                    }

                                    DrawCount = 0;
                                    if (!child.IsDrawn || !IsDrawn)
                                    {
                                        if (SurfaceValid)
                                        {
                                            Rect childBlitArea = new(child.WinLeft, child.WinTop, child.WinLeft + child.WinWidth, child.WinTop + child.WinHeight);
                                            _ = AddBlitRectangle(childBlitArea, sender: child);
                                        }

                                        child.FirstDraw = child.IsDrawn;
                                        Rect childInvalidateArea = new(WinLeft + child.WinLeft, WinTop + child.WinTop, WinLeft + child.WinLeft + child.WinWidth - 1, WinTop + child.WinTop + child.WinHeight - 1);
                                        _ = InvalidateRectangle(childIndex + 1, rectangle: childInvalidateArea, sender: child);
                                    }

                                    child.IsDrawn = true;
                                }
                            }

                            RaiseDraw(lockedSurface: lockedSurface);
                        }

                        if (locked)
                        {
                            _ = BackSurface?.Unlock();
                        }

                        SetWinLeftWithoutInvalidate(oldLeft);
                        SetWinTopWithoutInvalidate(oldTop);
                        try
                        {
                            if (SurfaceValid)
                            {
                                if (BlitCount > 0)
                                {
                                    RaiseBlitting(surface: BackSurface, 0, 0);

                                    for (int j = 0, last = BlitCount - 1; j <= last; j++)
                                    {
                                        entry = BlitList[j];
                                        Rect blitSource = new(entry.Rectangle.Left, entry.Rectangle.Top, entry.Rectangle.Right + 1, entry.Rectangle.Bottom + 1);
                                        if (!Masked)
                                        {
                                            _ = BackSurface!.BlitAreaClipped(surface!, area: blitSource, entry.Rectangle.Left + oldLeft, entry.Rectangle.Top + oldTop);
                                        }
                                        else
                                        {
                                            int color2PixelInfo = PixelFormats.Color2PixelInfo(pixelFormatId: BackSurface!.ReadPixelFormatId(), color: MaskColor, palette: null);
                                            _ = BackSurface.BlitAreaColorKeyClipped(surface!, area: blitSource, entry.Rectangle.Left + oldLeft, entry.Rectangle.Top + oldTop, colorKey: color2PixelInfo);
                                        }

                                        Rect blitDestination = new(entry.Rectangle.Left + oldLeft, entry.Rectangle.Top + oldTop, entry.Rectangle.Right + oldLeft, entry.Rectangle.Bottom + oldTop);
                                        _ = WindowManager.AddBlitRectangle(blitDestination, sender: this);
                                    }

                                    RaiseBlitted(surface, 0, 0);
                                }
                            }
                            else
                            {
                                Blit(surface);
                            }
                        }
                        catch (Exception error)
                        {
                            if (!DrawFault.Record(error, itemKind: nameof(BaseWindow)))
                            {
                                throw;
                            }
                        }
                    }
                    else
                    {
                        for (int i = 0, last = Children.Count - 1; i <= last; i++)
                        {
                            child = Children[i];
                            if (!IsDrawn || !child.IsDrawn || child is BaseWindow)
                            {
                                try
                                {
                                    child.Draw(lockedSurface);
                                }
                                catch (Exception error)
                                {
                                    if (!DrawFault.Record(error, itemKind: child.GetType().Name))
                                    {
                                        throw;
                                    }
                                }

                                child.IsDrawn = true;
                            }
                        }

                        RaiseDraw(lockedSurface: lockedSurface);

                        if (locked)
                        {
                            _ = surface!.Unlock();
                        }

                        try
                        {
                            RaiseBlitting(surface, WinLeft, WinTop);

                            RaiseBlitted(surface, WinLeft, WinTop);
                        }
                        catch (Exception error)
                        {
                            if (!DrawFault.Record(error, itemKind: nameof(BaseWindow)))
                            {
                                throw;
                            }
                        }
                    }

                    IsDrawn = true;
                }
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(BaseWindow)))
            {
                throw;
            }
        }
    }

    // AoWBaseWin.pas:263
    // { DrawSurfDesc draws the window and its controls into SurfDesc. A double-buffered window draws
    //   into its back surface instead (created, or created again when the pixel format changed) and
    //   copies it into SurfDesc, masked with FMaskColor for a masked window. }
    public override void DrawTo(LockedSurface lockedSurface)
    {
        try
        {
            int oldLeft = WinLeft;
            int oldTop = WinTop;
            bool isSurfaceReady = true;
            LockedSurface destinationSurfaceDescription = default;
            if (DoubleBuffered)
            {
                destinationSurfaceDescription = lockedSurface;
                if (BackSurface is null)
                {
                    BackSurface = new DataSurface(WinWidth, WinHeight, lockedSurface.PixelFormatId, palette: null);
                    if (Masked)
                    {
                        _ = BackSurface.Clear(MaskColor);
                    }

                    if (BackSurface.Lock() is { IsReady: true, Surface: var backSurface })
                    {
                        lockedSurface = backSurface;
                        isSurfaceReady = true;
                    }
                    else
                    {
                        isSurfaceReady = false;
                    }
                }
                else
                {
                    if (BackSurface.Lock() is { IsReady: true, Surface: var backSurface })
                    {
                        lockedSurface = backSurface;
                        isSurfaceReady = true;
                        if (lockedSurface.PixelFormatId != destinationSurfaceDescription.PixelFormatId)
                        {
                            _ = BackSurface.Unlock();
                            BackSurface = new DataSurface(WinWidth, WinHeight, destinationSurfaceDescription.PixelFormatId, palette: null);
                            if (Masked)
                            {
                                _ = BackSurface.Clear(MaskColor);
                            }

                            if (BackSurface.Lock() is { IsReady: true, Surface: var resizedSurface })
                            {
                                lockedSurface = resizedSurface;
                                isSurfaceReady = true;
                            }
                            else
                            {
                                isSurfaceReady = false;
                            }
                        }
                    }
                    else
                    {
                        isSurfaceReady = false;
                    }
                }

                if (BackSurface is not null)
                {
                    SetWinLeftWithoutInvalidate(0);
                    SetWinTopWithoutInvalidate(0);
                }
            }

            if (isSurfaceReady)
            {
                Draw(lockedSurface);
                for (int i = 0, last = Children.Count - 1; i <= last; i++)
                {
                    UIComponent? child = Children[i];
                    // No slot of the child list is empty.
                    if (child.Valid && child.Visible && (!IsDrawn || !child.IsDrawn))
                    {
                        child.Draw(lockedSurface);
                        child.IsDrawn = true;
                    }
                }

                RaiseDraw(lockedSurface: lockedSurface);

                if (DoubleBuffered)
                {
                    SetWinLeftWithoutInvalidate(oldLeft);
                    SetWinTopWithoutInvalidate(oldTop);
                    Rect sourceRectangle = new(0, 0, WinWidth, WinHeight);
                    // { not used }
                    Rect destinationRectangle = new(WinLeft, WinTop, WinLeft + WinWidth, WinTop + WinHeight);
                    try
                    {
                        _ = Masked
                            ? LockedSurface.BlitSpriteClipped16(lockedSurface, sourceRectangle, destination: destinationSurfaceDescription, WinLeft, WinTop, colorKey: MaskColor)
                            : LockedSurface.BlitSurfaceDescriptionRectangleClipped(lockedSurface, sourceRectangle, destination: destinationSurfaceDescription, WinLeft, WinTop);
                    }
                    catch (Exception error)
                    {
                        HostLog.DebugFallback(Logger, error: error, location: "BaseWindow.DrawTo");
                    }

                    // A double buffered window locked its back surface above.
                    _ = BackSurface!.Unlock();
                }
            }
        }
        catch (Exception error)
        {
            if (!DrawFault.Record(error, itemKind: nameof(BaseWindow)))
            {
                throw;
            }
        }
    }

    // AoWBaseWin.pas:341
    public virtual void SetImageLibraryFrame(InterfaceImageLibrary? imageLibrary)
    {
        if (imageLibrary != base.ImageLibraryFrame)
        {
            Valid = false;
            base.ImageLibraryFrame = imageLibrary;
        }
    }

    // AoWBaseWin.pas:350
    public virtual void SetImageLibraryTexture(InterfaceImageLibrary? imageLibrary)
    {
        if (imageLibrary != base.ImageLibraryTexture)
        {
            Valid = false;
            base.ImageLibraryTexture = imageLibrary;
        }
    }

    // AoWBaseWin.pas:79
    public void SetImageLibraryIndexFrame(int imageIndex)
    {
        if (imageIndex != base.ImageLibraryIndexFrame)
        {
            base.ImageLibraryIndexFrame = imageIndex;
            Valid = false;
        }
    }

    // AoWBaseWin.pas:88
    public void SetImageLibraryIndexTexture(int imageIndex)
    {
        if (imageIndex != base.ImageLibraryIndexTexture)
        {
            base.ImageLibraryIndexTexture = imageIndex;
            Valid = false;
        }
    }

    // AoWBaseWin.pas:359
    public void SetManager(WindowManager? windowManager) => SetOwner(windowManager);

    [Published]
    public override InterfaceImageLibrary? ImageLibraryFrame { get => base.ImageLibraryFrame; set => SetImageLibraryFrame(value); }

    [Published]
    public override InterfaceImageLibrary? ImageLibraryTexture { get => base.ImageLibraryTexture; set => SetImageLibraryTexture(value); }

    [Published]
    public override int ImageLibraryIndexFrame { get => base.ImageLibraryIndexFrame; set => SetImageLibraryIndexFrame(value); }

    [Published]
    public override int ImageLibraryIndexTexture { get => base.ImageLibraryIndexTexture; set => SetImageLibraryIndexTexture(value); }
}
