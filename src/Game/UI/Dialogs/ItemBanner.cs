// Translated from AoWItemBanner.pas.
using System.Globalization;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.UI.Dialogs;

public sealed partial class ItemBanner(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Label ItemNameLabel { get; private set; } = null!;
    public Menu BannerMenu { get; private set; } = null!;
    public Image AttackIcon { get; private set; } = null!;
    public Image DefenseIcon { get; private set; } = null!;
    public Image DamageIcon { get; private set; } = null!;
    public Image ResistanceIcon { get; private set; } = null!;
    public Label AttackLabel { get; private set; } = null!;
    public Label DefenseLabel { get; private set; } = null!;
    public Label DamageLabel { get; private set; } = null!;
    public Label ResistanceLabel { get; private set; } = null!;
    public UserDrawBox ItemView { get; private set; } = null!;
    public ListBox AbilityList { get; private set; } = null!;

    // The values of the item that are not zero stand in two columns below its name.
    private const int FirstColumn = 30;
    private const int FirstRow = 100;
    private const int ColumnWidth = 50;
    private const int EndColumn = FirstColumn + (2 * ColumnWidth);
    private const int RowHeight = 20;

    // The places of the icon and of the number in a cell.
    private const int IconLeft = 10;
    private const int LabelLeft = 30;
    private const int LabelTop = 5;

    private const int LargestHeight = 200;

    // AoWItemBanner.pas:46
    public void IBannerPopupShow()
    {
        Item? item = UI.Engine.StrategicMap.ItemControl.FindItem(ItemId);
        if (item is not null)
        {
            ItemNameLabel.Text = item.OwnerName;
            AttackIcon.Visible = false;
            DamageIcon.Visible = false;
            DefenseIcon.Visible = false;
            ResistanceIcon.Visible = false;
            AttackLabel.Visible = false;
            DamageLabel.Visible = false;
            DefenseLabel.Visible = false;
            ResistanceLabel.Visible = false;
            int x = FirstColumn;
            int y = FirstRow;
            if (item.Attack != 0)
            {
                AttackLabel.Text = item.Attack.ToString(CultureInfo.InvariantCulture);
                AttackLabel.Visible = true;
                AttackIcon.Visible = true;
                AttackIcon.WinLeft = x + IconLeft;
                AttackLabel.WinLeft = x + LabelLeft;
                AttackIcon.WinTop = y;
                AttackLabel.WinTop = y + LabelTop;
                x += ColumnWidth;
                if (x == EndColumn)
                {
                    x = FirstColumn;
                    y += RowHeight;
                }
            }

            if (item.Damage != 0)
            {
                DamageLabel.Text = item.Damage.ToString(CultureInfo.InvariantCulture);
                DamageLabel.Visible = true;
                DamageIcon.Visible = true;
                DamageIcon.WinLeft = x + IconLeft;
                DamageLabel.WinLeft = x + LabelLeft;
                DamageIcon.WinTop = y;
                DamageLabel.WinTop = y + LabelTop;
                x += ColumnWidth;
                if (x == EndColumn)
                {
                    x = FirstColumn;
                    y += RowHeight;
                }
            }

            if (item.Defense != 0)
            {
                DefenseLabel.Text = item.Defense.ToString(CultureInfo.InvariantCulture);
                DefenseLabel.Visible = true;
                DefenseIcon.Visible = true;
                DefenseIcon.WinLeft = x + IconLeft;
                DefenseLabel.WinLeft = x + LabelLeft;
                DefenseIcon.WinTop = y;
                DefenseLabel.WinTop = y + LabelTop;
                x += ColumnWidth;
                if (x == EndColumn)
                {
                    x = FirstColumn;
                    y += RowHeight;
                }
            }

            if (item.Resistance != 0)
            {
                ResistanceLabel.Text = item.Resistance.ToString(CultureInfo.InvariantCulture);
                ResistanceLabel.Visible = true;
                ResistanceIcon.Visible = true;
                ResistanceIcon.WinLeft = x + IconLeft;
                ResistanceLabel.WinLeft = x + LabelLeft;
                ResistanceIcon.WinTop = y;
                ResistanceLabel.WinTop = y + LabelTop;
                x += ColumnWidth;
                if (x == EndColumn)
                {
                    x = FirstColumn;
                    y += RowHeight;
                }
            }

            if (x != FirstColumn)
            {
                y += RowHeight;
            }

            AbilityList.Items.Clear();
            AbilityList.Alignment.TopOffset = y + 10;
            foreach (Ability ability in item.OwnAbilities)
            {
                // The list leaves Walking out, as the original starts after it.
                if (ability.AbilityId != AbilityId.Walking && ability.GetEnabled(item))
                {
                    _ = AbilityList.Items.AddObject(ability.GetName(item), item: IntToObject(ability.AbilityId.Value));
                }
            }

            int count = AbilityList.Items.Count;
            BannerMenu.WinHeight = (count * AbilityList.ItemHeight) + y + 50;
            if (BannerMenu.WinHeight > LargestHeight)
            {
                BannerMenu.WinHeight = LargestHeight;
            }
        }
    }

    // AoWItemBanner.pas:140
    public void IBannerPopupMouseDown(int sender, int button, int shift, int x, int y)
    {
        if (button == 1)
        {
            UI.ItemBanner.BannerMenu.Visible = false;
        }
    }

    // AoWItemBanner.pas:145
    public void DrawBoxPreDraw(LockedSurface lockedSurface)
    {
        Item? item = UI.Engine.StrategicMap.ItemControl.FindItem(ItemId);
        item?.Show(ItemView.WinLeft, ItemView.WinTop, surface: lockedSurface);
    }

    internal int ItemId { get; set; }
}
