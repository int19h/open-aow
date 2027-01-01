namespace Aow.Game.UI.Dialogs;

// The layout for an image lower than 480 rows (issue 778). The rows that are missing go from the picture of the
// place: the panels below it start higher and keep their height.
public sealed partial class ProductionScreen
{
    // The heights in the full layout.
    private int FullWindowHeight { get; set; }
    private int FullPictureHeight { get; set; }

    public override void Loaded()
    {
        base.Loaded();
        LoopQueueCheckBox.RequiresTap = true;
        FullWindowHeight = Window.WinHeight;
        FullPictureHeight = MapView.WinHeight;
        Window.SmallLayout = ArrangeSmall;
    }

    private void ArrangeSmall()
    {
        int missingRows = FullWindowHeight - Window.WindowManager.WinHeight;
        if (missingRows <= 0)
        {
            return;
        }

        InfoPanel.Alignment.TopOffset -= missingRows;
        ActivityPanel.Alignment.TopOffset -= missingRows;
        MapView.WinHeight -= missingRows;
        // The pillars stand beside the panel of the overview. They have no room when it starts higher.
        NamedControl("LPillar").Visible = false;
        NamedControl("RPillar").Visible = false;
    }
}
