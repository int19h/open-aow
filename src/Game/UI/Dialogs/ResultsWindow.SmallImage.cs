namespace Aow.Game.UI.Dialogs;

public sealed partial class ResultsWindow
{
    // The portraits and the buttons are bound to the lower edge of the page, and the chart ends far above them.
    public override void Loaded()
    {
        base.Loaded();
        ResultsPanel.SmallLayout = ResultsPanel.TakeImageHeight;
    }
}
