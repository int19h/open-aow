using Aow.Game.Draw;
using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

public sealed partial class CampaignJoinDialog
{
    private const int PictureWidth = WindowManager.FullImageWidth;

    // On an image lower than 480 rows (issue 778) the page takes the height of the image. Its picture stays bound to
    // the lower edge, so the text scrolls over the floor of the hall, and the hall loses its upper part.
    public override void Loaded()
    {
        base.Loaded();
        CharacterGenerationPanel.SmallLayout = CharacterGenerationPanel.TakeImageHeight;
        CharacterGenerationPanel.LayoutSwitched += (_, _) => PlacePicture();
    }

    private void PlacePicture()
    {
        WindowManager manager = UI.General.Manager;
        CharacterGenerationPanel.TextureArea = manager.IsSmallImage
            ? new SizedRectangle(0, manager.WinHeight - WindowManager.FullImageHeight, PictureWidth, WindowManager.FullImageHeight)
            : null;
    }
}
