namespace Aow.Game.UI.Dialogs;

public sealed partial class HeroUpgradeDialog
{
    public override void Loaded()
    {
        base.Loaded();
        PrepareSmallImageAndTouch();
        SelectedAbilitiesList?.WheelScrollBar = SelectedAbilitiesScrollBar;

        AvailableAbilitiesList?.WheelScrollBar = AvailableAbilitiesScrollBar;
    }
}
