// Translated from AoWUnitWindow.pas.
using System.Collections.Immutable;
using Aow.Engine.Collections;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Graphics;
using Aow.Rtl;
using static Aow.Rtl.DelphiStrings;
using static Aow.Rtl.DelphiTextCompare;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.UI.Dialogs;

// highlight. dragged item type. highlight step. blink state. blink delay. cursor image. ground
// offset/count. show info
public sealed partial class UnitWindow(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window MainWindow { get; private set; } = null!;
    public TabPanel UnitTabs { get; private set; } = null!;
    public Button BottomCloseButton { get; private set; } = null!;
    public Memo InfoMemo { get; private set; } = null!;
    public Image ManaIcon { get; private set; } = null!;
    public Label ManaLabel { get; private set; } = null!;
    public ListBox AbilityAbilityList { get; private set; } = null!;
    public Button AbilityUseButton { get; private set; } = null!;
    public ListBox AbilityTypeList { get; private set; } = null!;
    public ListBox AbilitySourceList { get; private set; } = null!;
    public VerticalScrollBar AbilityScrollBar { get; private set; } = null!;
    public VerticalScrollBar InfoScrollBar { get; private set; } = null!;
    public Panel InfoTextPanel { get; private set; } = null!;
    public Panel InfoLeaderPanel { get; private set; } = null!;
    public Button Sphere4Button { get; private set; } = null!;
    public Panel SpherePanel { get; private set; } = null!;
    public Button Sphere3Button { get; private set; } = null!;
    public Button Sphere2Button { get; private set; } = null!;
    public Button Sphere1Button { get; private set; } = null!;
    public Button Sphere5Button { get; private set; } = null!;
    public Button Sphere6Button { get; private set; } = null!;
    public Button Sphere7Button { get; private set; } = null!;
    public Image AlignmentImage { get; private set; } = null!;
    public Label AlignmentLabel { get; private set; } = null!;
    public Image TypeIcon { get; private set; } = null!;
    public Label TypeValueLabel { get; private set; } = null!;
    public Label SphereLabel { get; private set; } = null!;
    public Panel InventoryPanel { get; private set; } = null!;
    public CheckBox Backpack1CheckBox { get; private set; } = null!;
    public CheckBox Backpack2CheckBox { get; private set; } = null!;
    public CheckBox Backpack3CheckBox { get; private set; } = null!;
    public CheckBox Backpack4CheckBox { get; private set; } = null!;
    public CheckBox Backpack5CheckBox { get; private set; } = null!;
    public CheckBox Backpack6CheckBox { get; private set; } = null!;
    public CheckBox Backpack7CheckBox { get; private set; } = null!;
    public CheckBox Backpack8CheckBox { get; private set; } = null!;
    public CheckBox HeadSlotCheckBox { get; private set; } = null!;
    public CheckBox TorsoSlotCheckBox { get; private set; } = null!;
    public CheckBox AttackSlotCheckBox { get; private set; } = null!;
    public CheckBox DefendSlotCheckBox { get; private set; } = null!;
    public CheckBox LeftRingCheckBox { get; private set; } = null!;
    public CheckBox RightRingCheckBox { get; private set; } = null!;
    public CheckBox Ground3CheckBox { get; private set; } = null!;
    public CheckBox Ground2CheckBox { get; private set; } = null!;
    public CheckBox Ground1CheckBox { get; private set; } = null!;
    public CheckBox Ground4CheckBox { get; private set; } = null!;
    public CheckBox Ground5CheckBox { get; private set; } = null!;
    public Button DisbandButton { get; private set; } = null!;
    public Button ItemUseButton { get; private set; } = null!;
    public Label UnitNameLabel { get; private set; } = null!;
    public Image UnitMovesIcon { get; private set; } = null!;
    public Label UnitAttackLabel { get; private set; } = null!;
    public Label UnitDefenseLabel { get; private set; } = null!;
    public Label UnitMovesLabel { get; private set; } = null!;
    public Label UnitDamageLabel { get; private set; } = null!;
    public Label UnitResistanceLabel { get; private set; } = null!;
    public Label UnitHitsLabel { get; private set; } = null!;
    public Label LevelLabel { get; private set; } = null!;
    public Label MoraleLabel { get; private set; } = null!;
    public Image UpkeepIcon { get; private set; } = null!;
    public Label UpkeepLabel { get; private set; } = null!;
    public Button GroundPreviousButton { get; private set; } = null!;
    public Button GroundNextButton { get; private set; } = null!;
    public Image RelationIcon { get; private set; } = null!;
    public Label RelationValueLabel { get; private set; } = null!;
    public Label ExperienceLabel { get; private set; } = null!;
    public Button NextUnitButton { get; private set; } = null!;
    public Button PreviousUnitButton { get; private set; } = null!;

    private int _highlight;

    /// <summary>The slots that can take the selected item pulse between these two intensities.</summary>
    private const int LowestHighlightIntensity = 50;
    private const int HighestHighlightIntensity = 100;
    private const int HighlightChangePerUpdate = 10;

    /// <summary>The UnitWindow cell of the frame that pulses on a slot.</summary>
    private const int SlotHighlightPicture = 24;

    /// <summary>The ground shows this many items on a full image.</summary>
    private const int GroundSlotCount = 5;

    /// <summary>
    /// The tabs in the order in which <see cref="ListTabs"/> adds them. Only a hero that the player leads has the
    /// items, and only a small image shows the details apart from the information.
    /// </summary>
    internal enum UnitTab
    {
        Abilities,
        Information,
        Details,
        Items,
    }

    internal void SelectTab(UnitTab tab) => UnitTabs.Selected = _tabs.IndexOf(tab);

    private ItemType _itemType;
    private int _highlightStep;
    private bool _itemVisible;
    private int _blinkDelay;
    private LibraryImage? _cursorImage;
    private int _groundOffset;
    private UnitShowInfo _showInfo;

    // The item that the player holds. The ground can scroll away from it, so the hand keeps the item and not its slot.
    private Item? _heldItem;

    private CheckBox[] ItemSlots => [
        Backpack1CheckBox, Backpack2CheckBox, Backpack3CheckBox, Backpack4CheckBox, Backpack5CheckBox, Backpack6CheckBox, Backpack7CheckBox, Backpack8CheckBox,
        HeadSlotCheckBox, TorsoSlotCheckBox, AttackSlotCheckBox, DefendSlotCheckBox, LeftRingCheckBox, RightRingCheckBox,
        .. GroundSlots,
    ];

    /// <summary>The slot that shows the item in the hand, or null when the hand is empty or the ground scrolled away from the item.</summary>
    internal CheckBox? HeldSlot => _heldItem is { } held ? ItemSlots.FirstOrDefault(slot => slot.Tag == held.ItemId) : null;

    // AoWUnitWindow.pas:985
    public void UpdateGround(int offset)
    {
        ItemList? items = (UI.General.SelectedUnit as Hero)?.GetItemsOnGround();
        int itemCount = items?.Count ?? 0;

        // The last page keeps a free slot, where the player can put an item down.
        int hiddenCount = itemCount + 1 - ShownGroundSlotCount;
        int lastOffset = Math.Max(0, val2: (hiddenCount + GroundStep - 1) / GroundStep * GroundStep);
        _groundOffset = Math.Clamp(offset / GroundStep * GroundStep, min: 0, max: lastOffset);
        GroundPreviousButton.Visible = _groundOffset > 0;
        GroundNextButton.Visible = _groundOffset < lastOffset;
        CheckBox[] slots = GroundSlots;
        for (int i = 0; i < slots.Length; i++)
        {
            CheckBox slot = slots[i];
            Item? item = i < ShownGroundSlotCount ? items?.ItemOrNull(_groundOffset + i) : null;
            slot.Tag = item?.ItemId ?? -1;
            slot.Checked = item is not null && item == _heldItem;
        }
    }

    // AoWUnitWindow.pas:472
    public void PreDrawAbilityItem(UIComponent sender, in Rect drawRectangle, int drawItem, in LockedSurface lockedSurface)
    {
        object? objectValue = AbilityAbilityList.Items.Objects[drawItem];
        Ability? ability = UI.Engine.GamePack.AbilityControl.FindAbility(AbilityId.FromInt32(ObjectToInt(objectValue)));
        bool isEnabled;
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (strategicMap.CombatMap is null)
        {
            isEnabled = ability is not null && UI.General.SelectedUnit is not null && UI.General.SelectedUnit.Player == strategicMap.SeatedPlayer && ability.GetControlType(UI.General.SelectedUnit).Contains(AbilityControlTypes.Action);
        }
        else
        {
            bool isCombatAction = ability is not null && UI.General.CombatUnit is not null;
            if (isCombatAction)
            {
                isCombatAction = UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(ObjectToInt(objectValue))].GetControlType(UI.General.CombatUnit!.Unit.Troop).Contains(AbilityControlTypes.CombatAction);
            }

            // isCombatAction is true only with a combat unit.
            bool canActNow = isCombatAction && UI.General.CombatUnit!.Unit.Player == UI.Engine.CombatMap.SeatedPlayer && UI.General.CombatUnit.Unit.MovePoints > 0;
            if (canActNow)
            {
                CombatMode combatMode = UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(ObjectToInt(objectValue))].GetCombatMode(UI.General.CombatUnit!.Unit.Troop);
                canActNow = !(combatMode is >= CombatMode.ShortRange and <= CombatMode.LongRange || AbilityId.FromInt32(ObjectToInt(objectValue)) == AbilityId.SpellCasting) || UI.General.CombatUnit.Unit.Troop.Moves == UI.General.CombatUnit.Unit.MovePoints;
            }

            isEnabled = canActNow;
        }

        sender.TextColor = isEnabled ? new Color(255, 254, 223) : new Color(160, 169, 143);
    }

    // AoWUnitWindow.pas:502
    public void HelpClick() => UI.General.PlayButtonSound(ButtonSound.Click);

    // AoWUnitWindow.pas:507
    public void T1AbilityLBChange(ListBox sender)
    {
        if (!MainWindow.ValidateSubject())
        {
            AbilityUseButton.Visible = false;
            UI.General.SelectedUnit = null;
            return;
        }

        AbilityAbilityList.Selected = sender.Selected;
        AbilityTypeList.Selected = sender.Selected;
        AbilitySourceList.Selected = sender.Selected;
        StrategicMap strategicMap = UI.Engine.StrategicMap;
        if (strategicMap.CombatMap is null)
        {
            // ValidateSubject tested the unit.
            if (UI.General.SelectedUnit!.Player == strategicMap.SeatedPlayer && AbilityAbilityList.Selected > -1)
            {
                object? objectValue = AbilityAbilityList.Items.Objects[AbilityAbilityList.Selected];
                Ability? ability = UI.Engine.GamePack.AbilityControl.FindAbility(AbilityId.FromInt32(ObjectToInt(objectValue)));
                if (ability is not null && ability.GetEnabled(UI.General.SelectedUnit))
                {
                    if (UI.Engine.StrategicMap.CombatMap is null)
                    {
                        AbilityControlTypes controlType = ability.GetControlType(UI.General.SelectedUnit);
                        AbilityUseButton.Visible = controlType.Contains(AbilityControlTypes.Action);
                    }
                    else
                    {
                        bool isUsedAtRange = UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(ObjectToInt(objectValue))].GetCombatMode(UI.General.SelectedUnit) != CombatMode.None;
                        if (isUsedAtRange)
                        {
                            isUsedAtRange = UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(ObjectToInt(objectValue))].GetCombatMode(UI.General.SelectedUnit) != CombatMode.Melee;
                        }

                        AbilityUseButton.Visible = isUsedAtRange;
                    }

                    if (AbilityUseButton.Visible)
                    {
                        string name = ability.GetName(UI.General.SelectedUnit);
                        string useText = AbilityRules.Format(UI.Engine.TranslateResourceString(s_useFormat), arguments: [name]);
                        AbilityUseButton.Text = useText;
                    }
                }
                else
                {
                    AbilityUseButton.Visible = false;
                }
            }
            else
            {
                AbilityUseButton.Visible = false;
            }
        }
        else
        {
            bool isCombatAction = AbilityAbilityList.Selected > -1 && UI.General.CombatUnit is not null;
            if (isCombatAction)
            {
                object? objectValue = AbilityAbilityList.Items.Objects[AbilityAbilityList.Selected];
                isCombatAction = UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(ObjectToInt(objectValue))].GetControlType(UI.General.CombatUnit!.Unit.Troop).Contains(AbilityControlTypes.CombatAction);
            }

            // isCombatAction is true only with a combat unit.
            bool canActNow = isCombatAction && UI.General.CombatUnit!.Unit.Player == UI.Engine.CombatMap.SeatedPlayer && UI.General.CombatUnit.Unit.MovePoints > 0;
            if (canActNow)
            {
                object? objectValue = AbilityAbilityList.Items.Objects[AbilityAbilityList.Selected];
                CombatMode combatMode = UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(ObjectToInt(objectValue))].GetCombatMode(UI.General.CombatUnit!.Unit.Troop);
                canActNow = !(combatMode is >= CombatMode.ShortRange and <= CombatMode.LongRange || AbilityId.FromInt32(ObjectToInt(AbilityAbilityList.Items.Objects[AbilityAbilityList.Selected])) == AbilityId.SpellCasting) || UI.General.CombatUnit.Unit.Troop.Moves == UI.General.CombatUnit.Unit.MovePoints;
            }

            if (canActNow)
            {
                AbilityUseButton.Visible = true;
                object? objectValue = AbilityAbilityList.Items.Objects[AbilityAbilityList.Selected];
                string name = UI.Engine.GamePack.AbilityControl[AbilityId.FromInt32(ObjectToInt(objectValue))].GetName(UI.General.CombatUnit!.Unit.Troop);
                string useText = AbilityRules.Format(UI.Engine.TranslateResourceString(s_useFormat), arguments: [name]);
                AbilityUseButton.Text = useText;
            }
            else
            {
                AbilityUseButton.Visible = false;
            }
        }
    }

    // AoWUnitWindow.pas:562
    public void T1SbarChange()
    {
        AbilityAbilityList.ListOffset = AbilityScrollBar.Position;
        AbilityTypeList.ListOffset = AbilityScrollBar.Position;
    }

    // AoWUnitWindow.pas:575
    public void UnitWinResize()
    {
        MainWindow.Alignment.LeftOffset = MainWindow.WinLeft;
        MainWindow.Alignment.TopOffset = MainWindow.WinTop;
        MainWindow.Alignment.AlignHeight = AlignHeight.Top;
        MainWindow.Alignment.AlignWidth = AlignWidth.Left;
    }

    // AoWUnitWindow.pas:586
    public void UnitWindowCreate()
    {
        _itemType = ItemType.Use;
        MainWindow.HasSubject = () => UI.General.SelectedUnit is not null;
    }

    // AoWUnitWindow.pas:591
    public void UnitWinUpdate()
    {
        if (MainWindow.Visible)
        {
            _highlight += _highlightStep;
            if (_highlight is > HighestHighlightIntensity or < LowestHighlightIntensity)
            {
                _highlightStep = -_highlightStep;
                _highlight += _highlightStep;
            }

            switch (_itemType)
            {
                case ItemType.Attack:
                    AttackSlotCheckBox.IsDrawn = false;
                    break;
                case ItemType.Defense:
                    DefendSlotCheckBox.IsDrawn = false;
                    break;
                case ItemType.Head:
                    HeadSlotCheckBox.IsDrawn = false;
                    break;
                case ItemType.Torso:
                    TorsoSlotCheckBox.IsDrawn = false;
                    break;
                case ItemType.Ring:
                    LeftRingCheckBox.IsDrawn = false;
                    RightRingCheckBox.IsDrawn = false;
                    break;
                case ItemType.Scroll:
                case ItemType.Use:
                default:
                    break;
            }

            if (_heldItem is not null)
            {
                _blinkDelay -= 1;
                if (_blinkDelay < 0)
                {
                    _blinkDelay = 2;
                    _itemVisible = !_itemVisible;
                }
            }
        }
    }

    // AoWUnitWindow.pas:620
    public void T1SortNameClick(int button)
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        List<ListBox> lists = [];
        lists.Add(AbilityAbilityList);
        lists.Add(AbilityTypeList);
        lists.Add(AbilitySourceList);
        UI.General.SortLists(lists, order: ListSortOrder.NameAscending);
        AbilityUseButton.Visible = false;
    }

    // AoWUnitWindow.pas:631
    public void T1SortTypeClick(int button)
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        List<ListBox> lists = [];
        lists.Add(AbilityTypeList);
        lists.Add(AbilityAbilityList);
        lists.Add(AbilitySourceList);
        UI.General.SortLists(lists, order: ListSortOrder.NameAscending);
        AbilityUseButton.Visible = false;
    }

    // AoWUnitWindow.pas:642
    public void T1SortSourceClick(int button)
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        List<ListBox> lists = [];
        lists.Add(AbilitySourceList);
        lists.Add(AbilityAbilityList);
        lists.Add(AbilityTypeList);
        UI.General.SortLists(lists, order: ListSortOrder.NameAscending);
        AbilityUseButton.Visible = false;
    }

    // AoWUnitWindow.pas:653
    public void UseAbility()
    {
        if (!MainWindow.ValidateSubject())
        {
            UI.General.SelectedUnit = null;
            return;
        }

        UI.General.PlayButtonSound(ButtonSound.Click);
        object? objectValue = AbilityAbilityList.Items.Objects[AbilityAbilityList.Selected];
        Ability? ability = UI.Engine.GamePack.AbilityControl.FindAbility(AbilityId.FromInt32(ObjectToInt(objectValue)));
        // ValidateSubject tested the unit.
        if (ability is not null && ability.GetEnabled(UI.General.SelectedUnit!))
        {
            StrategicMap strategicMap = UI.Engine.StrategicMap;
            if (strategicMap.CombatMap is null)
            {
                if (UI.General.SelectedUnit!.Player == strategicMap.SeatedPlayer)
                {
                    Verdict verdict = ability.Activate(UI.General.SelectedUnit);
                    if (verdict.IsAllowed)
                    {
                        MainWindow.Visible = false;
                    }
                    else if (verdict.Text is { } text && !IsEmpty(text))
                    {
                        UI.Engine.StrategicMap.ShowWarning(text);
                    }
                }
            }
            else
            {
                if (UI.General.CombatUnit is not null && UI.General.CombatUnit.Unit.CombatPlayer == UI.Engine.CombatMap.SeatedCombatPlayer)
                {
                    if (UI.General.CombatUnit.SelectAbility(ObjectToInt(objectValue)) > -1)
                    {
                        MainWindow.Visible = false;
                    }
                }
            }
        }
    }

    // AoWUnitWindow.pas:676
    public void UseItemClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (_heldItem is { } held && UI.General.SelectedUnit is Hero hero)
        {
            if (UI.Engine.StrategicMap.WarnUnlessAllowed(hero.CanUseItem(held.ItemId)))
            {
                _ = hero.UseItem(held.ItemId);
            }
        }
    }

    // AoWUnitWindow.pas:688
    public void UnitTabChange()
    {
        // A tab that only gets another number with the layout makes no sound.
        if (!_isFollowingLayout)
        {
            UI.General.PlayButtonSound(ButtonSound.Click);
        }
    }

    // AoWUnitWindow.pas:693
    public void UnitWinMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (button == MouseButton.Right && _heldItem is not null && ItemMover() is not null)
        {
            EmptyHand();
        }
    }

    // AoWUnitWindow.pas:714
    public void GroundRClick() => UpdateGround(_groundOffset + GroundStep);

    // AoWUnitWindow.pas:719
    public void GroundLClick() => UpdateGround(_groundOffset - GroundStep);

    // AoWUnitWindow.pas:724
    public void CloseClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        MainWindow.Visible = false;
    }

    // AoWUnitWindow.pas:730
    public void Gnd1Draw(UIComponent sender, LockedSurface lockedSurface)
    {
        UIComponent component = sender;
        if (component.Tag != -1 && UI.General.SelectedUnit is Hero heroUnit)
        {
            Hero hero = heroUnit;
            Item? item = hero.Inventory.Items.FindItem(component.Tag) ?? hero.HeroItems.Items.FindItem(component.Tag);
            if (item is null)
            {
                if (hero.GetItemsOnGround() is not null)
                {
                    // The test above read the ground.
                    item = hero.GetItemsOnGround()!.FindItem(component.Tag);
                }
            }

            if (item is not null)
            {
                UIComponent checkBox = component;
                item.GetImage()?.ShowClipped(InventoryPanel.AbsoluteLeft + checkBox.WinLeft, InventoryPanel.AbsoluteTop + checkBox.WinTop, lockedSurface);
            }
        }
    }

    // The opening of the frame for the face, in the picture of the frame.
    private const int FaceLeft = 29;
    private const int FaceTop = 28;
    private const int FaceRight = FaceLeft + UIGraphics.FaceWidth;
    private const int FaceBottom = FaceTop + UIGraphics.FaceHeight;

    // AoWUnitWindow.pas:750
    public void FrLShPreDraw(UIComponent sender, LockedSurface lockedSurface)
    {
        if (UI.General.SelectedUnit is not null)
        {
            if (UI.General.SelectedUnit.GetFace() is not null)
            {
                UIComponent image = sender;
                Rect faceRectangle = new(image.WinLeft + FaceLeft, image.WinTop + FaceTop, image.WinLeft + FaceRight, image.WinTop + FaceBottom);

                UI.General.SelectedUnit.ShowFace(faceRectangle, lockedSurface);
            }
        }
    }

    // AoWUnitWindow.pas:763
    public void FrRShPreDraw(UIComponent sender, LockedSurface lockedSurface)
    {
        if (UI.General.SelectedUnit is not null)
        {
            _showInfo.Direction = 3;
            _showInfo.Overlays = UI.General.SelectedUnit is Hero
                ? UnitOverlayModes.None
                : UnitOverlayModes.Rank;

            UIComponent image = sender;
            _ = UI.General.SelectedUnit.Show(image.WinLeft + 49, image.WinTop + 78, lockedSurface, info: _showInfo);
        }
    }

    // AoWUnitWindow.pas:855
    public void Gnd3MouseDown(CheckBox sender, MouseButton button, ShiftStates shift, int x, int y)
    {
        // A dead hero has no player, and nobody moves his items.
        if (UI.General.SelectedUnit is { Player: not null })
        {
            if (!UI.Engine.StrategicMap.Players[UI.General.SelectedUnit.Player].IsBusy)
            {
                if (button == MouseButton.Right)
                {
                    sender.PopupMenu = sender.Tag == -1 ? null : UI.ItemBanner.BannerMenu;

                    UI.ItemBanner.ItemId = sender.Tag;
                }
                else
                {
                    if (sender == HeldSlot)
                    {
                        sender.Checked = false;
                    }
                }
            }
        }
    }

    // AoWUnitWindow.pas:871
    public void HeadDraw(UIComponent sender, LockedSurface lockedSurface)
    {
        Gnd1Draw(sender, lockedSurface);
        if (_heldItem is { } held && sender.Tag != held.ItemId && _itemType == ItemType.Head)
        {
            UIComponent checkBox = sender;
            ImageDraw.Required(UI.Graphics.UnitWindow, index: SlotHighlightPicture).ShowBlended(InventoryPanel.AbsoluteLeft + checkBox.WinLeft, InventoryPanel.AbsoluteTop + checkBox.WinTop, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[_highlight]);
        }
    }

    // AoWUnitWindow.pas:881
    public void TorsoDraw(UIComponent sender, LockedSurface lockedSurface)
    {
        Gnd1Draw(sender, lockedSurface);
        if (_heldItem is { } held && sender.Tag != held.ItemId && _itemType == ItemType.Torso)
        {
            UIComponent checkBox = sender;
            ImageDraw.Required(UI.Graphics.UnitWindow, index: SlotHighlightPicture).ShowBlended(InventoryPanel.AbsoluteLeft + checkBox.WinLeft, InventoryPanel.AbsoluteTop + checkBox.WinTop, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[_highlight]);
        }
    }

    // AoWUnitWindow.pas:891
    public void AttackDraw(UIComponent sender, LockedSurface lockedSurface)
    {
        Gnd1Draw(sender, lockedSurface);
        if (_heldItem is { } held && sender.Tag != held.ItemId && _itemType == ItemType.Attack)
        {
            UIComponent checkBox = sender;
            ImageDraw.Required(UI.Graphics.UnitWindow, index: SlotHighlightPicture).ShowBlended(InventoryPanel.AbsoluteLeft + checkBox.WinLeft, InventoryPanel.AbsoluteTop + checkBox.WinTop, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[_highlight]);
        }
    }

    // AoWUnitWindow.pas:901
    public void DefendDraw(UIComponent sender, LockedSurface lockedSurface)
    {
        Gnd1Draw(sender, lockedSurface);
        if (_heldItem is { } held && sender.Tag != held.ItemId && _itemType == ItemType.Defense)
        {
            UIComponent checkBox = sender;
            ImageDraw.Required(UI.Graphics.UnitWindow, index: SlotHighlightPicture).ShowBlended(InventoryPanel.AbsoluteLeft + checkBox.WinLeft, InventoryPanel.AbsoluteTop + checkBox.WinTop, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[_highlight]);
        }
    }

    // AoWUnitWindow.pas:911
    public void RingLDraw(UIComponent sender, LockedSurface lockedSurface)
    {
        Gnd1Draw(sender, lockedSurface);
        if (_heldItem is { } held && sender.Tag != held.ItemId && _itemType == ItemType.Ring)
        {
            UIComponent checkBox = sender;
            ImageDraw.Required(UI.Graphics.UnitWindow, index: SlotHighlightPicture).ShowBlended(InventoryPanel.AbsoluteLeft + checkBox.WinLeft, InventoryPanel.AbsoluteTop + checkBox.WinTop, lockedSurface, table: GraphicsState.IntensityBlendTable.LookupTables[_highlight]);
        }
    }

    // AoWUnitWindow.pas:921
    public void DisbandBtnClick()
    {
        string disbandUnit = UI.Engine.TranslateResourceString(s_disbandUnitText);
        string confirm = UI.Engine.TranslateResourceString(LobbyText.ConfirmText);
        UI.ConfirmationDialog.Confirm(confirm, text: disbandUnit, onConfirmed: DisbandSelectedUnit);
    }

    // AOWDialogWin.pas:73, action 7.
    private void DisbandSelectedUnit()
    {
        if (UI.General.SelectedUnit is not null)
        {
            if (UI.Engine.StrategicMap.WarnUnlessAllowed(UI.General.SelectedUnit.CanDisband()))
            {
                if (UI.General.SelectedUnit.Disband())
                {
                    UI.UnitWindow.MainWindow.Visible = false;
                }
            }
        }
    }

    // AoWUnitWindow.pas:926
    public void T1AbilityLBMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (button == MouseButton.Right && UI.General.SelectedUnit is not null && AbilityAbilityList.Selected != -1)
        {
            object? objectValue = AbilityAbilityList.Items.Objects[AbilityAbilityList.Selected];
            Ability? ability = UI.Engine.GamePack.AbilityControl.FindAbility(AbilityId.FromInt32(ObjectToInt(objectValue)));
            if (ability is not null)
            {
                UI.InfoBanner.ShowInfo(ability.GetName(null), description: ability.Description);
            }
        }
    }

    // AoWUnitWindow.pas:937
    public void UnitWinKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key is VirtualKey.Escape)
        {
            MainWindow.Visible = false;
        }
    }

    // AoWUnitWindow.pas:944
    public void PPrevClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (UI.General.UnitList is not null)
        {
            int slotIndex = UI.General.IndexOfUnit(UI.General.SelectedUnit);
            if (slotIndex > -1 && UI.General.SelectedUnits[0] > -1)
            {
                slotIndex -= 1;
                if (slotIndex < 0)
                {
                    slotIndex = UI.General.SelectedUnits.FindLastIndex(static unit => unit != -1);
                }

                Troop? troop = UI.General.UnitList.Units.GetUnitOrNull(UI.General.SelectedUnits[slotIndex]);
                UI.General.SelectedUnit = troop;
                ShowUnit();
            }
        }
    }

    // AoWUnitWindow.pas:966
    public void PNextClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        if (UI.General.UnitList is not null)
        {
            int slotIndex = UI.General.IndexOfUnit(UI.General.SelectedUnit);
            if (slotIndex > -1)
            {
                slotIndex += 1;
                if (slotIndex >= UI.General.SelectedUnits.Length)
                {
                    slotIndex = 0;
                }

                if (UI.General.SelectedUnits[slotIndex] == -1)
                {
                    slotIndex = 0;
                }

                Troop? troop = UI.General.UnitList.Units.GetUnitOrNull(UI.General.SelectedUnits[slotIndex]);
                UI.General.SelectedUnit = troop;
                ShowUnit();
            }
        }
    }

    private static readonly string s_moraleFormat = "Morale: %s";
    private static readonly string s_useFormat = "Use %s";
    private static readonly ImmutableArray<string> s_moraleTexts = ["Terrible", "Poor", "Okay", GameText.GoodText, "High"];
    private static readonly string s_abilitiesText = "Abilities";
    private static readonly string s_infoText = "Info";
    private static readonly string s_noneText = "None";
    private static readonly string s_creatureText = "Creature";
    private static readonly string s_machineText = "Machine";
    private static readonly string s_unitText = "Unit";
    private static readonly string s_leaderText = "Leader";
    private static readonly string s_heroText = "Hero";
    private static readonly string s_noLeaderText = "Hero has no Leader";
    private static readonly string s_leaderSpheresText = "Leaders magic spheres";
    private static readonly string s_itemsText = "Items";
    // The original has no such tabs, so no language has these two texts.
    private const string DescriptionTabText = "Description";
    private const string SpheresTabText = "Spheres";
    private static readonly string s_levelText = "Level";
    private static readonly string s_experienceText = "Exp";
    private static readonly string s_disbandUnitText = "Disband this unit?";

    private int CompareUnitAbilities(string leftName, string rightName, object? leftAbilityObject, object? rightAbilityObject)
    {
        GamePack gamePack = UI.Engine.GamePack;
        Ability? leftAbility = gamePack.AbilityControl[AbilityId.FromInt32(ObjectToInt(leftAbilityObject))];
        Ability? rightAbility = gamePack.AbilityControl[AbilityId.FromInt32(ObjectToInt(rightAbilityObject))];
        // The window sorts the abilities of the unit that it shows.
        int leftRank = (leftAbility.GetEnabled(UI.General.SelectedUnit!) && leftAbility.GetControlType(UI.General.SelectedUnit!).Contains(AbilityControlTypes.Action)) ? 10 : 0;
        int rightRank = (rightAbility.GetEnabled(UI.General.SelectedUnit!) && rightAbility.GetControlType(UI.General.SelectedUnit!).Contains(AbilityControlTypes.Action)) ? 10 : 0;
        int sortOrder = rightRank - leftRank;
        if (sortOrder == 0)
        {
            sortOrder = CompareStr(leftName, rightName);
        }
        return sortOrder;
    }
}
