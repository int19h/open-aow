using Aow.Game.Draw;
using Aow.Game.Host;
using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

public sealed partial class VideoDialog
{
    public void ApplyMode()
    {
        if (!ModeChanged || GameHost.MainFormOrNull is not { } form)
        {
            return;
        }

        ModeChanged = false;
        if (_fullScreen == ScreenMode.Windowed || !form.Display.Host.Fullscreen)
        {
            ChangeResolution(0, 0);
        }
        else
        {
            (int width, int height) = FullscreenApplySize();
            ChangeResolution(width, height);
        }
    }

    private (int Width, int Height) FullscreenApplySize()
        => _fullScreen == ScreenMode.Title && _isTitleScene
            ? FullscreenTitleSize()
            : _sceneWidth > 0 && _sceneHeight > 0
                ? FitToOutput(_sceneWidth, _sceneHeight)
                : ScaleSize();

    private static (int Width, int Height) ScaleSize()
    {
        if (GameHost.MainFormOrNull is not { } form)
        {
            return (640, 480);
        }

        IDisplayHost host = form.Display.Host;
        (int outputWidth, int outputHeight) = host.Fullscreen ? host.OutputSize : host.DesktopSize;
        return (Math.Max(1, outputWidth / host.Scale), Math.Max(1, outputHeight / host.Scale));
    }

    /// <summary>The full screen title uses the wide W by 480 rule when Large Title Screen is on,
    /// and the game's chosen scale when it is off.</summary>
    public (int Width, int Height) FullscreenTitleSize()
    {
        if (GameHost.MainFormOrNull is not { } form)
        {
            return (640, 480);
        }

        if (!LargeTitleScreen)
        {
            return ScaleSize();
        }

        IDisplayHost host = form.Display.Host;
        (int outputWidth, int outputHeight) = host.Fullscreen ? host.OutputSize : host.DesktopSize;
        return TitleRuleSize(outputWidth, outputHeight);
    }

    private static (int Width, int Height) TitleRuleSize(int outputWidth, int outputHeight)
    {
        int scale = Math.Max(1, Math.Min(outputWidth / WindowManager.FullImageWidth, outputHeight / WindowManager.FullImageHeight));
        return (Math.Max(1, outputWidth / scale), WindowManager.FullImageHeight);
    }

    // Explicit scenes keep their stored size when it fits, and otherwise take the largest old size
    // that fits. This is separate from the player's scale, which rules play and ordinary scenes.
    private static (int Width, int Height) FitToOutput(int width, int height)
    {
        if (GameHost.MainFormOrNull is not { } form)
        {
            return (width, height);
        }

        IDisplayHost host = form.Display.Host;
        (int outputWidth, int outputHeight) = host.Fullscreen ? host.OutputSize : host.DesktopSize;
        if (width > 0 && height > 0 && width <= outputWidth && height <= outputHeight)
        {
            return (width, height);
        }

        IReadOnlyList<(int Width, int Height)> sizes = host.FullscreenSizes ?? [(640, 480), (800, 600), (1_024, 768), (1_280, 1_024)];
        (int Width, int Height)? best = null;
        long bestArea = -1;
        foreach ((int candidateWidth, int candidateHeight) in sizes)
        {
            if (candidateWidth > 0 && candidateHeight > 0 && candidateWidth <= outputWidth && candidateHeight <= outputHeight)
            {
                long area = (long)candidateWidth * candidateHeight;
                if (area >= bestArea)
                {
                    bestArea = area;
                    best = (candidateWidth, candidateHeight);
                }
            }
        }

        return best ?? TitleRuleSize(outputWidth, outputHeight);
    }

    public void ChangeResolution(int width, int height)
    {
        IGameHost? form = GameHost.MainForm;
        if (form is null)
        {
            return;
        }

        Display display = form.Display;
        if (width != 0)
        {
            if (display.Host.Fullscreen)
            {
                if (width != display.BackSurfaceWidth || height != display.BackSurfaceHeight)
                {
                    display.ResizeBackSurfaces(width, height);
                    UI.MapWindow.MapViewer?.ResetStaticSurface();
                    if (Window.Visible)
                    {
                        Window.FreeBackSurface();
                    }
                }
            }
            else
            {
                _ = display.SwapDisplayController();
            }
        }
        else if (display.Host.Fullscreen)
        {
            _ = display.SwapDisplayController();
        }
        else
        {
            (int clientWidth, int clientHeight) = display.Host.ClientSize;
            display.ResizeBackSurfaces(clientWidth, clientHeight);
        }

        UpdateModes();
    }

    /// <summary>The size a switch to full screen takes. The title and explicit scenes keep their
    /// rules. Every other scene is the real output divided by the applied scale.</summary>
    public (int Width, int Height) FullscreenSize()
        => _isTitleScene
            ? FullscreenTitleSize()
            : _sceneWidth > 0 && _sceneHeight > 0
                ? FitToOutput(_sceneWidth, _sceneHeight)
                : ScaleSize();

    public int CurrentMode()
    {
        if (GameHost.MainFormOrNull is not { } form)
        {
            return -1;
        }

        int scale = form.Display.Host.Scale;
        for (int i = 0; i < _choices.Count; i++)
        {
            if (_choices[i].Scale == scale)
            {
                return i;
            }
        }

        return -1;
    }
}
