using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

// The transfer screen of a campaign on a small image and with a finger (issue 778). On a very low image everything above
// the buttons moves closer together, and the line below the title goes away (issue 788).
public sealed partial class CampaignTransferDialog
{
    // The pages lose this many rows before anything on them has to move. The image of 320 rows takes MostMissingRows more.
    private const int FreeRowsOnPages = 14;
    private const int MostMissingRows = 38;

    public override void Loaded()
    {
        base.Loaded();
        if (Book is not null)
        {
            Book.SetBookmarks(left: [], right: [[(Button)NamedControl("Cancel"), (Button)NamedControl("BookStart")]]);
            Book.SmallLayout += ArrangeSmall;
            Book.TouchAreas = new TouchAreas(
            [
                GoldSlider,
                ManaSlider,
                AvailableHeroPreviousButton,
                AvailableHeroNextButton,
                AvailableItemPreviousButton,
                AvailableItemNextButton,
                AvailableUnitPreviousButton,
                AvailableUnitNextButton,
                TransferHeroPreviousButton,
                TransferHeroNextButton,
                TransferItemPreviousButton,
                TransferItemNextButton,
                TransferUnitPreviousButton,
                TransferUnitNextButton,
            ]);
        }
    }

    private void ArrangeSmall()
    {
        int missingRowsCount = Math.Clamp(Book.RowsLostOnPages - FreeRowsOnPages, min: 0, max: MostMissingRows);
        if (missingRowsCount == 0)
        {
            return;
        }

        NamedControl("LSep1").Visible = false;
        NamedControl("RSep1").Visible = false;
        // The parts of both pages by the rows that they go up on an image of 320 rows.
        (int Most, string[] Names)[] lifts =
        [
            (6, ["Title", "TransferPointsLbl"]),
            (19, ["Available", "Next"]),
            (21, ["LSep2", "RSep2"]),
            (24, ["LGoldLbl", "GoldLeftLbl", "GoldSlider", "LGoldImg", "TGoldLbl", "TransferGoldLbl", "RGoldImg"]),
            (27, ["LManaLbl", "ManaLeftLbl", "ManaSlider", "LManaImg", "TManaLbl", "TransferManaLbl", "RManaImg"]),
            (29, ["LHeroPnl", "RHeroPnl"]),
            (33, ["LItemPnl", "RItemPnl"]),
            (37, ["LUnitPnl", "RUnitPnl"]),
        ];
        foreach ((int most, string[] names) in lifts)
        {
            int lift = most * missingRowsCount / MostMissingRows;
            foreach (UIComponent control in names.Select(NamedControl))
            {
                control.Alignment.TopOffset -= control.Alignment.AlignHeight == AlignHeight.Top ? lift : 0;
                control.WinTop -= control.Alignment.AlignHeight == AlignHeight.None ? lift : 0;
            }
        }
    }
}
