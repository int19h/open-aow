using Aow.Game.Audio;
using Aow.Game.Host;
using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.Units;

namespace Aow.Game.UI.Dialogs;

public sealed partial class UnitWindow
{
    // The hero whose items the player can move now. A dead hero has no player, and nobody moves his items.
    private Hero? ItemMover() => UI.General.SelectedUnit is Hero { Player: not null } hero && !UI.Engine.StrategicMap.Players[hero.Player].IsBusy ? hero : null;

    // AoWUnitWindow.pas:773. The cursor belongs to the rewritten main form.
    public void Gnd1Change(CheckBox check)
    {
        if (!check.Checked || ItemMover() is not { } hero)
        {
            return;
        }

        if (_heldItem is { } held)
        {
            if (check.Tag != held.ItemId)
            {
                _ = AudioPlayback.PlaySample("SFX\\Events\\NewEvent.Wav");
                _ = check.Tag != -1
                    ? hero.SwapItem(held.ItemId, check.Tag)
                    : hero.PlaceItem(position: check == HeadSlotCheckBox ? HeroItemPosition.HeadSlot :
                    check == TorsoSlotCheckBox ? HeroItemPosition.TorsoSlot :
                    check == AttackSlotCheckBox ? HeroItemPosition.AttackSlot :
                    check == DefendSlotCheckBox ? HeroItemPosition.DefenseSlot :
                    check == RightRingCheckBox ? HeroItemPosition.RightRingSlot :
                    check == LeftRingCheckBox ? HeroItemPosition.LeftRingSlot :
                    check == Backpack1CheckBox ? HeroItemPosition.InventorySlot1 :
                    check == Backpack2CheckBox ? HeroItemPosition.InventorySlot2 :
                    check == Backpack3CheckBox ? HeroItemPosition.InventorySlot3 :
                    check == Backpack4CheckBox ? HeroItemPosition.InventorySlot4 :
                    check == Backpack5CheckBox ? HeroItemPosition.InventorySlot5 :
                    check == Backpack6CheckBox ? HeroItemPosition.InventorySlot6 :
                    check == Backpack7CheckBox ? HeroItemPosition.InventorySlot7 :
                    check == Backpack8CheckBox ? HeroItemPosition.InventorySlot8 : HeroItemPosition.Ground, itemId: held.ItemId);
                check.Checked = false;
            }

            EmptyHand();
        }
        else if (check.Tag != -1 && (hero.Inventory.Items.FindItem(check.Tag) ?? hero.HeroItems.Items.FindItem(check.Tag) ?? hero.GetItemsOnGround()?.FindItem(check.Tag)) is { } item)
        {
            _heldItem = item;
            _highlight = LowestHighlightIntensity;
            _highlightStep = HighlightChangePerUpdate;
            _cursorImage = item.GetImage();
            _itemType = item.ItemType;
            ItemUseButton.Visible = _itemType == ItemType.Scroll;
            _blinkDelay = 2;
            _itemVisible = true;
            GameHost.MainForm.FCursorImage = _cursorImage;
        }
        else
        {
            check.Checked = false;
        }
    }

    // The item in the hand stays where it lies.
    private void EmptyHand()
    {
        HeldSlot?.Checked = false;
        _heldItem = null;
        MainWindow.Cursor = 0;
        _itemType = ItemType.Use;
        ItemUseButton.Visible = false;
        _itemVisible = false;
        if (_cursorImage is not null)
        {
            _cursorImage = null;
            GameHost.MainForm.FCursorImage = null;
        }
    }
}
