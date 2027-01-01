using System.Collections.Immutable;
using Aow.Engine.Collections;
using Aow.Game.Magic.Abilities;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Rtl.Localize;

namespace Aow.Game.UI.Dialogs;

// The layout for an image lower than 480 rows (issue 778). The window is wider and has the height of the image. The
// description of a unit and the spheres of a hero have a tab of their own. On the tab of the items the backpack lies
// at the left of the body and the ground at the right. A very low image has two rows of slots and not three (issue 788).
public sealed partial class UnitWindow
{
    private const int SmallWindowWidth = 680;

    // The page of a tab in the window: the columns on both sides of it, and the rows above and below it.
    private const int PageSideColumns = 44;
    private const int PageOuterRows = 178 + 38;
    private const int PageMargin = 5;
    private const int FullPageWidth = 376;

    // The two columns of the statistics move apart by this much.
    private const int SmallStatisticsGap = 120;
    private const int StatisticsWidth = 144;
    private const int SecondIconLeft = 74;
    private const int SecondValueLeft = 93;
    // The head without the portrait and the picture of the unit, which are 118 columns wide each.
    private const int HeadSideColumns = 42 + (2 * 118);

    // The slots lie in blocks of three columns and three rows. Where the page is lower than three rows it has two, and
    // the block of the backpack has four columns then.
    private const int SmallBlockCount = 3;
    private const int SmallSlotCount = SmallBlockCount * SmallBlockCount;
    private const int SlotWidth = 41;
    private const int SlotHeight = 42;
    private const int SlotColumnWidth = SlotWidth + 2;
    private const int BlockWidth = (SmallBlockCount * SlotColumnWidth) - 2;
    private const int BackpackSlotCount = 8;
    // The rings are the lowest slots of the body. The head has this many rows above it that are not below the tabs.
    private const int RingBottom = 95 + SlotHeight;
    private const int MostBodyLift = 18;
    private const int RingShift = 15;
    private const int BlockMargin = 10;
    private const int HighestBlockTop = 28;
    private const int BlockLabelRows = 15;
    // The tabs lie over the first rows of the page.
    private const int CoveredPageRows = 7;
    // Between the block of the ground and the edge there is room for an arrow.
    private const int ArrowColumns = 14;
    private const int ArrowHeight = 14;

    // The tabs of the window, in their order.
    private ImmutableArray<UnitTab> _tabs = [];
    private bool _isFollowingLayout;
    // Only the port has these. The window gets them on the first small image, so any other window has the original form.
    private ImmutableArray<CheckBox> _addedGroundSlots = [];
    private Panel? _detailsPanel;

    // The window follows a new image when it is drawn or shown. ShowUnit can come before that.
    private bool IsSmallImage => _detailsPanel is not null && MainWindow.WindowManagerOrNull is { IsSmallImage: true };

    private CheckBox[] GroundSlots => [Ground1CheckBox, Ground2CheckBox, Ground3CheckBox, Ground4CheckBox, Ground5CheckBox, .. _addedGroundSlots];

    // The ground shows this many items, and an arrow moves it by one step.
    private int ShownGroundSlotCount => IsSmallImage ? SmallBlockCount * BlockRowCount : GroundSlotCount;
    private int GroundStep => IsSmallImage ? BlockRowCount : 1;
    private int BlockRowCount => MainWindow.WindowManager.WinHeight - PageOuterRows < SmallBlockCount * SlotHeight ? SmallBlockCount - 1 : SmallBlockCount;

    private void PrepareSmallLayout()
    {
        MainWindow.SmallLayout = ArrangeSmall;
        MainWindow.LayoutSwitched += (_, _) => FollowLayout();
    }

    // Slots 6 to 9 are copies of the fifth one. A full image does not show them.
    private CheckBox CreateGroundSlot(int number)
    {
        CheckBox model = Ground5CheckBox;
        CheckBox slot = new(this)
        {
            Name = $"Gnd{number}",
            Visible = false,
            Priority = model.Priority,
            WinWidth = model.WinWidth,
            CaptureInput = model.CaptureInput,
            Masked = model.Masked,
            ImageLibraryIndexDown = model.ImageLibraryIndexDown,
            ImageLibraryIndexLit = model.ImageLibraryIndexLit,
            ImageLibraryIndexUp = model.ImageLibraryIndexUp,
            TextColor = model.TextColor,
            TextSelectedColor = model.TextSelectedColor,
            RadioIndex = model.RadioIndex,
            Tag = -1,
            ImageLibraryIcon = model.ImageLibraryIcon,
            Font = model.Font,
            ToolTip = model.ToolTip,
        };
        slot.ToolTipText.Assign(model.ToolTipText);
        slot.MousePressed += (_, e) => Gnd3MouseDown(slot, e.Button, e.Shift, e.X, e.Y);
        slot.Drawn += (_, e) => Gnd1Draw(slot, lockedSurface: e.Surface);
        slot.Changed += (_, _) => Gnd1Change(slot);
        slot.Window = InventoryPanel;
        return slot;
    }

