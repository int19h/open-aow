using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

public sealed partial class UnitWindow
{
    public override void Loaded()
    {
        base.Loaded();
        // The panel also owns the ground slots added on a small image.
        InventoryPanel.RequiresTap = true;
        AbilityAbilityList?.WheelScrollBar = AbilityScrollBar;

        AbilityTypeList?.WheelScrollBar = AbilityScrollBar;

        MainWindow.TouchAreas = new TouchAreas([PreviousUnitButton, NextUnitButton, GroundPreviousButton, GroundNextButton]);
        PrepareSmallLayout();
    }
}
