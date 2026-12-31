// Translated from AoWItemsFoundDlg.pas.
using System.Diagnostics.CodeAnalysis;
using Aow.Game.Draw;

using Aow.Game.Events;

using Aow.Game.Magic.Abilities;

using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;

using Aow.Rtl;

namespace Aow.Game.UI.Dialogs;

// item offset, completion event, item event
public sealed partial class ItemsFoundDialog(UIContext ui) : UIModule(ui)
{
    // InitializeComponent sets every layout member before the module runs.
    public Window Window { get; private set; } = null!;
    public Label TitleLabel { get; private set; } = null!;
    public Panel PickupPanel { get; private set; } = null!;
    public Panel OKPanel { get; private set; } = null!;
    public Memo MessageMemo { get; private set; } = null!;
    public Button LeftButton { get; private set; } = null!;
    public Button RightButton { get; private set; } = null!;

    /// <summary>The item slots the dialog shows. The arrows move when the find holds more.</summary>
    private const int VisibleItemCount = 5;

    private int _itemOffset;
    private ExecuteDoneEvent? _done;

    // The log that the open window shows. ShowItemsFound sets it and the hide clears it.
    [AllowNull]
    private ItemExplorationSiteEventLog Event { get; set; }

    private ItemExplorationSiteEventLog? EventOrNull => Event;

    // AoWItemsFoundDlg.pas:80
    public Hero? FindHero()
    {
        if (EventOrNull is not null)
        {
            StrategicMap strategicMap = UI.Engine.StrategicMap;
            ArmyHexSprite? army = strategicMap.MapContainer.GetFieldMapCoordinate(Event.Location).FindArmyHexSprite();
            if (army is not null && army.Army.Player == strategicMap.SeatedPlayer)
            {
                return army.Army.Hero(TroopSelection.All(army.Army), types: RosterTables.AllHeroTypes);
            }
        }

        return null;
    }

    // AoWItemsFoundDlg.pas:66
    public void Finish()
    {
        Window.Visible = false;
        ExecuteDoneEvent? done = _done;
        ItemExplorationSiteEventLog? eventValue = EventOrNull;
        _done = null;
        Event = null;
        // The Show method sets the callback and the log together.
        done?.Invoke(eventValue!);
    }

    // AoWItemsFoundDlg.pas:62
    public void Reset()
    {
        _itemOffset = 0;
        PickupPanel.Visible = false;
        OKPanel.Visible = false;
    }

    // AoWItemsFoundDlg.pas:63
    public void DlgHide() => Finish();

    // AoWItemsFoundDlg.pas:92
    public void CloseBtn2Click() => Window.Visible = false;

    // AoWItemsFoundDlg.pas:95
    public void Gnd3Draw(CheckBox sender, LockedSurface lockedSurface, int slot)
    {
        ItemExplorationSiteEventLog? eventValue = EventOrNull;
        if (eventValue is not null)
        {
            if (slot + _itemOffset < eventValue.ItemIds.Count)
            {
                int itemId = Event.ItemIds[slot + _itemOffset];
                Item? item = UI.Engine.StrategicMap.ItemControl.FindItem(itemId);
                item?.Show(Window.WinLeft + sender.WinLeft, Window.WinTop + sender.WinTop, surface: lockedSurface);
            }
        }
    }

    // AoWItemsFoundDlg.pas:110
    public void PickupBtnClick()
    {
        Hero? hero = FindHero();
        if (hero is not null)
        {
            UI.General.SelectedUnit = hero;
            UI.UnitWindow.ShowUnit();
            UI.UnitWindow.SelectTab(UnitWindow.UnitTab.Items);
            if (UI.Engine.StrategicMap.GameType == GameType.Tutorial)
            {
                TutorialMessageEventLog eventValue = new(null, holder: UI.Engine)
                {
                    HelpFileName = UI.Engine.TranslateResourceString(GameText.TutorialText),
                };
                if (UI.Engine.StrategicMap.TextControl.FindId(55) is not null)
                {
                    // The test above found the text.
                    TextControlItem id = UI.Engine.StrategicMap.TextControl.FindId(55)!;
                    eventValue.Message.Assign(id.Text);
                    UI.Engine.StrategicMap.TriggerExecuteEventLog(eventValue, isImmediate: true, done: null);
                }
            }
        }

        Window.Visible = false;
    }

    // AoWItemsFoundDlg.pas:136
    public void Gnd3MouseDown(CheckBox sender, MouseButton button, ShiftStates shift, int x, int y, int slot)
    {
        CheckBox box = sender;
        if (button == MouseButton.Right)
        {
            box.PopupMenu = null;
            if (_itemOffset + slot < Event.ItemIds.Count)
            {
                int itemId = Event.ItemIds[_itemOffset + slot];
                Item? item = UI.Engine.StrategicMap.ItemControl.FindItem(itemId);
                if (item is not null)
                {
                    box.PopupMenu = UI.ItemBanner.BannerMenu;
                    UI.ItemBanner.ItemId = item.ItemId;
                }
            }
        }
    }

    // AoWItemsFoundDlg.pas:155
    public void LeftBtnClick()
    {
        if (_itemOffset > 0)
        {
            _itemOffset -= 1;
            Window.IsDrawn = false;
        }
    }

    // AoWItemsFoundDlg.pas:164
    public void RightBtnClick()
    {
        if (_itemOffset + VisibleItemCount < Event.ItemIds.Count)
        {
            _itemOffset += 1;
            Window.IsDrawn = false;
        }
    }

    // AoWItemsFoundDlg.pas:173
    public void DlgKeyDown(in VirtualKey key, ShiftStates shift)
    {
        if (key == VirtualKey.Escape)
        {
            Window.Visible = false;
        }
    }

    internal static void ShowItemsFound(ItemsFoundDialog dialog, ItemExplorationSiteEventLog eventValue, ExecuteDoneEvent? done)
    {
        EventWindows.CloseForNextLog(dialog.Window, holdsLog: () => dialog.EventOrNull is not null, finish: dialog.Finish);
        dialog.Reset();
        dialog._done = done;
        dialog.Event = eventValue;
        ItemExplorationSiteEventLog log = dialog.Event;
        dialog.TitleLabel.Text = log.Title;
        string text = log.Messages.Text;
        dialog.MessageMemo.Items.Text = text;
        dialog.LeftButton.Visible = log.ItemIds.Count > VisibleItemCount;
        dialog.RightButton.Visible = log.ItemIds.Count > VisibleItemCount;
        if (dialog.FindHero() is null)
        {
            dialog.OKPanel.Visible = true;
        }
        else
        {
            dialog.PickupPanel.Visible = true;
        }

        dialog.UI.Engine.StrategicMap.TutorialControl.ShowMessage(54, immediate: true, onceOnly: true);
        dialog.Window.IsDrawn = false;
        dialog.Window.Visible = true;
    }
}