    // The page of the third tab on a small image. It holds the two panels that the Info tab shows on a full one.
    private Panel CreateDetailsPanel()
    {
        Panel model = InventoryPanel;
        Panel panel = new(this)
        {
            Name = "DetailsPanel",
            Visible = false,
            Priority = model.Priority,
            WinLeft = model.WinLeft,
            WinTop = model.WinTop,
            WinWidth = model.WinWidth,
            WinHeight = model.WinHeight,
            Masked = model.Masked,
            ImageLibraryTexture = model.ImageLibraryTexture,
            ImageLibraryIndexTexture = model.ImageLibraryIndexTexture,
            OwnerItem = -1,
        };
        panel.Alignment.AlignWidth = model.Alignment.AlignWidth;
        panel.Alignment.AlignHeight = model.Alignment.AlignHeight;
        panel.Alignment.LeftOffset = model.Alignment.LeftOffset;
        panel.Alignment.RightOffset = model.Alignment.RightOffset;
        panel.Alignment.TopOffset = model.Alignment.TopOffset;
        panel.Alignment.BottomOffset = model.Alignment.BottomOffset;
        panel.Window = MainWindow;
        panel.TabPanel = UnitTabs;
        return panel;
    }

    private void ArrangeSmall()
    {
        if (_detailsPanel is null)
        {
            _addedGroundSlots = [.. Enumerable.Range(GroundSlotCount + 1, count: SmallSlotCount - GroundSlotCount).Select(CreateGroundSlot)];
            _detailsPanel = CreateDetailsPanel();
        }

        WindowManager manager = MainWindow.WindowManager;
        int width = Math.Min(SmallWindowWidth, val2: manager.WinWidth);
        int height = Math.Min(MainWindow.WinHeight, val2: manager.WinHeight);
        (MainWindow.MinWidth, MainWindow.MinHeight) = (width, height);
        (MainWindow.WinWidth, MainWindow.WinHeight) = (width, height);
        MainWindow.Alignment.AlignWidth = AlignWidth.Center;
        MainWindow.Alignment.AlignHeight = AlignHeight.Center;
        int pageWidth = width - PageSideColumns;
        int pageHeight = height - PageOuterRows;
        ArrangeSmallHead(nameBarWidth: width - HeadSideColumns);
        ArrangeSmallInformation(pageWidth, pageHeight);
        ArrangeSmallItems(pageWidth, pageHeight);
    }

    private void ArrangeSmallHead(int nameBarWidth)
    {
        NamedControl("UnitLine1").WinWidth = nameBarWidth;
        NamedControl("UnitLine2").WinWidth = nameBarWidth;
        NamedControl("UStatPnl").WinWidth = StatisticsWidth + SmallStatisticsGap;
        NamedControl("UStatP1").Alignment.RightOffset = SmallStatisticsGap / 2;
        MoveRight(NamedControl("UStatP2"), left: SecondValueLeft + SmallStatisticsGap);
        UIComponent[] icons = [NamedControl("UDamageIcon"), NamedControl("UResistanceIcon"), NamedControl("UHitsIcon"), ManaIcon];
        foreach (UIComponent icon in icons)
        {
            MoveRight(icon, left: SecondIconLeft + SmallStatisticsGap);
        }

        static void MoveRight(UIComponent control, int left)
        {
            control.Alignment.LeftOffsetPercent = 0;
            control.Alignment.LeftOffset = left;
        }
    }

    private void ArrangeSmallInformation(int pageWidth, int pageHeight)
    {
        UIComponent[] facts = [NamedControl("T2TypePnl"), NamedControl("T2Alignnl"), NamedControl("T2RelPnl")];
        foreach (UIComponent fact in facts)
        {
            fact.WinWidth = (pageWidth - ((facts.Length + 1) * PageMargin)) / facts.Length;
            fact.Alignment.AlignHeight = AlignHeight.Center;
        }

        // The ring lies around the picture of the race relation, which is in the middle of its panel.
        NamedControl("RelRing").Alignment.AlignWidth = AlignWidth.Center;
        InfoTextPanel.WinHeight = pageHeight - InfoTextPanel.Alignment.TopOffset - PageMargin;
        InfoLeaderPanel.WinHeight = pageHeight - InfoLeaderPanel.Alignment.TopOffset - PageMargin;
        SpherePanel.Alignment.AlignWidth = AlignWidth.Center;
    }

