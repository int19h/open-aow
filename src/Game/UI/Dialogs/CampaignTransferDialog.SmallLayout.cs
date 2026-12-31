using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

// The transfer screen of a campaign on a small image and with a finger (issue 778).
public sealed partial class CampaignTransferDialog
{
    public override void Loaded()
    {
        base.Loaded();
        if (Book is not null)
        {
            Book.SetBookmarks(left: [], right: [[(Button)NamedControl("Cancel"), (Button)NamedControl("BookStart")]]);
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
}
