// Translated from AoWMagic.pas.
using System.Globalization;
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Rtl;
using Aow.Rtl.Host;

namespace Aow.Game.UI.Dialogs;

// enchantment sort, global sort, power sort
public sealed partial class MagicWindow(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Label ResearchPointsLabel { get; private set; } = null!;
    public ListBox<Enchantment> EnchantmentList { get; private set; } = null!;
    public ListBox UpkeepList { get; private set; } = null!;
    public ListBox BindingList { get; private set; } = null!;
    public Label NetManaLabel { get; private set; } = null!;
    public ListBox<GlobalEnchantment> GlobalEnchantmentList { get; private set; } = null!;
    public ListBox GlobalUpkeepList { get; private set; } = null!;
    public ListBox GlobalNameList { get; private set; } = null!;
    public Label SpellNameLabel { get; private set; } = null!;
    public Button GlobalDispelButton { get; private set; } = null!;
    public Button DispelButton { get; private set; } = null!;
    public Label ResearchTurnsLeftLabel { get; private set; } = null!;
    public Label SpellClassLabel { get; private set; } = null!;
    public Panel SpellPanel { get; private set; } = null!;
    public Label SpellCostLabel { get; private set; } = null!;
    public Label PowerLabel { get; private set; } = null!;
    public ListBox PowerValueList { get; private set; } = null!;
    public ListBox<PowerSource> PowerSourceList { get; private set; } = null!;
    public VerticalScrollBar EnchantmentScrollBar { get; private set; } = null!;
    public VerticalScrollBar GlobalEnchantmentScrollBar { get; private set; } = null!;
    public VerticalScrollBar PowerScrollBar { get; private set; } = null!;

    private enum EnchantmentListSort : byte
    {
        EnchantmentAscending = 0,
        EnchantmentDescending = 1,
        BindingAscending = 2,
        BindingDescending = 3,
        UpkeepAscending = 4,
        UpkeepDescending = 5,
    }

    private enum GlobalListSort : byte
    {
        EnchantmentAscending = 0,
        EnchantmentDescending = 1,
        NameAscending = 2,
        NameDescending = 3,
        UpkeepAscending = 4,
        UpkeepDescending = 5,
    }

    private enum PowerListSort : byte
    {
        SourceAscending = 0,
        SourceDescending = 1,
        ValueAscending = 2,
        ValueDescending = 3,
    }

    private EnchantmentListSort _enchantmentSort;
    private GlobalListSort _globalEnchantmentSort;
    private PowerListSort _powerSort;

    // AoWMagic.pas:133
    public void SelectEnchantment(int index)
    {
        if (index >= EnchantmentList.Items.Count)
        {
            index = EnchantmentList.Items.Count - 1;
        }

        EnchantmentList.Selected = index;
        BindingList.Selected = index;
        UpkeepList.Selected = index;
        DispelButton.Visible = index != -1;
    }

    // AoWMagic.pas:142
    public void SelectGlobalEnchantment(int index)
    {
        if (index >= GlobalEnchantmentList.Items.Count)
        {
            index = GlobalEnchantmentList.Items.Count - 1;
        }

        GlobalEnchantmentList.Selected = index;
        GlobalNameList.Selected = index;
        GlobalUpkeepList.Selected = index;
        if (index != -1)
        {
            GlobalEnchantment? enchantment = GlobalEnchantmentList.Items.Objects[index];
            StrategicMap? map = UI.Engine.StrategicMapOrNull;
            // No map or no enchantment means the dispel action is not possible.
            bool canRemove = enchantment is not null && map is not null && enchantment.CanRemove(map.SeatedPlayer).IsAllowed;
            GlobalDispelButton.Visible = canRemove;
        }
        else
        {
            GlobalDispelButton.Visible = false;
        }
    }

    // AoWMagic.pas:160
    public void SelectPowerSource(int index)
    {
        if (index >= PowerSourceList.Items.Count)
        {
            index = PowerSourceList.Items.Count - 1;
        }

        PowerSourceList.Selected = index;
        PowerValueList.Selected = index;
    }

    // AoWMagic.pas:167
    public void SortEnchantments()
    {
        switch (_enchantmentSort)
        {
            case EnchantmentListSort.EnchantmentAscending:
                EnchantmentList.Items.SortStringsAscending(linkedStrings: [BindingList.Items, UpkeepList.Items]);
                break;
            case EnchantmentListSort.EnchantmentDescending:
                EnchantmentList.Items.SortStringsDescending(linkedStrings: [BindingList.Items, UpkeepList.Items]);
                break;
            case EnchantmentListSort.BindingAscending:
                BindingList.Items.SortStringsAscending(linkedStrings: [EnchantmentList.Items, UpkeepList.Items]);
                break;
            case EnchantmentListSort.BindingDescending:
                BindingList.Items.SortStringsDescending(linkedStrings: [EnchantmentList.Items, UpkeepList.Items]);
                break;
            case EnchantmentListSort.UpkeepAscending:
                UpkeepList.Items.SortStringsNumericalAscending(linkedStrings: [EnchantmentList.Items, BindingList.Items]);
                break;
            case EnchantmentListSort.UpkeepDescending:
                UpkeepList.Items.SortStringsNumericalDescending(linkedStrings: [EnchantmentList.Items, BindingList.Items]);
                break;
            default:
                break;
        }
    }

    // AoWMagic.pas:179
    public void SortGlobalEnchantments()
    {
        switch (_globalEnchantmentSort)
        {
            case GlobalListSort.EnchantmentAscending:
                GlobalEnchantmentList.Items.SortStringsAscending(linkedStrings: [GlobalNameList.Items, GlobalUpkeepList.Items]);
                break;
            case GlobalListSort.EnchantmentDescending:
                GlobalEnchantmentList.Items.SortStringsDescending(linkedStrings: [GlobalNameList.Items, GlobalUpkeepList.Items]);
                break;
            case GlobalListSort.NameAscending:
                GlobalNameList.Items.SortStringsAscending(linkedStrings: [GlobalEnchantmentList.Items, GlobalUpkeepList.Items]);
                break;
            case GlobalListSort.NameDescending:
                GlobalNameList.Items.SortStringsDescending(linkedStrings: [GlobalEnchantmentList.Items, GlobalUpkeepList.Items]);
                break;
            case GlobalListSort.UpkeepAscending:
                GlobalUpkeepList.Items.SortStringsNumericalAscending(linkedStrings: [GlobalEnchantmentList.Items, GlobalNameList.Items]);
                break;
            case GlobalListSort.UpkeepDescending:
                GlobalUpkeepList.Items.SortStringsNumericalDescending(linkedStrings: [GlobalEnchantmentList.Items, GlobalNameList.Items]);
                break;
            default:
                break;
        }
    }

    // AoWMagic.pas:191
    public void SortPowerSources()
    {
        switch (_powerSort)
        {
            case PowerListSort.SourceAscending:
                PowerSourceList.Items.SortStringsAscending(linkedStrings: [PowerValueList.Items]);
                break;
            case PowerListSort.SourceDescending:
                PowerSourceList.Items.SortStringsDescending(linkedStrings: [PowerValueList.Items]);
                break;
            case PowerListSort.ValueAscending:
                PowerValueList.Items.SortStringsNumericalAscending(linkedStrings: [PowerSourceList.Items]);
                break;
            case PowerListSort.ValueDescending:
                PowerValueList.Items.SortStringsNumericalDescending(linkedStrings: [PowerSourceList.Items]);
                break;
            default:
                break;
        }
    }

    // The row stays with its enchantment across a sort and a rebuild (deviations.md section 160).
    private Enchantment? HeldEnchantment()
    {
        int selected = EnchantmentList.Selected;
        return (uint)selected >= (uint)EnchantmentList.Items.Count ? null : EnchantmentList.Items.Objects[selected];
    }

    private GlobalEnchantment? HeldGlobalEnchantment()
    {
        int selected = GlobalEnchantmentList.Selected;
        return (uint)selected >= (uint)GlobalEnchantmentList.Items.Count ? null : GlobalEnchantmentList.Items.Objects[selected];
    }

    private PowerSource? HeldPowerSource()
    {
        int selected = PowerSourceList.Selected;
        return (uint)selected >= (uint)PowerSourceList.Items.Count ? null : PowerSourceList.Items.Objects[selected];
    }

    private void FinishEnchantmentSort()
    {
        Enchantment? held = HeldEnchantment();
        SortEnchantments();
        KeepEnchantment(held, isRebuilt: false, scrollsIntoView: true);
    }

    private void FinishGlobalSort()
    {
        GlobalEnchantment? held = HeldGlobalEnchantment();
        SortGlobalEnchantments();
        KeepGlobalEnchantment(held, isRebuilt: false, scrollsIntoView: true);
    }

    private void FinishPowerSort()
    {
        PowerSource? held = HeldPowerSource();
        SortPowerSources();
        KeepPowerSource(held, scrollsIntoView: true);
    }

    private void KeepEnchantment(Enchantment? held, bool isRebuilt, bool scrollsIntoView)
    {
        if (GateSwitches.EmulateOriginalBugs)
        {
            if (isRebuilt)
            {
                SelectEnchantment(EnchantmentList.Selected);
            }

            return;
        }

        int index = held is null ? -1 : HeldRow.IndexOf(EnchantmentList.Items, holds: item => ReferenceEquals(item, held));
        SelectEnchantment(index);
        HeldRow.Show(index, bar: EnchantmentScrollBar, list: EnchantmentList, scrollsIntoView: scrollsIntoView, linked: [BindingList, UpkeepList]);
    }

    private void KeepGlobalEnchantment(GlobalEnchantment? held, bool isRebuilt, bool scrollsIntoView)
    {
        if (GateSwitches.EmulateOriginalBugs)
        {
            if (isRebuilt)
            {
                SelectGlobalEnchantment(GlobalEnchantmentList.Selected);
            }

            return;
        }

        int index = held is null ? -1 : HeldRow.IndexOf(GlobalEnchantmentList.Items, holds: item => ReferenceEquals(item, held));
        SelectGlobalEnchantment(index);
        HeldRow.Show(index, bar: GlobalEnchantmentScrollBar, list: GlobalEnchantmentList, scrollsIntoView: scrollsIntoView, linked: [GlobalNameList, GlobalUpkeepList]);
    }

    private void KeepPowerSource(PowerSource? held, bool scrollsIntoView)
    {
        if (GateSwitches.EmulateOriginalBugs)
        {
            return;
        }

        int index = held is null ? -1 : HeldRow.IndexOf(PowerSourceList.Items, holds: item => ReferenceEquals(item, held));
        SelectPowerSource(index);
        HeldRow.Show(index, bar: PowerScrollBar, list: PowerSourceList, scrollsIntoView: scrollsIntoView, linked: [PowerValueList]);
    }

    // AoWMagic.pas:203
    public void EnchantmentListDoubleClick()
    {
        bool hasSelection = EnchantmentList.Selected >= 0;
        if (hasSelection)
        {
            int count = EnchantmentList.Items.Count;
            hasSelection = EnchantmentList.Selected < count;
        }

        if (hasSelection)
        {
            // Each row keeps the object that it shows.
            EnchantmentList.Items.Objects[EnchantmentList.Selected]!.Select();
        }
    }

    // AoWMagic.pas:210
    public void EnchantmentListMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (button == MouseButton.Right)
        {
            bool hasSelection = EnchantmentList.Selected >= 0;
            if (hasSelection)
            {
                int count = EnchantmentList.Items.Count;
                hasSelection = EnchantmentList.Selected < count;
            }

            if (hasSelection)
            {
                // Each row keeps the object that it shows.
                _ = EnchantmentList.Items.Objects[EnchantmentList.Selected]!.CenterToLocation();
            }
        }
    }

    // AoWMagic.pas:218
    public void DispelBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        bool hasSelection = EnchantmentList.Selected >= 0;
        if (hasSelection)
        {
            int count = EnchantmentList.Items.Count;
            hasSelection = EnchantmentList.Selected < count;
        }

        if (hasSelection)
        {
            Enchantment? enchantment = EnchantmentList.Items.Objects[EnchantmentList.Selected];
            StrategicMap strategicMap = UI.Engine.StrategicMap;
            _ = strategicMap.Players[strategicMap.SeatedPlayer].MagicControl.DispelEnchantment(enchantment);
        }
    }

    // AoWMagic.pas:227
    public void EnchantmentListChange() => SelectEnchantment(EnchantmentList.Selected);

    // AoWMagic.pas:233
    public void BindingListChange() => SelectEnchantment(BindingList.Selected);

    // AoWMagic.pas:239
    public void UpkeepListChange() => SelectEnchantment(UpkeepList.Selected);

    // AoWMagic.pas:245
    public void GlobalDispelBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        bool hasSelection = GlobalEnchantmentList.Selected >= 0;
        if (hasSelection)
        {
            int count = GlobalEnchantmentList.Items.Count;
            hasSelection = GlobalEnchantmentList.Selected < count;
        }

        if (hasSelection)
        {
            // Each row keeps the object that it shows.
            GlobalEnchantment globalEnchantment = GlobalEnchantmentList.Items.Objects[GlobalEnchantmentList.Selected]!;
            StrategicMap strategicMap = UI.Engine.StrategicMap;
            _ = strategicMap.GlobalMagicControl.RemoveEnchantment(strategicMap.SeatedPlayer, enchantment: globalEnchantment);
        }
    }

    // AoWMagic.pas:254
    public void GlobalEnchantmentListChange() => SelectGlobalEnchantment(GlobalEnchantmentList.Selected);

    // AoWMagic.pas:260
    public void GlobalNameListChange() => SelectGlobalEnchantment(GlobalNameList.Selected);

    // AoWMagic.pas:266
    public void GlobalUpkeepListChange() => SelectGlobalEnchantment(GlobalUpkeepList.Selected);

    // AoWMagic.pas:272
    public void PowerSourceListChange() => SelectPowerSource(PowerSourceList.Selected);

    // AoWMagic.pas:278
    public void PowerValueListChange() => SelectPowerSource(PowerValueList.Selected);

    // AoWMagic.pas:284
    public void ResearchBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        UI.SpellBook.ShowResearch();
    }

    // AoWMagic.pas:290
    public void ChangePowerButClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        UI.PowerDialog.Execute();
    }

    // AoWMagic.pas:296
    public void SpellIcnDraw(Image sender, LockedSurface surface)
    {
        if (!SeatedCommand.Available(UI))
        {
            return;
        }

        StrategicMap strategicMap = UI.Engine.StrategicMap;
        PlayerMagicControl magic = strategicMap.Players[strategicMap.SeatedPlayer].MagicControl;
        if (magic.ResearchSpellId is not null)
        {
            Spell? spell = UI.Engine.GamePack.SpellControl.FindSpell(SpellId.FromInt32(SpellIdExtensions.ToOriginal(magic.ResearchSpellId)));
            if (spell is not null)
            {
                if (spell.CastImages.ItemOrNull(UIGraphics.SpellCastIcon) is not null)
                {
                    int x = sender.Window.AbsoluteLeft;
                    int y = sender.Window.AbsoluteTop + sender.WinTop;
                    _ = spell.CastImages.Show(UIGraphics.SpellCastIcon, sender.WinLeft + x, y, frame: 0, lockedSurface: surface);
                }
            }
        }
    }

    // AoWMagic.pas:316
    public void PowerSourceListDoubleClick()
    {
        bool hasSelection = PowerSourceList.Selected >= 0;
        if (hasSelection)
        {
            int count = PowerSourceList.Items.Count;
            hasSelection = PowerSourceList.Selected < count;
        }

        if (hasSelection)
        {
            // Each row keeps the object that it shows.
            PowerSourceList.Items.Objects[PowerSourceList.Selected]!.Select();
        }
    }

    // AoWMagic.pas:323
    public void PowerValueListMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (button == MouseButton.Right)
        {
            if (PowerSourceList.Selected >= 0)
            {
                int count = PowerSourceList.Items.Count;
                if (PowerSourceList.Selected < count)
                {
                    // Each row keeps the object that it shows.
                    PowerSourceList.Items.Objects[PowerSourceList.Selected]!.CenterToLocation();
                }
            }
        }
    }

    // AoWMagic.pas:331
    public void PowerSBChange()
    {
        PowerSourceList.ListOffset = PowerScrollBar.Position;
        PowerValueList.ListOffset = PowerScrollBar.Position;
    }

    // AoWMagic.pas:338
    public void GlobalEnchantmentSBChange()
    {
        GlobalEnchantmentList.ListOffset = GlobalEnchantmentScrollBar.Position;
        GlobalNameList.ListOffset = GlobalEnchantmentScrollBar.Position;
        GlobalUpkeepList.ListOffset = GlobalEnchantmentScrollBar.Position;
    }

    // AoWMagic.pas:346
    public void EnchantmentSBChange()
    {
        EnchantmentList.ListOffset = EnchantmentScrollBar.Position;
        BindingList.ListOffset = EnchantmentScrollBar.Position;
        UpkeepList.ListOffset = EnchantmentScrollBar.Position;
    }

    // AoWMagic.pas:354
    public void EnchantmentSortBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _enchantmentSort = _enchantmentSort == EnchantmentListSort.EnchantmentAscending ? EnchantmentListSort.EnchantmentDescending : EnchantmentListSort.EnchantmentAscending;

        FinishEnchantmentSort();
    }

    // AoWMagic.pas:363
    public void BindingSortBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _enchantmentSort = _enchantmentSort == EnchantmentListSort.BindingAscending ? EnchantmentListSort.BindingDescending : EnchantmentListSort.BindingAscending;

        FinishEnchantmentSort();
    }

    // AoWMagic.pas:372
    public void UpkeepSortBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _enchantmentSort = _enchantmentSort == EnchantmentListSort.UpkeepAscending ? EnchantmentListSort.UpkeepDescending : EnchantmentListSort.UpkeepAscending;

        FinishEnchantmentSort();
    }

    // AoWMagic.pas:381
    public void GlobalEnchantmentSortBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _globalEnchantmentSort = _globalEnchantmentSort == GlobalListSort.EnchantmentAscending ? GlobalListSort.EnchantmentDescending : GlobalListSort.EnchantmentAscending;

        FinishGlobalSort();
    }

    // AoWMagic.pas:390
    public void GlobalNameSortBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _globalEnchantmentSort = _globalEnchantmentSort == GlobalListSort.NameAscending ? GlobalListSort.NameDescending : GlobalListSort.NameAscending;

        FinishGlobalSort();
    }

    // AoWMagic.pas:400
    public void GlobalUpkeepSortBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _globalEnchantmentSort = _globalEnchantmentSort == GlobalListSort.UpkeepAscending ? GlobalListSort.UpkeepDescending : GlobalListSort.UpkeepAscending;

        FinishGlobalSort();
    }

    // AoWMagic.pas:410
    public void PowerSourceSortBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _powerSort = _powerSort == PowerListSort.SourceAscending ? PowerListSort.SourceDescending : PowerListSort.SourceAscending;

        FinishPowerSort();
    }

    // AoWMagic.pas:419
    public void PowerValueSortBtnClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        _powerSort = _powerSort == PowerListSort.ValueAscending ? PowerListSort.ValueDescending : PowerListSort.ValueAscending;

        FinishPowerSort();
    }

    // AoWMagic.pas:428
    public void HeaderTabChange() => UI.General.PlayButtonSound(ButtonSound.Click);

    // AoWMagic.pas:434
    public void DlgResize()
    {
        UI.General.FreeDialog(Window);
        Window.Alignment.AlignWidth = AlignWidth.Left;
        Window.Alignment.AlignHeight = AlignHeight.Top;
        Window.Alignment.LeftOffset = Window.WinLeft;
        Window.Alignment.TopOffset = Window.WinTop;
    }

    // AoWMagic.pas:447
    public void DlgShow() => UI.General.RegisterDialog(Window);

    // AoWMagic.pas:453
    public void DlgHide() => UI.General.UnregisterDialog(Window);

    // AoWMagic.pas:459
    public void HelpClick() => UI.HelpWindow.ShowHelp(506);

    // AoWMagic.pas:470
    public void MinimizeClick()
    {
        UI.General.PlayButtonSound(ButtonSound.Click);
        HideMagic(this);
    }

    // AoWMagic.pas:462
    public void GlobalEnchantmentMouseDown(MouseButton button, ShiftStates shift, int x, int y)
    {
        if (button == MouseButton.Right)
        {
            bool hasSelection = GlobalEnchantmentList.Selected >= 0;
            if (hasSelection)
            {
                int count = GlobalEnchantmentList.Items.Count;
                hasSelection = GlobalEnchantmentList.Selected < count;
            }

            if (hasSelection)
            {
                // Each row keeps the object that it shows.
                GlobalEnchantmentList.Items.Objects[GlobalEnchantmentList.Selected]!.CenterToLocation();
            }
        }
    }

    internal static void RestoreMagic(MagicWindow window, bool isVisible)
    {
        if (isVisible && window.UI.Engine.StrategicMapOrNull is not null && window.UI.Engine.StrategicMap.GlobalMagicControlOrNull is not null)
        {
            RefreshMagicWindow(window);
            RefreshGlobalMagic(window);
        }

        window.Window.Visible = isVisible;
    }

    internal static void HideMagic(MagicWindow window)
    {
        if (window.Window.Visible)
        {
            window.Window.Visible = false;
        }
    }

    // The next opening fills the lists. The other columns of a page hold only texts.
    internal override void ForgetWorld()
    {
        EnchantmentList.Items.Clear();
        GlobalEnchantmentList.Items.Clear();
        PowerSourceList.Items.Clear();
    }

    internal static void RefreshMagicWindow(MagicWindow window)
    {
        StrategicMap strategicMap = window.UI.Engine.StrategicMap;
        if (strategicMap.SeatedPlayer is not null)
        {
            PlayerMagicControl control = strategicMap.Players[strategicMap.SeatedPlayer].MagicControl;
            Enchantment? heldEnchantment = window.HeldEnchantment();
            PowerSource? heldPower = window.HeldPowerSource();
            bool isEnchantmentInView = HeldRow.IsInView(index: window.EnchantmentList.Selected, list: window.EnchantmentList);
            bool isPowerInView = HeldRow.IsInView(index: window.PowerSourceList.Selected, list: window.PowerSourceList);
            window.EnchantmentList.Items.Clear();
            window.BindingList.Items.Clear();
            window.UpkeepList.Items.Clear();
            for (int i = 0, last = control.Enchantments.Count - 1; i <= last; i++)
            {
                string name = control.Enchantments[i].GetName();
                Enchantment? enchantment = control.Enchantments[i];
                _ = window.EnchantmentList.Items.AddObject(name, item: enchantment);
                string binding = control.Enchantments[i].GetBinding();
                _ = window.BindingList.Items.Add(binding);
                Enchantment enchantmentUpkeep = control.Enchantments[i];
                _ = window.UpkeepList.Items.Add(enchantmentUpkeep.Upkeep.ToString(CultureInfo.InvariantCulture));
            }

            window.PowerSourceList.Items.Clear();
            window.PowerValueList.Items.Clear();
            for (int i = 0, last = control.PowerSources.Count - 1; i <= last; i++)
            {
                if (control.PowerSources[i].Power() > 0)
                {
                    string name = control.PowerSources[i].Name();
                    PowerSource? powerSource = control.PowerSources[i];
                    _ = window.PowerSourceList.Items.AddObject(name, item: powerSource);
                    int power = control.PowerSources[i].Power();
                    _ = window.PowerValueList.Items.Add(power.ToString(CultureInfo.InvariantCulture));
                }
            }

            int controlPower = control.GetPower();
            window.PowerLabel.Text = controlPower.ToString(CultureInfo.InvariantCulture);
            int manaIncome = control.GetManaIncome();
            int manaUpkeep = control.GetManaUpkeep();
            int controlManaIncome = control.GetManaIncome();
            int controlManaUpkeep = control.GetManaUpkeep();
            window.NetManaLabel.Text = $"{manaIncome.ToString(CultureInfo.InvariantCulture)}-{manaUpkeep.ToString(CultureInfo.InvariantCulture)}={(controlManaIncome - controlManaUpkeep).ToString(CultureInfo.InvariantCulture)}";
            int netPowerToResearch = control.GetNetPowerToResearch();
            window.ResearchPointsLabel.Text = netPowerToResearch.ToString(CultureInfo.InvariantCulture);
            if (control.ResearchSpellId is not null)
            {
                Spell? spell = window.UI.Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(control.ResearchSpellId))];
                window.SpellNameLabel.Text = spell.SpellName;
                string magicSphere = window.UI.Engine.TranslateResourceString(GameTables.MagicSphereTexts[(int)spell.MagicSphere]);
                string level = window.UI.Engine.TranslateResourceString(GameText.LevelText);
                window.SpellClassLabel.Text = $"{magicSphere}, {level} {spell.SpellLevel.ToString(CultureInfo.InvariantCulture)}";
                string castingCost = window.UI.Engine.TranslateResourceString(GameText.CastingCostText);
                string mana = window.UI.Engine.TranslateResourceString(GameText.ManaText);
                window.SpellCostLabel.Text = $"{castingCost}: {spell.CastingManaWithOriginalSlip.ToString(CultureInfo.InvariantCulture)} {mana}";
                StrategicMap engineStrategicMap = window.UI.Engine.StrategicMap;
                int turns = engineStrategicMap.Players[engineStrategicMap.SeatedPlayer].MagicControl.GetResearchTurnsLeft();
                if (turns < PlayerMagicControl.UnavailableResearchTurns)
                {
                    string turnsLeftText = DurationText.FormatTurnsLeftString(window.UI.Engine, turns: turns);
                    window.ResearchTurnsLeftLabel.Text = turnsLeftText;
                }
                else
                {
                    string turnsLeftText = AbilityRules.Format(window.UI.Engine.TranslateResourceString(GameText.TurnsFormat), arguments: [Cp1252.Byte('?')]);
                    window.ResearchTurnsLeftLabel.Text = turnsLeftText;
                }

                window.SpellPanel.Visible = true;
            }
            else
            {
                window.SpellPanel.Visible = false;
            }

            window.SortEnchantments();
            window.KeepEnchantment(heldEnchantment, isRebuilt: true, scrollsIntoView: isEnchantmentInView);
            window.KeepPowerSource(heldPower, scrollsIntoView: isPowerInView);
        }

        window.Window.IsDrawn = false;
    }

    internal static void RefreshGlobalMagic(MagicWindow window)
    {
        GlobalMagicControl? control = window.UI.Engine.StrategicMap.GlobalMagicControl;
        GlobalEnchantment? held = window.HeldGlobalEnchantment();
        bool isInView = HeldRow.IsInView(index: window.GlobalEnchantmentList.Selected, list: window.GlobalEnchantmentList);
        window.GlobalEnchantmentList.Items.Clear();
        window.GlobalNameList.Items.Clear();
        window.GlobalUpkeepList.Items.Clear();
        for (int i = 0, last = control.Enchantments.Count - 1; i <= last; i++)
        {
            if (control.Enchantments[i].VisibleForPlayer(window.UI.Engine.StrategicMap.SeatedPlayer))
            {
                string name = control.Enchantments[i].GetName();
                GlobalEnchantment? enchantment = control.Enchantments[i];
                _ = window.GlobalEnchantmentList.Items.AddObject(name, item: enchantment);
                GlobalEnchantment enchantmentPlayerIndex = control.Enchantments[i];
                Player? player = window.UI.Engine.StrategicMap.Players[enchantmentPlayerIndex.PlayerIndex];
                // Every player above the independents has a leader, and a leader that fell stays with his player.
                _ = window.GlobalNameList.Items.Add(player.Leader!.HeroName);
                int upkeep = control.Enchantments[i].Upkeep;
                _ = window.GlobalUpkeepList.Items.Add(upkeep.ToString(CultureInfo.InvariantCulture));
            }
        }

        window.SortGlobalEnchantments();
        window.KeepGlobalEnchantment(held, isRebuilt: true, scrollsIntoView: isInView);
        window.Window.IsDrawn = false;
    }

    internal static void ShowMagicEvent(MagicWindow window, PlayerMagicEventLog eventLog, ExecuteDoneEvent? done)
    {
        TaskBar.ShowMagicWindow(window);
        done?.Invoke(eventLog);
    }
}
