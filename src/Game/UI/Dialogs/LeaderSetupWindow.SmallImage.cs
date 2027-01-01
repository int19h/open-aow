using System.Collections.Immutable;
using Aow.Game.Magic;
using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

// On an image lower than 480 rows the page has the height of the image, and the panes of the three steps end above the
// buttons. Step 1 has the race beside the name, step 2 has three columns, and step 3 has the spheres in two rows with
// each opposing pair one above the other (issue 778).
public sealed partial class LeaderSetupWindow
{
    // The buttons below the panes.
    private const int ButtonPaneHeight = 40;
    private const int PaneGap = 10;

    // Step 1 needs this height. On a lower pane everything in it goes up by the missing rows, and what has less room
    // above it goes up by fewer.
    private const int LookHeight = 272;
    private const int MostTitleLift = 20;
    private const int MostFaceLift = 25;
    private const int MostArrowLift = 33;
    private const int MostNameLabelLift = 43;

    // From this height on a pane has room for the spheres with their names above and below them, and for the abilities
    // below the values of the leader. A lower one has the names beside the spheres (issue 788).
    private const int HighPaneHeight = 258;
    private const int MostMissingRows = 38;
    private const int NameLeft = 42;
    private const int RaceLeft = 275;
    private const int RaceBelowNameTop = 2;

    // Step 2: the columns of the values, of the own and of the available abilities.
    private const int WidePaneMargin = 10;
    private const int ValuesLeft = 10;
    private const int ValuesWidth = 215;
    private const int OwnLeft = 233;
    private const int AvailableLeft = 425;
    private const int ListWidth = 186;
    private const int CostWidth = 45;
    private const int ListHeaderTop = 50;
    private const int ListTop = 64;
    private const int ListBottomOffset = 38;
    private const int ListTitleTop = 35;

    // Step 3.
    private const int SpherePaneHeight = 137;
    private const int UpperNameTop = 8;
    private const int UpperSphereTop = 20;
    private const int LowerSphereTop = 72;
    private const int LowerNameTop = 119;
    private const int SphereWidth = 52;
    private const int LowSpherePaneTop = 30;
    private const int LowSphereTitleTop = 8;
    private const int NameBesideSphereTop = 20;
    // A sphere with its name beside it takes this many columns to the right of the middle, so the first one starts at the edge.
    private const int SphereGap = 2;

    private const int SelectedSpheresHeight = 50;
    private const int SelectedSpheresBottomOffset = 10;
    private const int SelectedSpheresTitleHeight = 21;
    private const int SmallStatisticsTop = 148;
    private const int SmallAbilitiesTop = 211;

    // The first sphere of each pair in the upper row, from the left, and the middle of each column.
    private static readonly ImmutableArray<(MagicSphere Sphere, int Center)> s_sphereColumns =
    [
        (MagicSphere.Fire, 50),
        (MagicSphere.Life, 150),
        (MagicSphere.Air, 250),
    ];

    // Without a window manager there is no image, and the layout is the full one.
    private bool IsSmallImage => UI.General is { Manager.IsSmallImage: true };

    private int _fullRaceLabelTop;
    private int _fullRaceTop;
    private ImmutableArray<int> _fullNameAndRaceLefts = [];

    private UIComponent[] NameAndRace => [NamedControl("NameLbl"), NameEdit, RaceLabel, RaceComboBox];

    private void PrepareSmallImageAndTouch()
    {
        _fullRaceLabelTop = RaceLabel.Alignment.TopOffset;
        _fullRaceTop = RaceComboBox.Alignment.TopOffset;
        _fullNameAndRaceLefts = [.. NameAndRace.Select(static control => control.Alignment.LeftOffset)];
        LeaderPanel.SmallLayout = ArrangeSmall;
        LeaderPanel.LayoutSwitched += (_, _) =>
        {
            PlaceNameAndRace();
            ShowLeaderPane();
        };
        _points = new PointSelection(
            PointValue.All(NamedControl, hero: () => Leader, lowestHero: static () => null),
            own: new AbilityColumn(SelectedAbilitiesList, costs: SelectedAbilitiesCostList, button: (Button)NamedControl("RemoveAbility"), canAct: CanRemoveAbility),
            available: new AbilityColumn(AvailableAbilitiesList, costs: AvailableAbilitiesCostList, button: (Button)NamedControl("AddAbility"), canAct: CanAddAbility));
        // The next leader starts with no value selected.
        LeaderPanel.Hidden += (_, _) => _points.ForgetValue();
        Phase2Panel.Updated += (_, _) =>
        {
            if (SetupOrNull is not null)
            {
                _points.Update();
            }
        };
    }

