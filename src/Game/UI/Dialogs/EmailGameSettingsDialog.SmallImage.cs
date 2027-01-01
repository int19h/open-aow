namespace Aow.Game.UI.Dialogs;

// The window on an image that is lower than the window (issue 791). The heading of the addresses goes up with the lower
// edge, so the name of the game goes up by half of that and stays clear of it.
public sealed partial class EmailGameSettingsDialog
{
    public override void Loaded()
    {
        base.Loaded();
        Window.SmallLayout = ArrangeSmall;
    }

    private void ArrangeSmall()
    {
        int lift = Math.Max(0, val2: Window.WinHeight - Window.WindowManager.WinHeight) / 2;
        NamedControl("EmailGameNameLbl").Alignment.TopOffset -= lift;
        NamedControl("NamePnl").Alignment.TopOffset -= lift;
    }
}
