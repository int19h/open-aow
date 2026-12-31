using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

// The book of a scenario and of a campaign on a small image (issue 778).
public sealed partial class WorldMap
{
    // The free rows between a heading and its text. A lower image takes them before it takes lines of the text, and
    // the heading goes up by half of them.
    private const int FreeRowsAboveText = 12;

    private void SetSmallLayout()
    {
        Book.SetBookmarks(left: [], right: [[CancelButton, BookStartButton]]);
        Book.SmallLayout += ArrangeSmallBook;
    }

    private void ArrangeSmallBook()
    {
        int up = Math.Min(Book.RowsLostOnPages, FreeRowsAboveText);
        ArrangePage(LeftPageLabel, text: LeftPageMemo, bar: LeftPageScrollBar, up);
        ArrangePage(RightPageLabel, text: RightPageMemo, bar: RightPageScrollBar, up);
    }

    private void ArrangePage(Label heading, Memo text, VerticalScrollBar bar, int up)
    {
        heading.Alignment.TopOffset -= up / 2;
        text.Alignment.TopOffset -= up;
        // The text ends with a whole line.
        text.Alignment.BottomOffset += (Book.WinHeight - text.Alignment.TopOffset - text.Alignment.BottomOffset) % text.ItemHeight;
        bar.WinTop -= up;
        bar.WinHeight += up;
    }
}
