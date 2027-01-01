using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;

namespace Aow.Game.UI.Dialogs;

// The window has 432 rows. On a lower image it covers the bottom bar and has shorter lists. The values and what is
// above them stay (issue 778). On a very low image the portrait and the texts beside it have fewer rows, and the lists
// keep two entries (issue 788).
public sealed partial class HeroUpgradeDialog
{
    private const int SmallStatisticsTop = 167;
    private const int SmallListsTop = 238;
    private const int ListsBottomOffset = 38;

    // Two entries with the titles above them and the buttons below them.
    private const int LowestListsHeight = 82;

    // The image of 320 rows takes this many rows from the portrait.
    private const int MostRowsFromPortrait = 38;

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
        int listsHeight = Math.Min(Window.WinHeight, val2: UI.General.Manager.WinHeight) - SmallListsTop - ListsBottomOffset;
        int portraitCut = Math.Clamp(LowestListsHeight - listsHeight, min: 0, max: MostRowsFromPortrait);
        NamedControl("StatisicsPnl").Alignment.TopOffset = SmallStatisticsTop - portraitCut;
        // The lists stay at the lower edge. Their height decides where they start.
        NamedControl("UpgradePnl").WinHeight = listsHeight + portraitCut;
        if (portraitCut > 0)
        {
            CutPortrait(portraitCut);
        }
    }

    // The panel ends above the lower part of the portrait. The texts move together.
    private void CutPortrait(int cut)
    {
        NamedControl("TopPnl").WinHeight -= cut;
        NamedControl("FaceFrame").WinHeight -= cut;
        NamedControl("Alignment").Alignment.TopOffset -= cut;
        NamedControl("InfoPnl").WinHeight -= cut;
        foreach ((string name, int most) in (ReadOnlySpan<(string Name, int Most)>)[("HeaderLbl", 13), ("SkillPointsLbl", 27), ("SkillPoints", 30)])
        {
            NamedControl(name).Alignment.TopOffset -= most * cut / MostRowsFromPortrait;
        }
    }
}