    private void ArrangeSmallItems(int pageWidth, int pageHeight)
    {
        int blockRowCount = BlockRowCount;
        int blockHeight = blockRowCount * SlotHeight;
        int blockTop = Math.Clamp(pageHeight - blockHeight, min: 0, max: HighestBlockTop);
        int backpackColumnCount = (BackpackSlotCount + blockRowCount - 1) / blockRowCount;
        CheckBox[] backpack = [Backpack1CheckBox, Backpack2CheckBox, Backpack3CheckBox, Backpack4CheckBox, Backpack5CheckBox, Backpack6CheckBox, Backpack7CheckBox, Backpack8CheckBox];
        for (int i = 0; i < backpack.Length; i++)
        {
            PlaceTopLeft(backpack[i], left: BlockMargin + (i % backpackColumnCount * SlotColumnWidth), top: blockTop + (i / backpackColumnCount * SlotHeight));
        }

        // The label of the second column, which the game never shows, lies above the slots that take its place.
        NamedControl("BPLbl2").Alignment.TopOffset = 0;

        // The body keeps its place on the picture, which stays in the middle of the page.
        int bodyShift = (pageWidth - FullPageWidth) / 2;
        AttackSlotCheckBox.Alignment.LeftOffset += bodyShift;
        RightRingCheckBox.Alignment.LeftOffset += bodyShift;
        DefendSlotCheckBox.Alignment.RightOffset += bodyShift;
        LeftRingCheckBox.Alignment.RightOffset += bodyShift;
        LiftBody(pageHeight);
        // The lower part of the picture shows no slot of the body.
        UIComponent[] pictures = [NamedControl("SlotBack"), NamedControl("ItemPic")];
        foreach (UIComponent picture in pictures)
        {
            picture.WinHeight = Math.Min(picture.WinHeight, val2: pageHeight - picture.Alignment.TopOffset);
        }

        // The button goes below the middle of the lower picture.
        ItemUseButton.Alignment.BottomOffset = BlockMargin;

        // The items on the ground fill the columns from top to bottom, so one step moves whole columns.
        int groundLeft = pageWidth - BlockMargin - ArrowColumns - BlockWidth;
        CheckBox[] groundSlots = GroundSlots;
        for (int i = 0; i < groundSlots.Length; i++)
        {
            PlaceTopLeft(groundSlots[i], left: groundLeft + (i / blockRowCount * SlotColumnWidth), top: blockTop + (i % blockRowCount * SlotHeight));
        }

        int arrowTop = blockTop + ((blockHeight - ArrowHeight) / 2);
        PlaceTopLeft(GroundPreviousButton, left: groundLeft - ArrowColumns, top: arrowTop);
        PlaceTopLeft(GroundNextButton, left: groundLeft + BlockWidth + 1, top: arrowTop);
        Label label = (Label)NamedControl("GndLbl");
        int labelWidth = label.Font.GetTextWidth(label.Text);
        PlaceTopLeft(label, left: Math.Min(groundLeft + ((BlockWidth - labelWidth) / 2), val2: pageWidth - labelWidth), top: Math.Max(CoveredPageRows, val2: blockTop - BlockLabelRows));
    }

    // On a very low image the body goes up with its picture, and its lower slots stay on the page (issue 788).
    private void LiftBody(int pageHeight)
    {
        int lift = Math.Clamp(RingBottom - pageHeight, min: 0, max: MostBodyLift);
        if (lift == 0)
        {
            return;
        }

        // The title of the slots has no row above the head, so it stands above the first hand.
        Label title = (Label)NamedControl("BodyLbl");
        PlaceTopLeft(title, left: AttackSlotCheckBox.Alignment.LeftOffset + ((SlotWidth - title.Font.GetTextWidth(title.Text)) / 2), top: CoveredPageRows);
        foreach (UIComponent control in (ReadOnlySpan<UIComponent>)[NamedControl("SlotBack"), NamedControl("ItemPic"), HeadSlotCheckBox, AttackSlotCheckBox, DefendSlotCheckBox, TorsoSlotCheckBox, RightRingCheckBox, LeftRingCheckBox])
        {
            control.Alignment.TopOffset -= lift;
        }

        foreach (CheckBox slot in (ReadOnlySpan<CheckBox>)[TorsoSlotCheckBox, RightRingCheckBox, LeftRingCheckBox])
        {
            slot.Alignment.TopOffset = Math.Min(slot.Alignment.TopOffset, val2: pageHeight - SlotHeight);
        }

        // The rings lie beside the slots for the two hands or below them.
        if (RightRingCheckBox.Alignment.TopOffset < AttackSlotCheckBox.Alignment.TopOffset + SlotHeight)
        {
            RightRingCheckBox.Alignment.LeftOffset += RingShift;
            LeftRingCheckBox.Alignment.RightOffset += RingShift;
        }
    }

