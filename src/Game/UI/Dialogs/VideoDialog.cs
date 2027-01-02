using Aow.Game.Host;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Rtl;
using Aow.Rtl.Localize;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.UI.Dialogs;

public sealed partial class VideoDialog(UIContext ui) : UIModule(ui)
{
    public Window Window { get; private set; } = null!;
    public ListBox DisplayModesList { get; private set; } = null!;
    public CheckBox FullscreenCheckBox { get; private set; } = null!;
    public CheckBox LargeTitleCheckBox { get; private set; } = null!;
    public Label ScalesLabel { get; private set; } = null!;
    public Label FullscreenLabel { get; private set; } = null!;
    public Label LargeTitleLabel { get; private set; } = null!;
    public Panel ScalesPanel { get; private set; } = null!;

    private IReadOnlyList<VideoScaleChoice> _choices = [];
    private ScreenMode _fullScreen;
    private ScreenMode _lastFullscreenMode;
    private bool? _pendingFullscreen;
    private bool? _largeTitlePick;
    private int? _pickedScale;
    private int? _shownScale;
    private int _sceneWidth;
    private int _sceneHeight;
    private bool _isTitleScene;

    public bool ModeChanged { get; private set; }
    public bool LargeTitleScreen { get; set; } = true;

    // The pyre, the splash and the intro keep an explicit scene size. Play and the scale list use
    // SetPlayScene instead, so their full screen picture follows the real output and the chosen scale.
    public void SetSceneSize(int width, int height)
    {
        _isTitleScene = false;
        _sceneWidth = width;
        _sceneHeight = height;
        if (_fullScreen == ScreenMode.Title)
        {
            ModeChanged = true;
        }
    }

    public void SetPlayScene()
    {
        _isTitleScene = false;
        _sceneWidth = 0;
        _sceneHeight = 0;
        if (_fullScreen == ScreenMode.Title)
        {
            ModeChanged = true;
        }
    }

    public void SetTitleScene()
    {
        _isTitleScene = true;
        if (_fullScreen == ScreenMode.Title)
        {
            ModeChanged = true;
        }
    }

    public void ShowModes()
    {
        bool opening = !Window.Visible;
        if (opening)
        {
            _pendingFullscreen = null;
            _largeTitlePick = null;
        }

        UpdateModeControls();
        UpdateModes(preserveSelection: !opening);
        Window.Visible = true;
    }

    public void DesktopChanged()
    {
        if (Window is { Visible: true })
        {
            UpdateModeControls();
            UpdateModes();
        }

        if (GameHost.MainFormOrNull is { } currentForm && currentForm.Display.Host.Fullscreen)
        {
            // macOS changes the mode after the switch returns, so the switch still saw the window. A picture, a splash and the
            // film have a size of their own and keep it.
            bool hasOwnSize = !_isTitleScene && _sceneWidth > 0 && _sceneHeight > 0;
            if (!hasOwnSize)
            {
                RestoreFullscreenMode();
            }

            if (_fullScreen == ScreenMode.Windowed)
            {
                return;
            }

            (int width, int height) = FullscreenApplySize();
            if (width != currentForm.Display.BackSurfaceWidth || height != currentForm.Display.BackSurfaceHeight)
            {
                ModeChanged = true;
            }
        }
    }

    internal void RestoreFullscreenMode()
    {
        if (_fullScreen == ScreenMode.Windowed)
        {
            _fullScreen = _lastFullscreenMode != ScreenMode.Windowed
                ? _lastFullscreenMode
                : _isTitleScene ? ScreenMode.Title : ScreenMode.Game;
        }
    }

    public void UpdateModes(bool preserveSelection = true)
    {
        if (GameHost.MainFormOrNull is not { } form)
        {
            return;
        }

        if (!preserveSelection)
        {
            _pickedScale = null;
            _shownScale = null;
        }
        else if (SelectedScale() is int visibleScale && visibleScale != _shownScale)
        {
            _pickedScale = visibleScale;
        }

        IDisplayHost host = form.Display.Host;
        int selectedScale = host.Scale;
        _choices = Choices(host, isFullscreen: PendingFullscreen());
        if (_pickedScale is int pickedScale && _choices.Any(choice => choice.Scale == pickedScale))
        {
            selectedScale = pickedScale;
        }
        else
        {
            _pickedScale = null;
        }

        DisplayModesList.Items.Clear();
        foreach (VideoScaleChoice choice in _choices)
        {
            _ = DisplayModesList.Items.AddObject(ScaleText(choice), item: IntToObject(choice.Scale));
        }

        int current = CurrentMode();
        if (current >= 0)
        {
            string currentText = ShownCase.Lower(UI.Engine.TranslateResourceString(s_currentText));
            VideoScaleChoice choice = _choices[current];
            DisplayModesList.Items[current] = PortMessage.Format(PortText.VideoScaleCurrent, arguments: [choice.Scale, choice.Width, choice.Height, currentText]);
        }

        _shownScale = selectedScale;
        DisplayModesList.Selected = IndexOfScale(selectedScale);
    }

