using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// The window has 432 rows. On a lower image it covers the bottom bar and has shorter lists. The values and what is
// above them stay (issue 778).
public sealed partial class HeroUpgradeDialog
{
    private const int SmallStatisticsTop = 167;
    private const int SmallListsTop = 238;
    private const int ListsBottomOffset = 38;

    private void PrepareSmallImageAndTouch()
    {
        Window.SmallLayout = ArrangeSmall;
        _points = new PointSelection(
            PointValue.All(NamedControl, hero: () => EditedHero, lowestHero: () => Hero),
            own: new AbilityColumn(SelectedAbilitiesList, costs: SelectedAbilitiesCostList, button: (Button)NamedControl("RemoveBtn"), canAct: CanRemoveAbility),
            available: new AbilityColumn(AvailableAbilitiesList, costs: AvailableAbilitiesCostList, button: (Button)NamedControl("AddAbilityBtn"), canAct: CanAddAbility));
        // The next hero starts with no value selected.
        Window.Hidden += (_, _) => _points.ForgetValue();
        Window.Updated += (_, _) =>
        {
            if (HeroOrNull is not null && EditedHeroOrNull is not null)
            {
                _points.Update();
            }
        };
    }

    private void ArrangeSmall()
    {
        NamedControl("StatisicsPnl").Alignment.TopOffset = SmallStatisticsTop;
        // The lists stay at the lower edge. Their height decides where they start.
        NamedControl("UpgradePnl").WinHeight = Math.Min(Window.WinHeight, val2: UI.General.Manager.WinHeight) - SmallListsTop - ListsBottomOffset;
    }
}
