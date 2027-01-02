using System.Reflection;
using Aow.Engine.Collections;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Platform;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>Issue 778. The window of a unit, a hero and a leader on an image lower than 480 rows.</summary>
public sealed class SmallUnitWindowTests
{
    private const int FirstItemId = 900_001;
    private const int ItemCount = 13;
    private const int FullWidth = 420;
    private const int FullHeight = 417;
    private const int SmallWidth = 680;
    private static readonly string[] s_smallOnly = ["/DetailsPanel", "/Gnd6", "/Gnd7", "/Gnd8", "/Gnd9"];

    [InstalledFact]
    public void EveryTabFitsForAUnitAHeroAndALeader()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, display) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            (Troop unit, Hero hero, Hero leader) = Subjects(map);
            _ = PutItemsOnTheGround(map, hero: hero, count: ItemCount);
            UnitWindow dialog = form.UI.UnitWindow;
            HashSet<string> fullFaults = [];
            (Troop Troop, string Name, bool HasItems)[] subjects = [(unit, "unit", false), (hero, "hero", true), (leader, "leader", true)];
            foreach ((Troop troop, string name, bool hasItems) in subjects)
            {
                WindowLayoutCheck.Resize(form, 640, 480);
                form.UI.General.SelectedUnit = troop;
                dialog.ShowUnit();
                CheckTabs(form, name: name, expectedTabs: UnitTabs(form, hasItems: hasItems, withDetails: false), fullFaults: fullFaults);
                string[] full = SortedLayout(dialog);
                Assert.Equal((FullWidth, FullHeight), (dialog.MainWindow.WinWidth, dialog.MainWindow.WinHeight));
                foreach ((int width, int height) in WindowLayoutCheck.SmallImages)
                {
                    WindowLayoutCheck.Resize(form, width, height);
                    dialog.ShowUnit();
                    CheckTabs(form, name: name, expectedTabs: UnitTabs(form, hasItems: hasItems, withDetails: true), fullFaults: fullFaults);
                    Assert.Equal((Math.Min(SmallWidth, val2: width), height), (dialog.MainWindow.WinWidth, dialog.MainWindow.WinHeight));
                }

                WindowLayoutCheck.Resize(form, 640, 480);
                dialog.ShowUnit();
                CheckTabs(form, name: name, expectedTabs: UnitTabs(form, hasItems: hasItems, withDetails: false), fullFaults: fullFaults);
                WindowLayoutCheck.AssertSameLayout(full, actual: SortedLayout(dialog));
                Assert.Equal(5, GroundSlots(dialog).Count(static slot => slot.Visible));
                dialog.MainWindow.Visible = false;
            }
        });

    [InstalledFact]
    public void TheOpenTabStaysOpenWhenTheImageOrTheUnitChanges()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, display) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            (Troop unit, Hero hero, _) = Subjects(map);
            _ = PutItemsOnTheGround(map, hero: hero, count: ItemCount);
            UnitWindow dialog = OpenItems(form, hero: hero);
            AssertOpen(form, page: dialog.InventoryPanel, tab: Resource(form, text: "Items"));
            // A window that was never on a small image has only the parts of the original.
            Assert.Equal((5, 3), (GroundSlots(dialog).Length, dialog.UnitTabs.Panels.Count));
            // ShowUnit comes before the window follows the new image.
            WindowLayoutCheck.Resize(form, 734, 372);
            _ = OpenItems(form, hero: hero);
            AssertOpen(form, page: dialog.InventoryPanel, tab: Resource(form, text: "Items"));
            Assert.Equal((9, 4), (GroundSlots(dialog).Count(static slot => slot.Visible && slot.Tag != -1), dialog.UnitTabs.Panels.Count));
            Resize(form, 640, 480);
            AssertOpen(form, page: dialog.InventoryPanel, tab: Resource(form, text: "Items"));
            Assert.Equal(5, GroundSlots(dialog).Count(static slot => slot.Visible && slot.Tag != -1));
            Resize(form, 734, 372);
            AssertOpen(form, page: dialog.InventoryPanel, tab: Resource(form, text: "Items"));
            // The game opens the items itself after an exchange.
            dialog.SelectTab(UnitWindow.UnitTab.Abilities);
            dialog.ShowUnit();
            dialog.SelectTab(UnitWindow.UnitTab.Items);
            AssertOpen(form, page: dialog.InventoryPanel, tab: Resource(form, text: "Items"));
            // A unit has no items.
            form.UI.General.SelectedUnit = unit;
            dialog.ShowUnit();
            Assert.Equal(Resource(form, text: "Abilities"), dialog.UnitTabs.Items[dialog.UnitTabs.Selected]);

            dialog.SelectTab(UnitWindow.UnitTab.Details);
            AssertOpen(form, page: (Panel)dialog.InfoTextPanel.OwnerComponent!, tab: PortMessage.Translate(PortText.Description));
            form.UI.General.SelectedUnit = hero;
            dialog.ShowUnit();
            AssertOpen(form, page: (Panel)dialog.InfoLeaderPanel.OwnerComponent!, tab: PortMessage.Translate(PortText.Spheres));
            Resize(form, 640, 480);
            AssertOpen(form, page: (Panel)dialog.InfoLeaderPanel.OwnerComponent!, tab: Resource(form, text: "Info"));
            Assert.True(dialog.InfoLeaderPanel.Visible);
        });

    [InstalledFact]
    public void AnItemMovesBetweenTheBodyTheBackpackAndTheGround()
        => WindowLayoutCheck.Boot(734, 372, loadSave: true, body: static (form, display) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            (_, Hero hero, _) = Subjects(map);
            Item[] items = PutItemsOnTheGround(map, hero: hero, count: ItemCount);
            UnitWindow dialog = OpenItems(form, hero: hero);
            CheckBox[] ground = GroundSlots(dialog);
            Assert.Equal(9, ground.Count(static slot => slot.Visible));
            Assert.Equal(items[..9].Select(static item => item.ItemId), ground.Select(static slot => slot.Tag));
            Assert.Equal((false, true), (dialog.GroundPreviousButton.Visible, dialog.GroundNextButton.Visible));

            // One tap moves a column. The end keeps a free slot.
            SmallWindowTests.Tap(form, control: dialog.GroundNextButton);
            Assert.Equal(items[3].ItemId, ground[0].Tag);
            Assert.True(dialog.GroundPreviousButton.Visible);
            SmallWindowTests.Tap(form, control: dialog.GroundNextButton);
            Assert.Equal((items[6].ItemId, -1), (ground[0].Tag, ground[8].Tag));
            Assert.False(dialog.GroundNextButton.Visible);

            // Slot 7 is one that only a small image has. The first item is a helmet, and so is every sixth one.
            Item helmet = items[12];
            Assert.Equal((ItemType.Head, helmet.ItemId), (helmet.ItemType, ground[6].Tag));
            Move(form, from: ground[6], to: dialog.HeadSlotCheckBox);
            Assert.Same(hero.HeroItems, helmet.Owner);
            Move(form, from: dialog.HeadSlotCheckBox, to: dialog.Backpack8CheckBox);
            Assert.Same(hero.Inventory, helmet.Owner);
            Assert.Equal(helmet.ItemId, dialog.Backpack8CheckBox.Tag);
            Move(form, from: dialog.Backpack8CheckBox, to: dialog.Backpack3CheckBox);
            Assert.Equal((helmet.ItemId, -1), (dialog.Backpack3CheckBox.Tag, dialog.Backpack8CheckBox.Tag));
            Assert.Equal(items[0].ItemId, ground[0].Tag);
            SmallWindowTests.Tap(form, control: dialog.GroundNextButton);
            SmallWindowTests.Tap(form, control: dialog.GroundNextButton);
            CheckBox free = ground.First(static slot => slot.Tag == -1);
            Move(form, from: dialog.Backpack3CheckBox, to: free);
            Assert.Equal(ItemCount, hero.GetItemsOnGround()!.Count);
            Assert.Equal(-1, dialog.Backpack3CheckBox.Tag);
        });

    /// <summary>Issue 788. Three rows of slots do not fit on the lowest image, so every block has two there.</summary>
    [InstalledFact]
    public void TheLowestImageHasTwoRowsOfSlots()
        => WindowLayoutCheck.Boot(640, 320, loadSave: true, body: static (form, display) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            (_, Hero hero, _) = Subjects(map);
            Item[] items = PutItemsOnTheGround(map, hero: hero, count: ItemCount);
            UnitWindow dialog = OpenItems(form, hero: hero);
            CheckBox[] ground = [.. GroundSlots(dialog).Where(static slot => slot.Visible)];
            Assert.Equal(items[..6].Select(static item => item.ItemId), ground.Select(static slot => slot.Tag));
            SmallWindowTests.Tap(form, control: dialog.GroundNextButton);
            Assert.Equal(items[2].ItemId, ground[0].Tag);
            CheckBox[] slots = [.. dialog.InventoryPanel.Children.OfType<CheckBox>().Where(static slot => slot.Visible)];
            Assert.All(slots, slot => Assert.InRange(slot.WinTop + slot.WinHeight, low: 1, high: dialog.InventoryPanel.WinHeight));

            // The first item is a helmet, and so is every sixth one.
            Move(form, from: ground[4], to: dialog.HeadSlotCheckBox);
            Move(form, from: dialog.HeadSlotCheckBox, to: dialog.Backpack8CheckBox);
            Assert.Equal(items[6].ItemId, dialog.Backpack8CheckBox.Tag);

            // Another image shows three rows again.
            Resize(form, 734, 372);
            Assert.Equal(9, GroundSlots(dialog).Count(static slot => slot.Visible));
        });

    [InstalledFact]
    public void AnItemInTheHandStaysThereWhenTheImageChanges()
        => WindowLayoutCheck.Boot(734, 372, loadSave: true, body: static (form, display) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            (_, Hero hero, _) = Subjects(map);
            Item[] items = PutItemsOnTheGround(map, hero: hero, count: ItemCount);
            UnitWindow dialog = OpenItems(form, hero: hero);
            CheckBox[] ground = GroundSlots(dialog);
            SmallWindowTests.Tap(form, control: ground[7]);
            Assert.Equal(items[7].ItemId, Held(dialog)!.Tag);

            // A full image has five slots, and the item takes one of them.
            Resize(form, 640, 480);
            CheckBox held = Held(dialog)!;
            Assert.Equal(items[7].ItemId, held.Tag);
            Assert.Contains(held, collection: ground[..5]);
            Assert.True(held.Checked);
            Assert.Equal([held], ground.Where(static slot => slot.Checked));
            Resize(form, 720, 360);
            held = Held(dialog)!;
            Assert.Equal((items[7].ItemId, true), (held.Tag, held.Checked));
            SmallWindowTests.Tap(form, control: dialog.Backpack5CheckBox);
            WaitForTheMove(form);
            Assert.Equal((null, items[7].ItemId), (Held(dialog), dialog.Backpack5CheckBox.Tag));

            // An item from the backpack stays in its slot.
            SmallWindowTests.Tap(form, control: dialog.Backpack5CheckBox);
            Resize(form, 640, 480);
            Assert.Equal((dialog.Backpack5CheckBox, true), (Held(dialog), dialog.Backpack5CheckBox.Checked));
        });

    // Issue 782, on a full image with one item in each step of an arrow and on a small one with a column.
    [InstalledFact]
    public void AnItemInTheHandStaysThereWhenTheGroundScrolls()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, display) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            (Troop unit, Hero hero, _) = Subjects(map);
            Item[] items = PutItemsOnTheGround(map, hero: hero, count: ItemCount);
            int next = 0;
            foreach ((int width, int height) in new[] { (640, 480), (734, 372) })
            {
                WindowLayoutCheck.Resize(form, width, height);
                foreach (bool isFinger in new[] { false, true })
                {
                    UnitWindow dialog = OpenItems(form, hero: hero);
                    CheckBox[] ground = GroundSlots(dialog);
                    Item held = items[next++];
                    Press(ground[0]);
                    Assert.Equal((held, ground[0], true), (Hand(dialog), Held(dialog), ground[0].Checked));
                    Assert.NotNull(form.FCursorImage);

                    // The slot has another item now, and no slot looks chosen.
                    Press(dialog.GroundNextButton);
                    Assert.NotEqual(held.ItemId, ground[0].Tag);
                    Assert.Equal((held, null), (Hand(dialog), Held(dialog)));
                    Assert.DoesNotContain(ground, filter: static slot => slot.Checked);

                    // The ground scrolls back to the item, and a second press puts it down.
                    Press(dialog.GroundPreviousButton);
                    Assert.Equal((ground[0], true), (Held(dialog), ground[0].Checked));
                    Press(ground[0]);
                    Assert.Equal((null, false), (Hand(dialog), ground[0].Checked));
                    Assert.Null(form.FCursorImage);

                    // The press after the scrolling moves the item in the hand.
                    Press(ground[0]);
                    Press(dialog.GroundNextButton);
                    CheckBox free = dialog.Backpack1CheckBox.Tag == -1 ? dialog.Backpack1CheckBox : dialog.Backpack2CheckBox;
                    CheckBox backpack = new[] { free, dialog.Backpack3CheckBox, dialog.Backpack4CheckBox }.First(static slot => slot.Tag == -1);
                    int groundCount = hero.GetItemsOnGround()!.Count;
                    Press(backpack);
                    Assert.Null(Hand(dialog));
                    WaitForTheMove(form);
                    Assert.Same(hero.Inventory, held.Owner);
                    Assert.Equal(groundCount - 1, hero.GetItemsOnGround()!.Count);

                    // The right button puts back an item that is out of sight.
                    Press(ground[0]);
                    Press(dialog.GroundNextButton);
                    form.MouseDown(MouseButton.Right, shift: default, x: dialog.InventoryPanel.AbsoluteLeft + 2, y: dialog.InventoryPanel.AbsoluteTop + 2);
                    form.MouseUp(MouseButton.Right, shift: default, x: dialog.InventoryPanel.AbsoluteLeft + 2, y: dialog.InventoryPanel.AbsoluteTop + 2);
                    Assert.Null(Hand(dialog));

                    // Another unit in the window has an empty hand.
                    Press(ground[0]);
                    Assert.NotNull(form.FCursorImage);
                    form.UI.General.SelectedUnit = unit;
                    dialog.ShowUnit();
                    Assert.Null(Hand(dialog));
                    Assert.Null(form.FCursorImage);
                    dialog.MainWindow.Visible = false;

                    void Press(UIComponent control)
                    {
                        if (isFinger)
                        {
                            WindowTouchAreaTests.PressWithFinger(form, host: display, control.AbsoluteLeft + (control.WinWidth / 2), control.AbsoluteTop + (control.WinHeight / 2));
                        }
                        else
                        {
                            SmallWindowTests.Tap(form, control: control);
                        }
                    }
                }
            }
        });

    [InstalledFact]
    public void TheArrowsOfTheGroundBelongToTheHeroInTheWindow()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, display) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            (_, Hero hero, Hero leader) = Subjects(map);
            _ = PutItemsOnTheGround(map, hero: hero, count: ItemCount);
            MapCoordinate origin = hero.Location;
            ArmyHexSprite sprite = map.MapContainer.GetField(origin.X, origin.Y, origin.MapLevel).FindArmyHexSprite()!;
            foreach ((int width, int height) in new[] { (640, 480), (734, 372) })
            {
                WindowLayoutCheck.Resize(form, width, height);
                UnitWindow dialog = OpenItems(form, hero: hero);
                SmallWindowTests.Tap(form, control: dialog.GroundNextButton);
                Assert.True(dialog.GroundPreviousButton.Visible && dialog.GroundNextButton.Visible);
                PlaceBeside(map, sprite, origin);
                Assert.Null(leader.GetItemsOnGround());
                _ = OpenItems(form, hero: leader);
                Assert.False(dialog.GroundPreviousButton.Visible || dialog.GroundNextButton.Visible);
                Assert.All(GroundSlots(dialog), action: static slot => Assert.Equal(-1, slot.Tag));
                Assert.Equal([PortText.PreviousGroundItems], dialog.GroundPreviousButton.ToolTipText);
                Assert.Equal([PortText.NextGroundItems], dialog.GroundNextButton.ToolTipText);
                dialog.MainWindow.Visible = false;
                Assert.True(map.PlaceHex(sprite, origin.X, origin.Y, mapLevel: origin.MapLevel));
            }
        });

    // Issue 789. Only a completed tap takes, moves or puts down an item.
    [InstalledFact]
    public void AFingerThatDragsOverTheGroundLeavesTheHandAlone()
        => WindowLayoutCheck.Boot(1_212, 480, loadSave: true, body: static (form, display) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            (_, Hero hero, _) = Subjects(map);
            Item[] items = PutItemsOnTheGround(map, hero: hero, count: ItemCount);
            UnitWindow dialog = OpenItems(form, hero: hero);
            CheckBox[] ground = GroundSlots(dialog);
            TouchInput touch = new(form);
            SwipeOver(ground[0]);
            Assert.Null(Hand(dialog));
            touch.Tap(ground[0]);
            Assert.Equal((items[0], ground[0]), (Hand(dialog), Held(dialog)));

            CheckBox free = new[] { dialog.Backpack1CheckBox, dialog.Backpack2CheckBox, dialog.Backpack3CheckBox }.First(static slot => slot.Tag == -1);
            foreach (CheckBox slot in new[] { ground[0], ground[1], free })
            {
                SwipeOver(slot);
                WaitForTheMove(form);
                Assert.Equal((items[0], ground[0], true), (Hand(dialog), Held(dialog), ground[0].Checked));
                Assert.Equal(ItemCount, hero.GetItemsOnGround()!.Count);
            }

            touch.Tap(dialog.GroundNextButton);
            Assert.Equal((items[0], null), (Hand(dialog), Held(dialog)));
            touch.Tap(free);
            WaitForTheMove(form);
            Assert.Equal((null, hero.Inventory), (Hand(dialog), items[0].Owner));

            // A long press puts the item back.
            touch.Tap(ground[0]);
            Assert.NotNull(Hand(dialog));
            touch.Hold(dialog.InventoryPanel.AbsoluteLeft + 2, dialog.InventoryPanel.AbsoluteTop + 2);
            Assert.Null(Hand(dialog));

            void SwipeOver(CheckBox slot) => touch.Swipe(slot.AbsoluteLeft + (slot.WinWidth / 2), slot.AbsoluteTop + (slot.WinHeight / 2));
        });

    /// <summary>Issue 785. Each way in which the hero in the window loses the item that the player holds.</summary>
    [InstalledFact]
    public void TheHandHoldsOnlyAnItemThatTheHeroReaches()
        => WindowLayoutCheck.Boot(640, 480, loadSave: true, body: static (form, display) =>
        {
            StrategicMap map = SmallWindowTests.Map(form);
            (_, Hero hero, _) = Subjects(map);
            Hero other = Enumerable.Range(0, count: map.HeroControl.Count).Select(index => map.HeroControl[index]).First(listed => listed is not Leader && listed != hero);
            Item[] items = PutItemsOnTheGround(map, hero: hero, count: ItemCount);
            UnitWindow dialog = form.UI.UnitWindow;
            General general = form.UI.General;
            CheckBox[] ground = [.. GroundSlots(dialog)];
            MapCoordinate origin = hero.Location;
            ArmyHexSprite sprite = map.MapContainer.GetField(origin.X, origin.Y, origin.MapLevel).FindArmyHexSprite()!;
            ItemList bag = hero.GetItemsOnGround()!;

            // The game hides the windows for a battle. The item is still there, so it stays in the hand.
            Item held = TakeFirst();
            general.HideWindows();
            general.ShowWindows();
            TitleSceneSizeTests.Step(form);
            Assert.Equal((held, ground[0], true), (Hand(dialog), Held(dialog), ground[0].Checked));

            // The hero walks to another field while the windows are hidden, as the winner of a battle does.
            general.HideWindows();
            PlaceBeside(map, sprite, origin);
            general.ShowWindows();
            AssertEmptyHand();
            Assert.Same(held, bag.FindItem(held.ItemId));
            Assert.All(ground, action: static slot => Assert.Equal(-1, slot.Tag));
            SmallWindowTests.Tap(form, control: dialog.Backpack1CheckBox);
            WaitForTheMove(form);
            Assert.Null(hero.Inventory.Items.ItemOrNull(0));
            Assert.True(map.PlaceHex(sprite, origin.X, origin.Y, mapLevel: origin.MapLevel));

            // He walks away while the window is open.
            _ = TakeFirst();
            PlaceBeside(map, sprite, origin);
            TitleSceneSizeTests.Step(form);
            AssertEmptyHand();
            Assert.True(map.PlaceHex(sprite, origin.X, origin.Y, mapLevel: origin.MapLevel));

            // Another hero takes the item, with the window closed and with the window open.
            foreach (bool isOpen in new[] { false, true })
            {
                held = TakeFirst();
                dialog.MainWindow.Visible = isOpen;
                held.SetArrayOwner(other.Inventory, index: other.Inventory.Items.Count);
                dialog.MainWindow.Visible = true;
                TitleSceneSizeTests.Step(form);
                AssertEmptyHand();
                Assert.Same(other.Inventory, held.Owner);
            }

            // The item of a slot is gone, and the item in the hand does not change places with it over the distance.
            Item own = TakeFirst();
            SmallWindowTests.Tap(form, control: dialog.Backpack2CheckBox);
            WaitForTheMove(form);
            Assert.Equal((hero.Inventory, own.ItemId), (own.Owner, dialog.Backpack2CheckBox.Tag));
            SmallWindowTests.Tap(form, control: dialog.Backpack2CheckBox);
            Item taken = bag.ItemOrNull(0)!;
            Assert.Equal(taken.ItemId, ground[0].Tag);
            taken.SetArrayOwner(other.Inventory, index: other.Inventory.Items.Count);
            SmallWindowTests.Tap(form, control: ground[0]);
            WaitForTheMove(form);
            Assert.Equal((hero.Inventory, other.Inventory), (own.Owner, taken.Owner));
            Assert.Equal((own, dialog.Backpack2CheckBox), (Hand(dialog), Held(dialog)));
            Assert.Equal(bag.ItemOrNull(0)!.ItemId, ground[0].Tag);
            AssertEveryItemOnce();

            // A scroll is gone after its use.
            Item scroll = TakeFirst(static item =>
            {
                item.ItemType = ItemType.Scroll;
                MemberNames.Field(typeof(Item), name: "_spellId")!.SetValue(item, value: SpellId.Bless);
            });
            Assert.True(dialog.ItemUseButton.Visible);
            dialog.UseItemClick();
            WaitForTheMove(form);
            Assert.True(scroll.IsDisposed);
            AssertEmptyHand();
            items = [.. items.Where(item => item != scroll)];
            AssertEveryItemOnce();

            // The hero dies, and his items lie on his field.
            held = own;
            _ = OpenItems(form, hero: hero);
            SmallWindowTests.Tap(form, control: dialog.Backpack2CheckBox);
            Assert.Same(held, Hand(dialog));
            general.HideWindows();
            hero.Killed();
            general.ShowWindows();
            AssertEmptyHand();
            Assert.Same(held, bag.FindItem(held.ItemId));
            AssertEveryItemOnce();

            Item TakeFirst(Action<Item>? prepare = null)
            {
                Item first = hero.GetItemsOnGround()!.ItemOrNull(0)!;
                prepare?.Invoke(first);
                _ = OpenItems(form, hero: hero);
                SmallWindowTests.Tap(form, control: ground[0]);
                Assert.Equal((first, ground[0]), (Hand(dialog), Held(dialog)));
                Assert.NotNull(form.FCursorImage);
                return first;
            }

            void AssertEmptyHand()
            {
                Assert.Equal((null, null, false), (Hand(dialog), form.FCursorImage, dialog.ItemUseButton.Visible));
                Assert.DoesNotContain(dialog.InventoryPanel.Children.OfType<CheckBox>(), filter: static slot => slot.Checked);
                // The pointer does not bring the picture back.
                dialog.UnitWinEnter();
                Assert.Null(form.FCursorImage);
            }

            void AssertEveryItemOnce()
                => Assert.All(items, action: item => Assert.Single(
                    [.. bag.Items, .. hero.Inventory.Items, .. hero.HeroItems.Items, .. other.Inventory.Items, .. other.HeroItems.Items],
                    predicate: found => found == item));
        });

    private static void PlaceBeside(StrategicMap map, ArmyHexSprite sprite, MapCoordinate origin)
    {
        MapField field = (from y in Enumerable.Range(origin.Y - 3, count: 7)
                          from x in Enumerable.Range(origin.X - 3, count: 7)
                          let candidate = map.MapContainer.GetField(x, y, origin.MapLevel)
                          where candidate.FindArmyHexSprite() is null && candidate.FindOwnedChild<ItemHexSprite>(ItemHexSprite.ClassId) is null
                          select candidate).First(candidate => map.PlaceHex(sprite, candidate.HexX, candidate.HexY, mapLevel: origin.MapLevel));
        Assert.Same(field, sprite.Owner);
    }

    // A new size of the image closes the window. The end of a target selection opens it again like this.
    private static void Resize(MainForm form, int width, int height)
    {
        WindowLayoutCheck.Resize(form, width, height);
        Assert.False(form.UI.UnitWindow.MainWindow.Visible);
        form.UI.UnitWindow.MainWindow.Visible = true;
        TitleSceneSizeTests.Step(form);
    }

    private static string Resource(MainForm form, string text) => form.UI.Engine.TranslateResourceString(text);

    private static string[] UnitTabs(MainForm form, bool hasItems, bool withDetails)
    {
        string abilities = Resource(form, text: "Abilities");
        string info = Resource(form, text: "Info");
        if (!withDetails)
        {
            return hasItems ? [abilities, info, Resource(form, text: "Items")] : [abilities, info];
        }

        string details = PortMessage.Translate(form.UI.General.SelectedUnit is Hero ? PortText.Spheres : PortText.Description);
        return hasItems ? [abilities, info, details, Resource(form, text: "Items")] : [abilities, info, details];
    }

    private static void CheckTabs(MainForm form, string name, string[] expectedTabs, HashSet<string> fullFaults)
    {
        UnitWindow dialog = form.UI.UnitWindow;
        TitleSceneSizeTests.Step(form);
        Assert.Equal(expectedTabs, dialog.UnitTabs.Items);
        for (int i = 0; i < expectedTabs.Length; i++)
        {
            TabPanel tabs = dialog.UnitTabs;
            SmallWindowTests.Click(form, tabs.AbsoluteLeft + (tabs.WinWidth * ((2 * i) + 1) / (2 * expectedTabs.Length)), tabs.AbsoluteTop + (tabs.WinHeight / 2));
            Assert.Equal(i, tabs.Selected);
            Assert.Equal(1, tabs.Panels.Count(static page => page.Visible));
            WindowLayoutCheck.Draw(form, pictureName: $"unit-window-{name}-{expectedTabs[i]}");
            string[] faults = [.. WindowLayoutCheck.Faults(form, window: dialog.MainWindow)];
            if (dialog.MainWindow.WinWidth == FullWidth)
            {
                fullFaults.UnionWith(faults.Select(NameOf));
            }

            string added = string.Join('\n', values: faults.Where(fault => !fullFaults.Contains(NameOf(fault))));
            Assert.True(added.Length == 0, userMessage: added);
        }

        SmallWindowTests.Click(form, dialog.UnitTabs.AbsoluteLeft + 5, dialog.UnitTabs.AbsoluteTop + 5);
        Assert.Equal(0, dialog.UnitTabs.Selected);

        // The module, the window and the name. A panel can lie on another page.
        static string NameOf(string fault) => fault[..fault.IndexOf(' ', comparisonType: StringComparison.Ordinal)].Split('/')[^1];
    }

    // A full image shows neither the page of the third tab nor the slots 6 to 9 of the ground.
    private static string[] SortedLayout(UnitWindow dialog)
        => [.. WindowLayoutCheck.Layout(dialog.MainWindow).Where(static line => !s_smallOnly.Any(name => line.Contains(name, comparisonType: StringComparison.Ordinal))).Order(comparer: StringComparer.Ordinal)];

    private static void AssertOpen(MainForm form, Panel page, string tab)
    {
        TitleSceneSizeTests.Step(form);
        TabPanel tabs = form.UI.UnitWindow.UnitTabs;
        Assert.Equal(tab, tabs.Items[tabs.Selected]);
        Assert.Equal([page], tabs.Panels.Where(static panel => panel.Visible));
    }

    internal static UnitWindow OpenItems(MainForm form, Hero hero)
    {
        UnitWindow dialog = form.UI.UnitWindow;
        form.UI.General.SelectedUnit = hero;
        dialog.ShowUnit();
        dialog.SelectTab(UnitWindow.UnitTab.Items);
        TitleSceneSizeTests.Step(form);
        return dialog;
    }

    private static void Move(MainForm form, CheckBox from, CheckBox to)
    {
        SmallWindowTests.Tap(form, control: from);
        Assert.Same(from, Held(form.UI.UnitWindow));
        SmallWindowTests.Tap(form, control: to);
        Assert.Null(Held(form.UI.UnitWindow));
        WaitForTheMove(form);
    }

    // The event of a move goes through the token of the player.
    private static void WaitForTheMove(MainForm form)
    {
        for (int i = 0; i < 20; i++)
        {
            TitleSceneSizeTests.Step(form);
        }
    }

    private static CheckBox? Held(UnitWindow dialog) => dialog.HeldSlot;

    private static Item? Hand(UnitWindow dialog)
        => (Item?)typeof(UnitWindow).GetField("_heldItem", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(dialog);

    private static CheckBox[] GroundSlots(UnitWindow dialog)
        => [.. dialog.InventoryPanel.Children.OfType<CheckBox>().Where(static slot => slot.Name.StartsWith("Gnd", comparisonType: StringComparison.Ordinal)).OrderBy(static slot => slot.Name, comparer: StringComparer.Ordinal)];

    // A unit, a hero and the leader of the player, in one army.
    internal static (Troop Unit, Hero Hero, Hero Leader) Subjects(StrategicMap map)
    {
        Hero leader = map.Players[map.SeatedPlayer]!.Leader!;
        Army army = (Army)leader.Owner!;
        Troop? unit = Enumerable.Range(0, count: army.Units.Count).Select(index => army.Units[index]).FirstOrDefault(static troop => troop is not Hero);
        Hero hero = Enumerable.Range(0, count: map.HeroControl.Count).Select(index => map.HeroControl[index]).First(static listed => listed is not Leader && listed.Owner is null);
        Assert.True(army.AddUnit(hero));
        Assert.NotNull(unit);
        return (unit, hero, leader);
    }

    internal static Item[] PutItemsOnTheGround(StrategicMap map, Hero hero, int count)
    {
        ItemType[] types = [ItemType.Head, ItemType.Torso, ItemType.Attack, ItemType.Defense, ItemType.Ring, ItemType.Ring];
        MapCoordinate location = hero.Location;
        Item[] items = [.. Enumerable.Range(0, count: count).Select(index => new Item(null)
        {
            Holder = map.Engine,
            ItemId = FirstItemId + index,
            Name = $"Item {index}",
            ItemType = types[index % types.Length],
        })];
        for (int i = 0; i < items.Length; i++)
        {
            Item item = items[i];
            item.SetItemGraphicsIndex(i + 1);
            map.ItemControl.RegisterItem(item);
            Assert.True(item.PlaceOnMap(map, x: (sbyte)location.X, y: (sbyte)location.Y, level: (sbyte)location.MapLevel));
        }

        return items;
    }
}