    private void ArrangeSmall()
    {
        LeaderPanel.TakeImageHeight();
        int buttonTop = UI.General.Manager.WinHeight - PaneGap - ButtonPaneHeight;
        NamedControl("ButtonPnl").Alignment.TopOffset = buttonTop;
        int paneHeight = buttonTop - PaneGap - Phase1Panel.Alignment.TopOffset;
        Phase1Panel.WinHeight = Phase2Panel.WinHeight = Phase3Panel.WinHeight = paneHeight;
        ArrangeSmallLook(paneHeight);
        ArrangeSmallSkills(paneHeight);
        ArrangeSmallSpheres(paneHeight);
        ArrangeSmallLeader(paneHeight);
    }

    private void ArrangeSmallLeader(int paneHeight)
    {
        StatisticsPanel.Alignment.TopOffset = SmallStatisticsTop;
        UnitAbilitiesList.Alignment.TopOffset = SmallAbilitiesTop;
        int missingRowsCount = Math.Clamp(HighPaneHeight - paneHeight, min: 0, max: MostMissingRows);
        foreach ((string name, int most) in (ReadOnlySpan<(string Name, int Most)>)
            [("LeaderLbl", 6), ("SideNameLbl", 11), ("ShieldL", 20), ("ShieldR", 20), ("MainFace", 20), ("MainFaceFr", 20), ("LeaderName", 27), ("StatPnl", 29), ("UAbilities", 32)])
        {
            NamedControl(name).Alignment.TopOffset -= most * missingRowsCount / MostMissingRows;
        }

        NamedControl("AbilityPnl").Alignment.BottomOffset -= 6 * missingRowsCount / MostMissingRows;
    }

    private void ArrangeSmallLook(int paneHeight)
    {
        int missingRowsCount = Math.Max(0, val2: LookHeight - paneHeight);
        foreach (UIComponent control in Phase1Panel.Children.Where(control => control != RaceLabel && control != RaceComboBox))
        {
            int mostRowsCount = control.Name switch
            {
                "FaceLbl" => MostTitleLift,
                "FaceNextBtn" or "FacePrevBtn" => MostArrowLift,
                "NameLbl" => MostNameLabelLift,
                "NameEdit" => missingRowsCount,
                _ => MostFaceLift,
            };
            control.Alignment.TopOffset -= Math.Min(missingRowsCount, val2: mostRowsCount);
        }
    }

    // The name stands in the middle below the portraits. On a small image it leaves room for the race of a campaign
    // leader, which stands below it otherwise. Another setup can have no race at the same size of the image, so this
    // is not a part of SmallLayout.
    private void PlaceNameAndRace()
    {
        bool isBeside = IsSmallImage && RaceComboBox.Visible;
        Label nameLabel = (Label)NamedControl("NameLbl");
        UIComponent[] controls = NameAndRace;
        for (int i = 0; i < controls.Length; i++)
        {
            controls[i].Alignment.LeftOffset = _fullNameAndRaceLefts[i];
        }

        PlaceColumn(NameEdit, title: nameLabel, left: isBeside ? NameLeft : null);
        PlaceColumn(RaceComboBox, title: RaceLabel, left: isBeside ? RaceLeft : null);
        RaceLabel.Alignment.TopOffset = isBeside ? nameLabel.Alignment.TopOffset : _fullRaceLabelTop;
        RaceComboBox.Alignment.TopOffset = isBeside ? NameEdit.Alignment.TopOffset + RaceBelowNameTop : _fullRaceTop;
        foreach (UIComponent control in controls)
        {
            control.ReAlign();
        }
    }

    // Without a left edge both stand in the middle of the pane.
    private static void PlaceColumn(UIComponent control, Label title, int? left)
    {
        control.Alignment.AlignWidth = title.Alignment.AlignWidth = left is null ? AlignWidth.Center : AlignWidth.Left;
        if (left is { } columnLeft)
        {
            control.Alignment.LeftOffset = columnLeft;
            CenterTitle(title, columnLeft: columnLeft, columnWidth: control.WinWidth);
        }
    }

    private static void CenterTitle(Label title, int columnLeft, int columnWidth)
    {
        title.Alignment.AlignWidth = AlignWidth.Left;
        title.Alignment.LeftOffset = columnLeft + ((columnWidth - title.Font.GetTextWidth(title.Text)) / 2);
    }

    // Step 2 takes the room of the pane with the portrait.
    private void ShowLeaderPane()
        => LeaderMainPanel.Visible = _phase != Phase.Settings || !IsSmallImage;

