using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

public sealed partial class UnitWindow
{
    public override void Loaded()
    {
        base.Loaded();
        AbilityAbilityList?.WheelScrollBar = AbilityScrollBar;

        AbilityTypeList?.WheelScrollBar = AbilityScrollBar;

        MainWindow.TouchAreas = new TouchAreas([PreviousUnitButton, NextUnitButton, GroundPreviousButton, GroundNextButton]);
        PrepareSmallLayout();
    }
}
