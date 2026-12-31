using Aow.Game.Draw;
using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

// The choice of the faction on an image lower than 480 rows (issue 778). The name, the text and the buttons move up,
// and they move to the outside, because the dark part of the picture is narrow at the new row of the name.
public sealed partial class FactionSelectionWindow
{
    private const int PictureWidth = WindowManager.FullImageWidth;
    private const int PictureHeight = WindowManager.FullImageHeight;

    // The texts and the buttons go this far to the outside, as far as the image has room beside the picture.
    private const int SmallSideShift = 36;

    // The highest row for the name. The picture has its frame above it.
    private const int SmallNameTop = 57;
    private const int SmallTextBelowName = 31;
    private const int SmallTextHeight = 240;
    private const int SmallTextGap = 10;
    private const int SmallButtonBottom = 12;
    private const int ButtonHeight = 22;
    private const int ButtonWidth = 109;
    private const int BackButtonLeft = 30;
    private const int StartButtonLeft = 149;

    // The columns of the text and the buttons of one side.
    private const int SideWidth = 288;

    public override void Loaded()
    {
        base.Loaded();
        FactionPanel.SmallLayout = ArrangeSmall;
        FactionPanel.LayoutSwitched += (_, _) => PlacePicture();
    }

    /// <summary>The left edge of the picture. On a small image the panel is wider than its picture.</summary>
    internal int PictureLeft => FactionPanel.AbsoluteLeft + (FactionPanel.TextureArea?.Left ?? 0);

    private int SideShift => Math.Clamp((UI.General.Manager.WinWidth - PictureWidth) / 2, min: 0, max: SmallSideShift);

    private void ArrangeSmall()
    {
        int height = UI.General.Manager.WinHeight;
        int shift = SideShift;
        FactionPanel.TakeImageHeight();
        FactionPanel.WinWidth = PictureWidth + (2 * shift);
        LightSphereImage.Alignment.LeftOffset += shift;
        DarkSphereImage.Alignment.LeftOffset += shift;

        // A side panel takes the presses on its half of the picture, so it only grows to the outside.
        LightPanel.WinLeft += shift;
        LightPanel.WinWidth = DarkPanel.WinWidth = SideWidth + shift;
        PlaceSide(LightNameLabel, text: LightTextMemo, back: LightBackButton, start: LightStartButton, left: shift);
        PlaceSide(DarkNameLabel, text: DarkTextMemo, back: DarkBackButton, start: DarkStartButton, left: 0);

        // Everything moves up by the rows that are missing, but the name only to its highest row.
        int nameTop = Math.Max(SmallNameTop, val2: LightNameLabel.Alignment.TopOffset - (PictureHeight - height));
        int textBottom = SmallButtonBottom + ButtonHeight + SmallTextGap;
        int textTop = Math.Min(nameTop + SmallTextBelowName, val2: height - textBottom - SmallTextHeight);
        foreach (Label name in (ReadOnlySpan<Label>)[LightNameLabel, DarkNameLabel])
        {
            name.Alignment.TopOffset = nameTop;
        }

        foreach (Memo text in (ReadOnlySpan<Memo>)[LightTextMemo, DarkTextMemo])
        {
            text.Alignment.TopOffset = textTop;
            text.Alignment.BottomOffset = textBottom;
        }

        foreach (Button button in (ReadOnlySpan<Button>)[LightBackButton, LightStartButton, DarkBackButton, DarkStartButton])
        {
            button.Alignment.BottomOffset = SmallButtonBottom;
        }
    }

    // The columns of one side as on a full image, moved to another left edge in the side panel.
    private static void PlaceSide(Label name, Memo text, Button back, Button start, int left)
    {
        PlaceColumns(name, left: left + ((SideWidth - name.Font.GetTextWidth(name.Text)) / 2), width: name.WinWidth);
        PlaceColumns(text, left: left, width: SideWidth);
        PlaceColumns(back, left: left + BackButtonLeft, width: ButtonWidth);
        PlaceColumns(start, left: left + StartButtonLeft, width: ButtonWidth);
    }

    private static void PlaceColumns(UIComponent control, int left, int width)
    {
        control.Alignment.AlignWidth = AlignWidth.Left;
        control.Alignment.LeftOffsetPercent = 0;
        control.Alignment.LeftOffset = left;
        control.WinWidth = width;
    }

    private void PlacePicture()
    {
        bool isSmallImage = UI.General.Manager.IsSmallImage;
        FactionPanel.TextureArea = isSmallImage ? new SizedRectangle(SideShift, 0, PictureWidth, PictureHeight) : null;

        // The window behind the panel draws the columns beside the picture.
        FactionPanel.Masked = isSmallImage;
    }
}
