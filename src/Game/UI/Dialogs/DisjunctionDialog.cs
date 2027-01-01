// Translated from AoWDisjunctionDlg.pas.
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Graphics;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.UI.Dialogs;

// caster, sort order, map location
public sealed partial class DisjunctionDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Label DisjunctionChanceLabel { get; private set; } = null!;
    public Label DisjunctionManaLabel { get; private set; } = null!;
    public ListBox OwnerList { get; private set; } = null!;
    public ListBox EnchantmentList { get; private set; } = null!;
    public VerticalScrollBar EnchantmentsScrollBar { get; private set; } = null!;
    public HorizontalScrollBar ChanceSlider { get; private set; } = null!;
    public UserDrawBox MapView { get; private set; } = null!;

    // The caster that the open window shows. Execute sets it and the hide clears it.
    [AllowNull]
    private DisjunctionSpellCaster Caster { get; set; }

    private DisjunctionSpellCaster? CasterOrNull => Caster;

    private enum EnchantmentColumnSort : byte
    {
        EnchantmentAscending = 0,
        EnchantmentDescending = 1,
        OwnerAscending = 2,
        OwnerDescending = 3,
    }

    private EnchantmentColumnSort _sortOrder;

    private MapCoordinate Location { get; set; }

    // AoWDisjunctionDlg.pas:179
    public void ClearCaster()
    {
        UI.General.Manager.OverlayPriority = 0;
        Caster = null;
    }

    // The next opening fills the list.
    internal override void ForgetWorld() => EnchantmentList.Items.Clear();

    // AoWDisjunctionDlg.pas:189
    public void UpdateEnchantments()
    {
        GlobalMagicControl? magic = UI.Engine.StrategicMap.GlobalMagicControl;
        EnchantmentList.Items.Clear();
        OwnerList.Items.Clear();
        for (int i = 0, last = magic.Enchantments.Count - 1; i <= last; i++)
        {
            StrategicMap strategicMap = UI.Engine.StrategicMap;
            if (magic.Enchantments[i].PlayerIndex != strategicMap.SeatedPlayer)
            {
                if (magic.Enchantments[i].VisibleForPlayer(strategicMap.SeatedPlayer))
                {
                    if (magic.Enchantments[i].CanDispel(UI.Engine.StrategicMap.SeatedPlayer).IsAllowed)
                    {
                        string name = magic.Enchantments[i].GetName();
                        _ = EnchantmentList.Items.AddObject(name, item: magic.Enchantments[i]);
                        GlobalEnchantment enchantmentPlayerIndex = magic.Enchantments[i];
                        Player? player = UI.Engine.StrategicMap.Players[enchantmentPlayerIndex.PlayerIndex];
                        // A map with fixed leaders can have a player without one.
                        _ = OwnerList.Items.Add(player.Leader?.HeroName ?? UI.Engine.TranslateResourceString(GameTables.UnknownText));
                    }
                }
            }
        }

        SortEnchantments();
        UpdateChance();
    }

    // AoWDisjunctionDlg.pas:212
    public void SortEnchantments()
    {
        switch (_sortOrder)
        {
            case EnchantmentColumnSort.EnchantmentAscending:
                EnchantmentList.Items.SortStringsAscending(linkedStrings: [OwnerList.Items]);
                break;
            case EnchantmentColumnSort.EnchantmentDescending:
                EnchantmentList.Items.SortStringsDescending(linkedStrings: [OwnerList.Items]);
                break;
            case EnchantmentColumnSort.OwnerAscending:
                OwnerList.Items.SortStringsAscending(linkedStrings: [EnchantmentList.Items]);
                break;
            case EnchantmentColumnSort.OwnerDescending:
                OwnerList.Items.SortStringsDescending(linkedStrings: [EnchantmentList.Items]);
                break;
            default:
                break;
        }
    }

    // AoWDisjunctionDlg.pas:222
    public void UpdateChance()
    {
        DisjunctionManaLabel.TextColor = Caster.HasEnoughMana() ? Color.Silver : Color.Red;

        Spell? spell = UI.Engine.GamePack.SpellControl[SpellId.Disjunction];
        int? mana = Caster.GetMana();
        int spellMana = spell.CastingManaWithOriginalSlip;
        // A missing enchantment has no mana. The line shows the spell cost alone (deviations.md section 160).
        // The original-bug switch still draws the old "-1" total, which is the spell cost minus one.
        int total = mana is { } present ? spellMana + present : spellMana - 1;
        string manaText = mana is { } shown ? shown.ToString(CultureInfo.InvariantCulture) : "-1";
        DisjunctionManaLabel.Text = Caster.SelectedEnchantment() is null && !GateSwitches.EmulateOriginalBugs
            ? spellMana.ToString(CultureInfo.InvariantCulture)
            : $"{spellMana.ToString(CultureInfo.InvariantCulture)} + {manaText} = {total.ToString(CultureInfo.InvariantCulture)}";
        DisjunctionChanceLabel.Text = $"{Caster.DispelChance.ToString(CultureInfo.InvariantCulture)}%";
        int dispelChanceMax = Caster.DispelChanceMax;
        ChanceSlider.Max = dispelChanceMax;
        ChanceSlider.Position = Caster.DispelChance;
    }

    // AoWDisjunctionDlg.pas:233
    public void SelectEnchantment(int index)
    {
        if (index >= 0 && index < EnchantmentList.Items.Count)
        {
            EnchantmentList.Selected = index;
            OwnerList.Selected = index;
            Caster.Enchantment = (GlobalEnchantment?)EnchantmentList.Items.Objects[index];
            GlobalEnchantment? enchantment = Caster.SelectedEnchantment();
            if (enchantment is not null)
            {
                MapCoordinate location = enchantment.GetLocation();
                Location = new MapCoordinate(location.X, location.Y, location.MapLevel);
            }
            else
            {
                Location = Location.Cleared();
            }

            // Without a caster the window closes at its next update.
            if (!Location.IsPlaced && Caster.Source is { } source)
            {
                Location = source.Location;
            }

            UpdateChance();
        }
        else
        {
            EnchantmentList.Selected = -1;
            OwnerList.Selected = -1;
        }
    }

    // AoWDisjunctionDlg.pas:262
    public void Execute(DisjunctionSpellCaster caster)
    {
        Caster = caster;
        UpdateEnchantments();
        SelectEnchantment(0);
        UI.General.Manager.OverlayPriority = WindowManager.ModalOverlayPriority;
        Window.HasSubject = () => CasterOrNull is null || Caster.Valid();
        Window.Visible = true;
    }

    // AoWDisjunctionDlg.pas:76
    public void CancelBtnClick() => Window.Visible = false;

    // AoWDisjunctionDlg.pas:82
    public void CastBtnClick()
    {
        if (!Window.ValidateSubject())
        {
            return;
        }

        Verdict verdict = Caster.CanCast();
        if (verdict.IsAllowed)
        {
            if (Caster.Cast())
            {
                Window.Visible = false;
            }
        }
        else
        {
            UI.Engine.StrategicMap.ShowRefusalMessage(verdict);
        }
    }

    // AoWDisjunctionDlg.pas:94
    public void EnchantmentListChange() => SelectEnchantment(EnchantmentList.Selected);

    // AoWDisjunctionDlg.pas:100
    public void OwnerListChange() => SelectEnchantment(OwnerList.Selected);

    // AoWDisjunctionDlg.pas:106
    public void ChanceSliderChange()
    {
        Caster.DispelChance = ChanceSlider.Position;
        UpdateChance();
    }

    // AoWDisjunctionDlg.pas:113
    public void EnchantmentsScrollBarChange()
    {
        EnchantmentList.ListOffset = EnchantmentsScrollBar.Position;
        OwnerList.ListOffset = EnchantmentsScrollBar.Position;
    }

    // AoWDisjunctionDlg.pas:120
    public void SortEnchantmentClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _sortOrder = _sortOrder == EnchantmentColumnSort.EnchantmentAscending
            ? EnchantmentColumnSort.EnchantmentDescending
            : EnchantmentColumnSort.EnchantmentAscending;

        SortEnchantments();
        KeepHeldEnchantment(intoView: true);
    }

    // AoWDisjunctionDlg.pas:128
    public void SortClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _sortOrder = _sortOrder == EnchantmentColumnSort.OwnerAscending
            ? EnchantmentColumnSort.OwnerDescending
            : EnchantmentColumnSort.OwnerAscending;

        SortEnchantments();
        KeepHeldEnchantment(intoView: true);
    }

    // The list changes while the window is open. MapEvents calls this from the global magic event.
    public void RefreshWhileOpen()
    {
        // A dialog without its layout has no window.
        if (GateSwitches.EmulateOriginalBugs || Window is null || !Window.Visible || CasterOrNull is null)
        {
            return;
        }

        bool intoView = HeldRow.IsInView(index: EnchantmentList.Selected, list: EnchantmentList);
        UpdateEnchantments();
        KeepHeldEnchantment(intoView: intoView);
    }

    // The original leaves the highlight on the index after a sort (deviations.md section 160).
    private void KeepHeldEnchantment(bool intoView)
    {
        if (GateSwitches.EmulateOriginalBugs || CasterOrNull is null)
        {
            return;
        }

        GlobalEnchantment? held = Caster.Enchantment;
        int index = held is null ? -1 : HeldRow.IndexOf(EnchantmentList.Items, holds: item => item == held);
        if (index >= 0)
        {
            SelectEnchantment(index);
            HeldRow.Show(index, bar: EnchantmentsScrollBar, list: EnchantmentList, intoView: intoView, linked: [OwnerList]);
            return;
        }

        Caster.Enchantment = null;
        SelectEnchantment(-1);
        UpdateChance();
        HeldRow.Show(index: -1, bar: EnchantmentsScrollBar, list: EnchantmentList, intoView: false, linked: [OwnerList]);
    }

    // AoWDisjunctionDlg.pas:136
    public void DlgHide() => ClearCaster();

    // AoWDisjunctionDlg.pas:142
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Escape)
        {
            Window.Visible = false;
        }
    }

    // AoWDisjunctionDlg.pas:148
    public void MapViewDraw(UIComponent sender, LockedSurface lockedSurface)
    {
        Rect viewRectangle = new(Window.WinLeft + sender.WinLeft + 1, Window.WinTop + sender.WinTop + 1, Window.WinLeft + sender.WinLeft + sender.WinWidth - 2, Window.WinTop + sender.WinTop + sender.WinHeight - 2);
        int viewWidth = viewRectangle.Right - viewRectangle.Left;
        int viewHeight = viewRectangle.Bottom - viewRectangle.Top;
        (int x, int y) = HexGeometry.HexToPixel(Location.X, Location.Y);
        x = x + (HexGeometry.ColumnPixels / 2) - (viewWidth >>> 1);
        y = y + (HexGeometry.RowPixels / 2) - (viewHeight >>> 1);
        if (x < MapPicture.HiddenEdge)
        {
            x = MapPicture.HiddenEdge;
        }

        if (y < MapPicture.HiddenEdge)
        {
            y = MapPicture.HiddenEdge;
        }

        LockedSurface mapSurfaceDescription = LockedSurface.CreateFrom(lockedSurface, region: viewRectangle);
        _ = UI.Engine.StrategicMap.SetViewPort(x, y, mapLevel: Location.MapLevel, viewRectangle.Right - viewRectangle.Left, viewRectangle.Bottom - viewRectangle.Top);
        UI.Engine.StrategicMap.UpdateStaticScene();
        UI.Engine.StrategicMap.UpdateDynamicScene();
        UI.Engine.StrategicMap.DrawStaticScene(in mapSurfaceDescription);
        UI.Engine.StrategicMap.DrawDynamicScene(mapSurfaceDescription);
    }

    // AoWDisjunctionDlg.pas:170
    public void MapViewUpdate()
    {
        UI.General.Manager.OverlayPriority = WindowManager.ModalOverlayPriority;
        MapView.IsDrawn = MapView.IsDrawn && (UI.Engine.StrategicMap.Frame & 1) != 0;
    }
}
