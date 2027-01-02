using Aow.Game.Host;
using Aow.Game.UI.Dialogs;

namespace Aow.Game.UI.Commands;

/// <summary>One row of the video settings. The pick counts at once, without Apply.</summary>
internal sealed class ScaleCommand(UIContext ui, VideoScaleChoice choice) : GameCommand(ui)
{
    public override string Text => VideoDialog.ScaleText(choice);

    public override bool IsPossible => CommandReach.Everywhere(UI, open: UI.VideoDialog.Window);

    public override bool IsChecked => GameHost.MainFormOrNull?.Display.Host.Scale == choice.Scale;

    protected override void Execute() => UI.VideoDialog.PickScale(choice.Scale);
}
