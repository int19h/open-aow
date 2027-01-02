using Aow.Game.Audio;
using Aow.Game.Host;
using Aow.Game.Saves;
using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

public sealed partial class TitleScene
{
    public void PlayMusic()
    {
        SongPlayer? player = AudioHost.SongPlayer;
        if (!(player.CurrentIndex >= 0 && player.CurrentIndex < player.Songs.Count && player.Songs[player.CurrentIndex] == "SONGS\\TITLE.IT"))
        {
            player.Songs.Clear();
            _ = player.Songs.Add("SONGS\\TITLE.IT");
            _ = player.Play(0);
        }
    }

    public void ShowScene(bool playsMusic)
    {
        if (playsMusic)
        {
            PlayMusic();
        }

        UI.General.Manager.OverlayPriority = 0;
        TitleSceneImages.LoadDiscardableImageData();
        UI.VideoDialog.SetTitleScene();
        VideoDialog.SetVideoMode(UI.VideoDialog, fullScreen: VideoDialog.ScreenMode.Title);
        UI.VideoDialog.ApplyMode();
        GameHost.MainForm.Display.SetFrameRate(30);
        GameHost.MainForm.DisplayController.UseVerticalBlank = true;
        _redrawBackground = true;
        _pressedButton = _hoverButton = null;
        _font = _creditsFont = UI.Fonts.Age15WhiteOnGrey;
        Window.WindowManager.ImageLibraryIndexTBack = 4;
        Window.Visible = true;
    }

    public void WindowHide()
    {
        Window.WindowManager.ImageLibraryIndexTBack = 0;
        GameHost.MainFormOrNull?.Display.SetFrameRate(30);
        if (GameHost.MainFormOrNull is { } form)
        {
            form.DisplayController.UseVerticalBlank = false;
        }

        Window.Visible = false;
        TitleSceneImages.ReleaseDiscardableImageData();
    }

    public void WindowMouseUp(MouseButton button, ShiftStates shift, int x, int y)
    {
        _mouseX = x;
        _mouseY = y;
        if (HitTest() == _pressedButton && _pressedButton is { } pressed)
        {
            _selectedButton = pressed;
            switch (_selectedButton)
            {
                case TitleButton.Scenario:
                    Window.Visible = false;
                    UI.General.PlayButtonSound(ButtonSound.Click);
                    UI.MultiWindow.Execute("");
                    break;
                case TitleButton.Campaign:
                    if (!UI.Engine.Demo)
                    {
                        Window.Visible = false;
                        UI.General.PlayButtonSound(ButtonSound.Click);
                        ShowFactionSelection(UI.FactionSelectionWindow);
                    }
                    else
                    {
                        UI.MessageDialog.ShowDemoMessage();
                    }

                    break;
                case TitleButton.Tutorial:
                    {
                        string tutorial = FileBoundary.ReadName($"{UI.Engine.StartupDirectory}Scenario\\Custom\\TUTORIAL.HSM");
                        (bool Loaded, FileLogRecord? Record) loaded = General.LoadGame(UI.General, name: tutorial);
                        if (loaded.Loaded && UI.Engine.StrategicMapOrNull is { } map)
                        {
                            map.FixedLeaders = true;
                            General.StartGame(UI.General);
                            Window.Visible = false;
                        }
                        else
                        {
                            UI.FileDialogWindow.PresentLoadFailure(tutorial, recorded: loaded.Record);
                        }
                    }

                    break;
                case TitleButton.LoadGame:
                    UI.General.PlayButtonSound(ButtonSound.Click);
                    UI.FileDialogWindow.Mode = FileDialogMode.Load;
                    UI.FileDialogWindow.Window.Visible = true;
                    break;
                case TitleButton.Exit:
                    Window.Visible = false;
                    UI.General.PlayButtonSound(ButtonSound.Click);
                    if (UI.Engine.Demo)
                    {
                        UI.TitleWindow.ShowExitSplash();
                    }
                    else
                    {
                        _ = GameHost.MainForm.CloseRequested();
                    }

                    break;
                default:
                    break;
            }
        }
        _pressedButton = null;
    }
}
