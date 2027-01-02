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
    private bool _pendingFullscreen;
    private bool _hasFullscreenPick;
    private bool _pendingLargeTitle = true;
    private bool _hasLargeTitlePick;
    private int? _pickedScale;
    private int? _shownScale;
    private int _sceneWidth;
    private int _sceneHeight;
    private bool _isTitleScene;

    public bool ModeChanged { get; private set; }
    public int Scale { get; private set; } = 1;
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
            _hasFullscreenPick = false;
            _hasLargeTitlePick = false;
            _pendingLargeTitle = LargeTitleScreen;
        }

        ReadLiveControls();
        UpdateModeControls();
        UpdateModes(preserveSelection: !opening);
        Window.Visible = true;
    }

    public void DesktopChanged()
    {
        if (Window is { Visible: true })
        {
            ReadLiveControls();
            UpdateModeControls();
            UpdateModes();
        }

        if (GameHost.MainFormOrNull is { } currentForm && currentForm.Display.Host.Fullscreen && _fullScreen != ScreenMode.Windowed)
        {
            (int width, int height) = FullscreenApplySize();
            if (width != currentForm.Display.BackSurfaceWidth || height != currentForm.Display.BackSurfaceHeight)
            {
                ModeChanged = true;
            }
        }
    }

    private void ReadLiveControls()
    {
        if (GameHost.MainFormOrNull is { } form)
        {
            if (!_hasFullscreenPick)
            {
                _pendingFullscreen = form.Display.Host.FullscreenForDialog;
            }

            if (!_hasLargeTitlePick)
            {
                _pendingLargeTitle = LargeTitleScreen;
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
        (int desktopWidth, int desktopHeight) = host.DesktopSize;
        (int outputWidth, int outputHeight) = _pendingFullscreen && !host.Fullscreen ? (desktopWidth, desktopHeight) : host.OutputSize;
        (int minimumWidth, int minimumHeight) = host.MinimumImage;
        _choices = VideoScale.Choices(outputWidth, outputHeight, desktopWidth, desktopHeight, minimumWidth, minimumHeight, fullscreen: _pendingFullscreen);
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
            string entry = PortMessage.Format(PortText.VideoScale, arguments: [choice.Scale, choice.Width, choice.Height]);
            _ = DisplayModesList.Items.AddObject(entry, item: IntToObject(choice.Scale));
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

    public void VideoDialogCreate() { }

    public void CloseButClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        Window.Visible = false;
    }

    public void ApplyBtnClick()
    {
        if (GameHost.MainFormOrNull is { } form)
        {
            form.Display.Host.NoteDisplayModeChosenByPlayer();
            form.Display.Host.NoteScaleChosenByPlayer();
        }

        ApplySelectedMode();
    }

    internal void ApplySelectedMode()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (GameHost.MainFormOrNull is not { } form || SelectedScale() is not int selectedScale)
        {
            return;
        }

        IDisplayHost host = form.Display.Host;
        if (selectedScale == host.RequestedScale && _pendingFullscreen == host.FullscreenForDialog)
        {
            AcceptPicks(selectedScale);
            UpdateModes();
            return;
        }

        Scale = selectedScale;
        if (_pendingFullscreen)
        {
            SetPlayScene();
        }

        bool changeMode = host.FullscreenCapability == FullscreenCapability.Changeable && _pendingFullscreen != host.Fullscreen;
        _fullScreen = _pendingFullscreen ? ScreenMode.Game : ScreenMode.Windowed;
        if (_pendingFullscreen)
        {
            _lastFullscreenMode = ScreenMode.Game;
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
        _hasFullscreenPick = false;
        _hasLargeTitlePick = false;
    }

    public void FullscreenCBChange(CheckBox sender)
    {
        if (GameHost.MainFormOrNull is { } form && form.Display.Host.FullscreenCapability != FullscreenCapability.Changeable)
        {
            sender.Checked = _pendingFullscreen;
            return;
        }

        UI.General.PlayButtonSound(sender.Checked ? ButtonSound.Check : ButtonSound.Uncheck);
        _hasFullscreenPick = true;
        _pendingFullscreen = sender.Checked;
        UpdateModeControls();
        UpdateModes();
    }

    public void LargeTitleCBChange(CheckBox sender)
    {
        UI.General.PlayButtonSound(sender.Checked ? ButtonSound.Check : ButtonSound.Uncheck);
        _hasLargeTitlePick = true;
        _pendingLargeTitle = sender.Checked;
        LargeTitleScreen = sender.Checked;
        if (_isTitleScene && GameHost.MainFormOrNull is { } form && form.Display.Host.Fullscreen)
        {
            ModeChanged = true;
        }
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

    private void UpdateModeControls()
    {
        FullscreenCapability capability = GameHost.MainFormOrNull?.Display.Host.FullscreenCapability ?? FullscreenCapability.Changeable;
        bool visible = capability != FullscreenCapability.Hidden;
        FullscreenCheckBox.Visible = visible;
        FullscreenCheckBox.Valid = capability == FullscreenCapability.Changeable;
        FullscreenCheckBox.Checked = _pendingFullscreen;
        FullscreenLabel.Visible = visible;
        bool largeTitleVisible = capability == FullscreenCapability.Changeable;
        LargeTitleCheckBox.Visible = largeTitleVisible;
        LargeTitleCheckBox.Valid = largeTitleVisible && _pendingFullscreen;
        LargeTitleCheckBox.Checked = _pendingLargeTitle;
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

    internal static void SetVideoScale(VideoDialog dialog, int scale)
    {
        dialog.Scale = Math.Max(1, scale);
        if (dialog._fullScreen == ScreenMode.Game)
        {
            dialog.ModeChanged = true;
        }
    }

    internal readonly record struct SceneState(
        ScreenMode FullScreen,
        ScreenMode LastFullscreen,
        int SceneWidth,
        int SceneHeight,
        bool IsTitleScene,
        bool ModeChanged,
        int Scale,
        (int Width, int Height) BackSurface);

    internal SceneState CaptureScene()
        => new(
            _fullScreen,
            LastFullscreen: _lastFullscreenMode,
            SceneWidth: _sceneWidth,
            SceneHeight: _sceneHeight,
            IsTitleScene: _isTitleScene,
            ModeChanged: ModeChanged,
            Scale: Scale,
            BackSurface: BackSurfaceSize());

    internal void RestoreScene(SceneState scene)
    {
        _fullScreen = scene.FullScreen;
        _lastFullscreenMode = scene.LastFullscreen;
        _sceneWidth = scene.SceneWidth;
        _sceneHeight = scene.SceneHeight;
        _isTitleScene = scene.IsTitleScene;
        Scale = scene.Scale;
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
