namespace Aow.Game.UI.Dialogs;

public sealed partial class HeroInfoDialog
{
    public override void Loaded()
    {
        base.Loaded();
        Window.EmptyBottomRows = UIGraphics.WingedFrameEmptyRows;
    }
}
