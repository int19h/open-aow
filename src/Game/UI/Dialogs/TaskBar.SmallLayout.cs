using Aow.Game.UI.Controls;

namespace Aow.Game.UI.Dialogs;

// The bottom bar on a small image (issue 778). A stack of side panels has its own title bars, so the buttons that only
// show and hide a panel are gone, and the others move together.
public sealed partial class TaskBar
{
    // The buttons are 14 percent of the bar wide, with two columns between them.
    private const int ButtonPercent = 14;
    private const int ButtonGap = 2;

    private bool _hasPanelButtons = true;

    /// <summary>A party is selected, and the player did not close its panel. Its button shows that on a full image.</summary>
    public bool HasParty
    {
        get;
        set
        {
            field = value;
            PartyButton.Visible = value && _hasPanelButtons;
        }
    }

    /// <summary>A structure is selected, and the player did not close its panel. Its button shows that on a full image.</summary>
    public bool HasStructure
    {
        get;
        set
        {
            field = value;
            StructureButton.Visible = value && _hasPanelButtons;
        }
    }

    /// <summary>A unit is selected in a battle. Its button shows that on a full image.</summary>
    public bool HasCombatUnit
    {
        get;
        set
        {
            field = value;
            CombatUnitButton.Visible = value && _hasPanelButtons;
        }
    }

    /// <summary>The battle has a map. Its button shows that on a full image.</summary>
    public bool HasBattleMap
    {
        get;
        set
        {
            field = value;
            CombatScannerButton.Visible = value && _hasPanelButtons;
        }
    } = true;

    public override void Loaded()
    {
        base.Loaded();
        AutoCombatCheckBox.RequiresTap = true;
        TaskWindow.SmallLayout = ArrangeSmall;
        TaskWindow.LayoutSwitched += (_, _) => FollowImage();
    }

    private void ArrangeSmall()
    {
        NamedControl("WMButton").Visible = false;
        NamedControl("InfoBtn").Visible = false;
        PlaceButtons([NamedControl("OVButton"), NamedControl("OV2Btn"), NamedControl("RelationsBtn"), ChatButton]);
        PlaceButtons([AutoCombatCheckBox, CombatChatButton]);
    }

    private static void PlaceButtons(ReadOnlySpan<UIComponent> buttons)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            buttons[i].Alignment.LeftOffsetPercent = i * ButtonPercent;
            buttons[i].Alignment.LeftOffset = i * ButtonGap;
        }
    }

    // The game shows and hides these four during play, so they are not in the small layout.
    private void FollowImage()
    {
        _hasPanelButtons = !TaskWindow.WindowManager.IsSmallImage;
        PartyButton.Visible = HasParty && _hasPanelButtons;
        StructureButton.Visible = HasStructure && _hasPanelButtons;
        CombatUnitButton.Visible = HasCombatUnit && _hasPanelButtons;
        CombatScannerButton.Visible = HasBattleMap && _hasPanelButtons;
    }
}
