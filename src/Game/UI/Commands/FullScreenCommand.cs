using Aow.Game.Host;
using Aow.Game.UI.Dialogs;

namespace Aow.Game.UI.Commands;

/// <summary>Changes between the full screen and a window, as Alt+Enter does. Like that key it also works over a dialog.</summary>
internal sealed class FullScreenCommand(UIContext ui) : GameCommand(ui)
{
    public override string Text => UI.VideoDialog.FullscreenLabel.Text;

    public override bool IsPossible => !UI.IntroScene.Window.Visible;

    public override bool IsChecked => GameHost.MainFormOrNull?.Display.Host.Fullscreen == true;

    public override CommandShortcut? Shortcut => new('f', WithControl: true);

    protected override void Execute() => VideoDialog.SwitchFullscreen();
}
