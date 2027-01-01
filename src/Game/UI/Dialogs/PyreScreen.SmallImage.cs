using Aow.Game.Session;
using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

// The defeat and the victory on an image lower than 480 rows (issue 778). The picture goes up together with the
// text, so the text stands on the same part of the picture as on a full image.
public sealed partial class PyreScreen
{
    // The place of the fire below the still upper part of its picture, and the way of the text up to its last row.
    private const int FireTop = 43;
    private const int TextStartTop = 457;
    private const int TextTop = 400;

    // The text of the victory ends in this row of its picture, with a margin. The picture goes up only as far as the
    // text needs, because the portrait comes down to the rider otherwise. An image that is so low that the text has no
    // margin left takes the rows from above the rider all the same (issue 788).
    private const int VictoryTextBottom = 428;
    private const int VictoryTextMargin = 4;
    private const int LargestVictoryRise = 64;

    // The portrait has empty rows above it, and it gives them away so that it stays above the rider.
    private const int LeaderFaceTop = 5;
    private const int LargestFaceRise = 18;

    public override void Loaded()
    {
        base.Loaded();
        DeadPanel.SmallLayout = ArrangeSmall;
        DeadPanel.LayoutSwitched += (_, _) =>
        {
            // The page takes each press itself. On a small image the portrait covers the middle of the animation.
            PyreAnimationView.CaptureInput = !UI.General.Manager.IsSmallImage;
            PlacePicture();
        };
    }

    private bool IsVictory
        => GameOverEvent is { } log && UI.Engine.StrategicMapOrNull is { } map && map.Players[log.Player].GameOverStatus == GameOverStatus.Won;

    // The rows of the picture above the image.
    private int PictureRise
    {
        get
        {
            WindowManager manager = UI.General.Manager;
            return !manager.IsSmallImage
                ? 0
                : IsVictory
                    ? Math.Max(
                        Math.Clamp(VictoryTextBottom - manager.WinHeight, min: 0, max: LargestVictoryRise),
                        val2: VictoryTextBottom - VictoryTextMargin - manager.WinHeight)
                    : WindowManager.FullImageHeight - manager.WinHeight;
        }
    }

    private void ArrangeSmall()
    {
        DeadPanel.TakeImageHeight();
        PyreAnimationView.Alignment.AlignHeight = AlignHeight.Both;
        PyreAnimationView.Alignment.TopOffset = 0;
    }

    // The rows depend on the end of the game too, so this runs for each end and for each new image.
    private void PlacePicture()
    {
        int rise = PictureRise;
        UIComponent sky = NamedControl("PyreTop");
        sky.Alignment.TopOffset = -rise;
        sky.Aligned = false;
        LeaderFaceFrame.Alignment.TopOffset = LeaderFaceTop - (IsVictory ? Math.Min(LargestFaceRise, val2: rise) : 0);
        LeaderFaceFrame.Aligned = false;
    }
}