    private static void PlaceTopLeft(UIComponent control, int left, int top)
    {
        control.Alignment.AlignWidth = AlignWidth.Left;
        control.Alignment.AlignHeight = AlignHeight.Top;
        control.Alignment.LeftOffset = left;
        control.Alignment.TopOffset = top;
    }

    // What the window does not take back itself. A new size of the image closes the window, and the end of a target
    // selection opens it again without ShowUnit.
    private void FollowLayout()
    {
        // The window fills the rows of a small image.
        MainWindow.Draggable = !IsSmallImage;
        for (int i = 0; i < _addedGroundSlots.Length; i++)
        {
            _addedGroundSlots[i].Visible = GroundSlotCount + i < ShownGroundSlotCount;
        }

        Panel page = IsSmallImage ? _detailsPanel! : (Panel)NamedControl("T2Panel");
        if (InfoTextPanel.OwnerComponent != page)
        {
            InfoTextPanel.Window = page;
            InfoLeaderPanel.Window = page;
        }

        _isFollowingLayout = true;
        ListTabs(hasItems: _tabs.Contains(UnitTab.Items));
        _isFollowingLayout = false;
        RefitGround();
        // The panels that moved get their size before the window is drawn.
        MainWindow.Setup();
    }

    /// <summary>Lists the tabs for the unit. The open tab stays open where the unit and the layout have it.</summary>
    private void ListTabs(bool hasItems)
    {
        UnitTab open = UnitTabs.Selected >= 0 && UnitTabs.Selected < _tabs.Length ? _tabs[UnitTabs.Selected] : UnitTab.Abilities;
        _tabs = (IsSmallImage, hasItems) switch
        {
            (true, true) => [UnitTab.Abilities, UnitTab.Information, UnitTab.Details, UnitTab.Items],
            (true, false) => [UnitTab.Abilities, UnitTab.Information, UnitTab.Details],
            (false, true) => [UnitTab.Abilities, UnitTab.Information, UnitTab.Items],
            (false, false) => [UnitTab.Abilities, UnitTab.Information],
        };
        UnitTabs.Items.Clear();
        foreach (UnitTab tab in _tabs)
        {
            _ = UnitTabs.Items.Add(TextOf(tab));
        }

        _detailsPanel?.OwnerItem = _tabs.IndexOf(UnitTab.Details);
        InventoryPanel.OwnerItem = IsSmallImage ? 3 : 2;
        SelectTab(_tabs.Contains(open) ? open : open == UnitTab.Details ? UnitTab.Information : UnitTab.Abilities);
    }

    private string TextOf(UnitTab tab) => tab switch
    {
        UnitTab.Information => UI.Engine.TranslateResourceString(s_infoText),
        UnitTab.Details => LocalizationRuntime.TranslatePortText(UI.General.SelectedUnit is Hero ? PortText.Spheres : PortText.Description),
        UnitTab.Items => UI.Engine.TranslateResourceString(s_itemsText),
        UnitTab.Abilities or _ => UI.Engine.TranslateResourceString(s_abilitiesText),
    };

    // The ground shows another number of items. An item of the ground that the player holds stays in his hand.
    private void RefitGround()
    {
        if (UI.General.SelectedUnit is not Hero hero || hero.GetItemsOnGround() is not { } items)
        {
            return;
        }

        CheckBox[] slots = GroundSlots;
        int heldId = _selectedItem is { } selected && slots.Contains(selected) ? selected.Tag : -1;
        UpdateGround(_groundOffset);
        if (heldId == -1)
        {
            return;
        }

        int heldIndex = Enumerable.Range(0, count: items.Count).FirstOrDefault(index => items.ItemOrNull(index)?.ItemId == heldId, defaultValue: -1);
        if (heldIndex == -1)
        {
            // Somebody else took the item while the window was closed.
            _cursorImage = null;
            ClearItemSelection();
            return;
        }

        if (!slots.Any(slot => slot.Tag == heldId))
        {
            UpdateGround(heldIndex);
        }

        _selectedItem = slots.First(slot => slot.Tag == heldId);
        _selectedItem.Checked = true;
    }
}
