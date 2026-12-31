namespace Aow.Game.UI.Dialogs;

public sealed partial class HeroInfoDialog
{
    // The frame with the wings ends this far above the lower edge of the window.
    private const int EmptyFrameRows = 34;

    public override void Loaded()
    {
        base.Loaded();
        Window.EmptyBottomRows = EmptyFrameRows;
    }
}