    private void ArrangeSmallSkills(int paneHeight)
    {
        Phase2Panel.Alignment.RightOffset = WidePaneMargin;
        // The two panels hold the titles of the columns.
        UIComponent left = NamedControl("LeftPnl");
        UIComponent right = NamedControl("RightPnl");
        PlaceAcross(left, left: 0, width: AvailableLeft);
        PlaceAcross(right, left: AvailableLeft, width: ListWidth);
        left.WinHeight = right.WinHeight = paneHeight;
        CenterTitle((Label)NamedControl("LeaderStatsLbl"), columnLeft: ValuesLeft, columnWidth: ValuesWidth);
        Label ownTitle = (Label)NamedControl("LeaderAbilLbl");
        ownTitle.Alignment.TopOffset = ListTitleTop;
        CenterTitle(ownTitle, columnLeft: OwnLeft, columnWidth: ListWidth);

        PlaceAcross(NamedControl("EditStatisticsPnl"), left: ValuesLeft, width: ValuesWidth);
        PlaceList(
            OwnLeft,
            names: SelectedAbilitiesList,
            costs: SelectedAbilitiesCostList,
            nameHeader: NamedControl("SelectedAbilitiesSort"),
            costHeader: NamedControl("SelectedAbilitiesCostSort"),
            button: NamedControl("RemoveAbility"));
        PlaceList(
            AvailableLeft,
            names: AvailableAbilitiesList,
            costs: AvailableAbilitiesCostList,
            nameHeader: NamedControl("AvailableAbilitiesSort"),
            costHeader: NamedControl("AvailableAbilitiesCostSort"),
            button: NamedControl("AddAbility"));
    }

    private static void PlaceList(int left, ListBox names, ListBox costs, UIComponent nameHeader, UIComponent costHeader, UIComponent button)
    {
        int nameWidth = ListWidth - CostWidth;
        PlaceAcross(names, left: left, width: ListWidth);
        PlaceAcross(costs, left: left + nameWidth, width: CostWidth);
        PlaceAcross(nameHeader, left: left, width: nameWidth);
        PlaceAcross(costHeader, left: left + nameWidth, width: CostWidth);
        PlaceAcross(button, left: left, width: ListWidth);
        names.Alignment.TopOffset = costs.Alignment.TopOffset = ListTop;
        names.Alignment.BottomOffset = costs.Alignment.BottomOffset = ListBottomOffset;
        nameHeader.Alignment.TopOffset = costHeader.Alignment.TopOffset = ListHeaderTop;
    }

    private static void PlaceAcross(UIComponent control, int left, int width)
    {
        control.Alignment.AlignWidth = AlignWidth.Left;
        control.Alignment.LeftOffsetPercent = 0;
        control.Alignment.LeftOffset = left;
        control.WinWidth = width;
    }

    private static void PlaceDown(UIComponent control, int top)
    {
        control.Alignment.AlignHeight = AlignHeight.Top;
        control.Alignment.TopOffsetPercent = 0;
        control.Alignment.TopOffset = top;
    }

    private void ArrangeSmallSpheres(int paneHeight)
    {
        UIComponent spheres = NamedControl("SpherePnl");
        bool isLow = paneHeight < HighPaneHeight;
        spheres.WinHeight = isLow ? 2 * SphereWidth : SpherePaneHeight;
        if (isLow)
        {
            spheres.Alignment.TopOffset = LowSpherePaneTop;
            NamedControl("SpheresLbl").Alignment.TopOffset = LowSphereTitleTop;
        }

        foreach ((MagicSphere sphere, int center) in s_sphereColumns)
        {
            // Every sphere that a leader can choose has an opposing one.
            MagicSphere opposite = sphere.Opposite!.Value;
            if (isLow)
            {
                PlaceSphereBesideName(sphere, center, top: 0);
                PlaceSphereBesideName(opposite, center, top: SphereWidth);
            }
            else
            {
                PlaceSphere(sphere, center, top: UpperSphereTop, nameTop: UpperNameTop);
                PlaceSphere(opposite, center, top: LowerSphereTop, nameTop: LowerNameTop);
            }
        }

        NamedControl("SphereSelectionPnl").Alignment.BottomOffset = SelectedSpheresBottomOffset;
        SelectedSpheresLabel.Alignment.TopOffset = paneHeight - SelectedSpheresBottomOffset - SelectedSpheresHeight - SelectedSpheresTitleHeight;
    }

    private void PlaceSphereBesideName(MagicSphere sphere, int center, int top)
    {
        UIComponent button = NamedControl($"Sel{sphere}");
        PlaceAcross(button, left: center + SphereGap - SphereWidth, width: SphereWidth);
        PlaceDown(button, top: top);
        UIComponent name = NamedControl($"{sphere}Lbl");
        PlaceAcross(name, left: center + SphereGap, width: name.WinWidth);
        PlaceDown(name, top: top + NameBesideSphereTop);
    }

    private void PlaceSphere(MagicSphere sphere, int center, int top, int nameTop)
    {
        UIComponent button = NamedControl($"Sel{sphere}");
        PlaceAcross(button, left: center - (SphereWidth / 2), width: SphereWidth);
        PlaceDown(button, top: top);
        Label name = (Label)NamedControl($"{sphere}Lbl");
        CenterTitle(name, columnLeft: center - (SphereWidth / 2), columnWidth: SphereWidth);
        PlaceDown(name, top: nameTop);
    }
}
