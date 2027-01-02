using System.Buffers.Binary;
using Aow.Game.Draw;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 799. What a frame draws over the last one is the same as a redraw of the whole image.</summary>
internal static class WholeRedrawCheck
{
    /// <summary>
    /// Draws one frame and then the whole image again in the same state, and notes the pixels that differ. The redraw
    /// leaves the map as it is. Only the mark under the current player and the animated pictures of the windows move with it, and they are left out.
    /// </summary>
    public static void NoteFaults(MainForm form, string place, List<string> faults, Window? moving = null)
    {
        WindowManager manager = form.UI.General.Manager;
        WindowLayoutCheck.Draw(form, pictureName: place);
        ushort[] shown = Pixels(form);
        // The same frame once more, so the animations of the map stay where they are.
        manager.IsDrawn = false;
        manager.DrawSurface(form.Display.ActiveDisplayController!.GetSurface(1));
        ushort[] whole = Pixels(form);
        Frame currentPlayer = form.UI.TaskBar.CombatPanel.Visible ? form.UI.TaskBar.CombatPlayerIndicatorFrame : form.UI.TaskBar.PlayerIndicatorFrame;
        Rect[] leftOut = [AreaOf(currentPlayer), .. moving is null ? [] : new[] { AreaOf(moving) },
            .. AnimatedImages(form)];
        (int X, int Y)[] wrong = [.. Enumerable.Range(0, count: whole.Length).Where(index => shown[index] != whole[index])
            .Select(index => (X: index % manager.WinWidth, Y: index / manager.WinWidth)).Where(pixel => !leftOut.Any(area => pixel.X >= area.Left && pixel.X < area.Right && pixel.Y >= area.Top && pixel.Y < area.Bottom))];
        if (wrong.Length > 0)
        {
            faults.Add($"{place}: {wrong.Length} pixels are wrong, at {wrong.Min(static pixel => pixel.X)},{wrong.Min(static pixel => pixel.Y)} to {wrong.Max(static pixel => pixel.X)},{wrong.Max(static pixel => pixel.Y)}");
        }
    }

    internal static IEnumerable<Rect> AnimatedImages(MainForm form)
        => form.UI.General.Manager.Children.OfType<Window>().Where(static window => window.Visible).SelectMany(WindowLayoutCheck.Walk)
            .OfType<Image>().Where(static image => image is { Visible: true, Animate: true }).Select(AreaOf);

    internal static Rect AreaOf(UIComponent control)
        => new(control.AbsoluteLeft, control.AbsoluteTop, control.AbsoluteLeft + control.WinWidth, control.AbsoluteTop + control.WinHeight);

    internal static ushort[] Pixels(MainForm form)
    {
        Surface back = form.Display.ActiveDisplayController!.GetSurface(1)!;
        SurfaceLock surfaceLock = back.Lock();
        Assert.True(surfaceLock.IsReady);
        LockedSurface surface = surfaceLock.Surface;
        ushort[] pixels = new ushort[surface.Width * surface.Height];
        for (int y = 0; y < surface.Height; y++)
        {
            for (int x = 0; x < surface.Width; x++)
            {
                pixels[(y * surface.Width) + x] = BinaryPrimitives.ReadUInt16LittleEndian(surface.Data.AsSpan(surface.DataIndex + (y * surface.Pitch) + (x * 2)));
            }
        }

        _ = back.Unlock();
        return pixels;
    }
}