    /// <summary>The scales that this output has room for, each with the picture it gives.</summary>
    internal static IReadOnlyList<VideoScaleChoice> Choices(IDisplayHost host, bool isFullscreen)
    {
        (int desktopWidth, int desktopHeight) = host.DesktopSize;
        (int outputWidth, int outputHeight) = isFullscreen && !host.Fullscreen ? (desktopWidth, desktopHeight) : host.OutputSize;
        (int minimumWidth, int minimumHeight) = host.MinimumImage;
        return VideoScale.Choices(outputWidth, outputHeight, desktopWidth, desktopHeight, minimumWidth, minimumHeight, fullscreen: isFullscreen);
    }

    internal static string ScaleText(VideoScaleChoice choice)
        => PortMessage.Format(PortText.VideoScale, arguments: [choice.Scale, choice.Width, choice.Height]);

    /// <summary>Applies a scale that the player picked outside of this dialog. An open dialog shows it and drops a pick that waits for Apply.</summary>
    internal void PickScale(int scale)
    {
        if (GameHost.MainFormOrNull is not { } form)
        {
            return;
        }

        IDisplayHost host = form.Display.Host;
        if (scale == host.RequestedScale)
        {
            UpdateModes(preserveSelection: false);
            return;
        }

        host.NoteScaleChosenByPlayer();
        host.Scale = scale;
        UpdateModes(preserveSelection: false);
        (int width, int height) = host.Fullscreen ? FullscreenApplySize() : (0, 0);
        ChangeResolution(width, height);
    }

    /// <summary>Alt+Enter and the menu of the system: the player chooses the other mode.</summary>
    public static void SwitchFullscreen()
    {
        if (GameHost.MainFormOrNull is { } form)
        {
            // The note is set before the switch.
            form.Display.Host.NoteDisplayModeChosenByPlayer();
            _ = form.Display.SwapDisplayController();
        }
    }

    public void VideoDialogCreate() { }

    public void CloseButClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Window.Visible = false;
    }

    public void ApplyBtnClick() => ApplySelectedMode();

    internal void ApplySelectedMode()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (GameHost.MainFormOrNull is not { } form || SelectedScale() is not int selectedScale)
        {
            return;
        }

        if (SelectedScale() is int visibleScale && visibleScale != _shownScale)
        {
            _pickedScale = visibleScale;
        }

        IDisplayHost host = form.Display.Host;
        bool pendingFullscreen = PendingFullscreen();
        bool scaleChanged = _pickedScale is int pickedScale && pickedScale == selectedScale && selectedScale != host.RequestedScale;
        bool modeChanged = _pendingFullscreen is bool pendingMode && pendingMode != host.FullscreenForDialog;
        bool largeTitleChanged = _largeTitlePick is bool largeTitle && largeTitle != LargeTitleScreen;
        if (!scaleChanged && !modeChanged && !largeTitleChanged)
        {
            AcceptPicks(selectedScale);
            UpdateModes();
            return;
        }

        if (scaleChanged)
        {
            host.NoteScaleChosenByPlayer();
        }

        if (modeChanged)
        {
            host.NoteDisplayModeChosenByPlayer();
        }

        if (largeTitleChanged)
        {
            LargeTitleScreen = _largeTitlePick!.Value;
            host.NoteLargeTitleChosenByPlayer();
            if (_isTitleScene && host.Fullscreen)
            {
                ModeChanged = true;
            }
        }

        if (pendingFullscreen && (scaleChanged || modeChanged))
        {
            SetPlayScene();
            _lastFullscreenMode = ScreenMode.Game;
        }

        bool changeMode = host.FullscreenCapability == FullscreenCapability.Changeable && pendingFullscreen != host.Fullscreen;
        if (scaleChanged || modeChanged)
        {
            _fullScreen = pendingFullscreen ? ScreenMode.Game : ScreenMode.Windowed;
        }
        if (changeMode)
        {
            _ = form.Display.SwapDisplayController();
        }

        host.Scale = selectedScale;
        AcceptPicks(selectedScale);
        (int width, int height) = host.Fullscreen ? FullscreenApplySize() : (0, 0);
        ChangeResolution(width, height);
    }

    private void AcceptPicks(int shownScale)
    {
        _pickedScale = null;
        _shownScale = shownScale;
        _pendingFullscreen = null;
        _largeTitlePick = null;
    }

    public void FullscreenCBChange(CheckBox sender)
    {
        if (GameHost.MainFormOrNull is { } form && form.Display.Host.FullscreenCapability != FullscreenCapability.Changeable)
        {
            sender.Checked = PendingFullscreen();
            return;
        }

        UI.General.PlayButtonSound(sender.Checked ? ButtonSound.Check : ButtonSound.Uncheck);
        _pendingFullscreen = sender.Checked;
        UpdateModeControls();
        UpdateModes();
    }

    public void LargeTitleCBChange(CheckBox sender)
    {
        UI.General.PlayButtonSound(sender.Checked ? ButtonSound.Check : ButtonSound.Uncheck);
        _largeTitlePick = sender.Checked;
    }

    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        UI.General.Manager.Aligned = false;
        if (key == VirtualKey.Escape)
        {
            Window.Visible = false;
        }
    }

    public void DlgShow() => ShowModes();

    private bool PendingFullscreen() => _pendingFullscreen ?? GameHost.MainFormOrNull?.Display.Host.FullscreenForDialog ?? false;

    private void UpdateModeControls()
    {
        FullscreenCapability capability = GameHost.MainFormOrNull?.Display.Host.FullscreenCapability ?? FullscreenCapability.Changeable;
        bool pendingFullscreen = PendingFullscreen();
        bool visible = capability != FullscreenCapability.Hidden;
        FullscreenCheckBox.Visible = visible;
        FullscreenCheckBox.Valid = capability == FullscreenCapability.Changeable;
        FullscreenCheckBox.Checked = pendingFullscreen;
        FullscreenLabel.Visible = visible;
        bool largeTitleVisible = capability == FullscreenCapability.Changeable;
        LargeTitleCheckBox.Visible = largeTitleVisible;
        LargeTitleCheckBox.Valid = largeTitleVisible && pendingFullscreen;
        LargeTitleCheckBox.Checked = _largeTitlePick ?? LargeTitleScreen;
        LargeTitleLabel.Visible = largeTitleVisible;
        Window.WinHeight = visible ? largeTitleVisible ? 312 : 280 : 248;
        ScalesPanel.Alignment.BottomOffset = visible ? 82 : 50;
    }

    private int? SelectedScale()
        => DisplayModesList.Selected >= 0 && DisplayModesList.Selected < DisplayModesList.Items.Count
            ? ObjectToInt(DisplayModesList.Items.Objects[DisplayModesList.Selected])
            : null;

    private int IndexOfScale(int scale)
    {
        for (int i = 0; i < _choices.Count; i++)
        {
            if (_choices[i].Scale == scale)
            {
                return i;
            }
        }

        return _choices.Count - 1;
    }

    private static readonly string s_currentText = "Current";

    internal readonly record struct SceneState(
        ScreenMode FullScreen,
        ScreenMode LastFullscreen,
        int SceneWidth,
        int SceneHeight,
        bool IsTitleScene,
        bool ModeChanged,
        (int Width, int Height) BackSurface);

    internal SceneState CaptureScene()
        => new(
            _fullScreen,
            LastFullscreen: _lastFullscreenMode,
            SceneWidth: _sceneWidth,
            SceneHeight: _sceneHeight,
            IsTitleScene: _isTitleScene,
            ModeChanged: ModeChanged,
            BackSurface: BackSurfaceSize());

    internal void RestoreScene(SceneState scene)
    {
        _fullScreen = scene.FullScreen;
        _lastFullscreenMode = scene.LastFullscreen;
        _sceneWidth = scene.SceneWidth;
        _sceneHeight = scene.SceneHeight;
        _isTitleScene = scene.IsTitleScene;
        ModeChanged = scene.ModeChanged || BackSurfaceSize() != scene.BackSurface;
    }

    private static (int Width, int Height) BackSurfaceSize()
        => GameHost.MainFormOrNull is { } form ? (form.Display.BackSurfaceWidth, form.Display.BackSurfaceHeight) : default;

    internal static void SetVideoMode(VideoDialog dialog, ScreenMode fullScreen)
    {
        if (fullScreen != ScreenMode.Windowed)
        {
            dialog._lastFullscreenMode = fullScreen;
        }

        if (fullScreen != dialog._fullScreen)
        {
            dialog._fullScreen = fullScreen;
            dialog.ModeChanged = true;
        }
    }

    public enum ScreenMode : byte
    {
        Windowed = 0, Game = 1, Title = 2
    }
}
