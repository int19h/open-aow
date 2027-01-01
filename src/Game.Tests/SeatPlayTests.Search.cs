using System.Reflection;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>The search of a ruin or a dungeon, and what comes after it.</summary>
public sealed class SeatPlaySearchTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;

    [InstalledCreateFact]
    public Task ASearchIsOfferedWhereThePanelHasTheButtonAndTellsNothingOfTheInside() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        ArmyHexSprite sprite = map.Players[s_seat].Armies[0].FindArmyHexSprite()!;
        SeatUnit[] units = UnitsOf(sprite.Army);
        foreach (ExplorationSite site in new ExplorationSite[] { FirstSite<ItemExplorationSite>(map), FirstSite<Dungeon>(map) })
        {
            SeatScout scout = Watch(map);
            Assert.DoesNotContain(Facts(scout), line => line.Contains($".search.P{scout.FindSite(PlaceOf(site))?.Number} ", comparisonType: StringComparison.Ordinal));
            Put(map, sprite: sprite, place: PlaceOf(site));
            string[] facts = Facts(scout);
            SeatSearchOffer offer = Assert.Single(SeatView.Read(scout, play: 1, decision: 1).Offers.OfType<SeatSearchOffer>());
            string handle = $"A92.search.P{scout.FindSite(PlaceOf(site))!.Number}";
            Assert.Equal(handle, actual: offer.Handle);
            Assert.Contains($"{handle} {site.GetName()} now, the whole army fights what is inside, guards unknown", collection: facts);
            Assert.True(site.CanSearch(s_seat));
            Assert.Null(offer.Refusal(scout, units: units));
            Assert.Equal(SeatText.EverybodySearches, actual: offer.Refusal(scout, units: units[1..]));

            // Another inside is the same view.
            SetGuards(map, site: site, unitNames: []);
            Assert.Equal(facts, actual: Facts(scout));
            SetGuards(map, site: site, unitNames: ["Spider Queen", "Battering Ram"]);
            if (site is ItemExplorationSite itemSite)
            {
                AddItem(map, site: itemSite);
            }
            else
            {
                Army prisoners = ((Dungeon)site).Prisoners;
                _ = prisoners.RemoveChild(prisoners.Units[0]);
                Assert.True(prisoners.AddUnit(NewUnit(map, player: PlayerId.Independent, isWanted: static unit => unit.GetName() == "Battering Ram")));
            }

            Assert.Equal(facts, actual: Facts(scout));

            // Nothing left inside is the word of the panel, so the seat reads it and has no offer.
            if (site is Dungeon dungeon)
            {
                dungeon.Prisoners.Units.ToList().ForEach(unit => dungeon.Prisoners.RemoveChild(unit));
                Assert.DoesNotContain(Facts(scout), static line => line.Contains(".search.", comparisonType: StringComparison.Ordinal));
                Assert.Equal(SeatText.NothingToSearch, actual: offer.Refusal(scout, units: units));
            }
        }
    });

    [InstalledCreateFact]
    public Task ASearchFightsOnceAndAHeroTakesEachItemOnce() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        ItemExplorationSite site = FirstSite<ItemExplorationSite>(map);
        SetGuards(map, site: site, unitNames: ["Battering Ram"]);
        AddItem(map, site: site);
        AddItem(map, site: site);
        int itemCount = ItemsOf(site).Count;
        Put(map, sprite: map.Players[s_seat].Armies[0].FindArmyHexSprite()!, place: PlaceOf(site));
        string start = SaveAs(form, rival: rival, name: "ruin.oasg");
        Load(form, save: start);
        _ = rival.WaitForRequest(form);
        string offer = Assert.Single(rival.Status.Offers, static handle => handle.StartsWith("A92.search.P", comparisonType: StringComparison.Ordinal));
        (int breakCount, string end) = CompareBreaks(form, rival: rival, start: start, orders: $$"""{"offer":"{{offer}}"}""", strideOfFrames: 1);
        Assert.True(breakCount > 3, userMessage: $"{breakCount} breaks");
        string receipt = ReceiptOf(end, offer: offer);
        Assert.Matches($"^{offer} Done Won\\. 4 of 4 units live\\. Found \\w", receipt);
        Army army = form.UI.Engine.StrategicMap.Players[s_seat].Armies[0];
        Hero leader = army.Units.OfType<Hero>().Single();
        Assert.Equal(itemCount, actual: receipt.Split($" ({leader.GetName()})").Length - 1);
        Assert.Equal(itemCount, actual: leader.HeroItems.Items.OfType<Item>().Concat(leader.Inventory.Items.OfType<Item>()).Count(item => receipt.Contains($"{item.OwnerName.Trim()} ({leader.GetName()})", comparisonType: StringComparison.Ordinal)));
    });

    [InstalledCreateFact]
    public Task APrisonerJoinsWithoutAWindow() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Dungeon dungeon = FirstSite<Dungeon>(map);
        SetGuards(map, site: dungeon, unitNames: ["Battering Ram"]);
        Put(map, sprite: map.Players[s_seat].Armies[0].FindArmyHexSprite()!, place: PlaceOf(dungeon));
        string[] prisoners = [.. dungeon.Prisoners.Units.Select(static unit => unit.GetName())];
        Assert.NotEmpty(prisoners);
        string start = SaveAs(form, rival: rival, name: "dungeon.oasg");
        Load(form, save: start);
        string request = rival.WaitForRequest(form);
        List<EventLog> windows = [];
        form.UI.Engine.StrategicMap.ExecutingEventLog += (_, e) => windows.Add(e.Info.Log);
        string offer = Assert.Single(rival.Status.Offers, static handle => handle.StartsWith("A92.search.P", comparisonType: StringComparison.Ordinal));
        int armyCount = UnitCount();
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{offer}}"}"""));
        RunUntil(form, () =>
        {
            CloseNotices(form);
            return rival.Status is { Request: { } next } && next != request;
        });
        Assert.Contains(windows, static log => log is CombatEventLog);
        Assert.DoesNotContain(windows, static log => log is PrisonersJoinEventLog or CombatTypeRequestEventLog);
        Assert.Equal(armyCount + prisoners.Length, actual: UnitCount());

        // The same with a save after each frame.
        (int breakCount, string end) = CompareBreaks(form, rival: rival, start: start, orders: $$"""{"offer":"{{offer}}"}""", strideOfFrames: 1);
        Assert.True(breakCount > 1, userMessage: $"{breakCount} breaks");
        Assert.Contains($"{offer} Done Won. 4 of 4 units live. The prisoners offered to join, and the default answer is yes: {string.Join(", ", values: prisoners)}.", ReceiptOf(end, offer: offer));
        Assert.Equal(armyCount + prisoners.Length, actual: UnitCount());

        int UnitCount() => form.UI.Engine.StrategicMap.Players[s_seat].Armies.Sum(static army => army.Units.Count);
    });

    [InstalledCreateFact]
    public Task ALostSearchAndAnItemWithoutAHeroAreInTheReceipt() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        ItemExplorationSite site = FirstSite<ItemExplorationSite>(map);
        ArmyHexSprite outpost = Raise(map, player: s_seat, isConcealed: false);
        Put(map, sprite: outpost, place: PlaceOf(site));
        SetGuards(map, site: site, unitNames: []);
        AddItem(map, site: site);
        string[] items = [.. ItemsOf(site).Reverse().Select(static item => item.OwnerName.Trim())];
        SeatProgress progress = Search();
        Assert.Equal(SeatOrderState.Done, actual: progress.State);
        Assert.Equal($"Nobody guarded it. Found {string.Join(", ", values: items.Select(static item => $"{item} (stays on the ground, no hero here has room)"))}.", progress.Reason);

        // A hero with a full bag leaves the items there too.
        ItemExplorationSite next = Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<ItemExplorationSite>().First(other => other != site && other.HexLevel == 0 && !other.Explored);
        Army army = map.Players[s_seat].Armies[0];
        Hero leader = army.Units.OfType<Hero>().First();
        for (Item item = NewItem(map); leader.FindFreePosition(item) is { } position; item = NewItem(map))
        {
            if (position < HeroItemPosition.InventorySlot1)
            {
                Assert.True(leader.HeroItems.PlaceItem(item, position));
            }
            else
            {
                item.SetArrayOwner(leader.Inventory, index: position - HeroItemPosition.InventorySlot1);
            }
        }

        Put(map, sprite: army.FindArmyHexSprite()!, place: PlaceOf(next));
        outpost = army.FindArmyHexSprite()!;
        SetGuards(map, site: next, unitNames: []);
        site = next;
        Assert.Contains("no hero here has room", Search().Reason);

        // Strong guards win, and the order is done with that news.
        outpost = Raise(map, player: s_seat, isConcealed: false);
        Dungeon dungeon = FirstSite<Dungeon>(map);
        SetGuards(map, site: dungeon, unitNames: [.. Enumerable.Repeat("Red Dragon", count: 3)]);
        Put(map, sprite: outpost, place: PlaceOf(dungeon));
        Assert.Equal(SeatText.BattleLost, actual: SearchAt(dungeon).Reason);
        Assert.False(dungeon.Explored);

        SeatProgress Search() => SearchAt(site);

        SeatProgress SearchAt(ExplorationSite place)
        {
            SeatScout scout = Watch(map);
            scout.MarkOrder();
            return Walk(form, scout: scout, errand: new SeatSearch(scout, place: PlaceOf(place), units: UnitsOf(outpost.Army)));
        }
    });

    private static T FirstSite<T>(StrategicMap map) where T : ExplorationSite
        => Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<T>().First(static site => !site.Explored && site.HexLevel == 0);

    private static void SetGuards(StrategicMap map, ExplorationSite site, string[] unitNames)
    {
        site.Defenders.Units.ToList().ForEach(unit => site.Defenders.RemoveChild(unit));
        Assert.All(unitNames, name => Assert.True(site.Defenders.AddUnit(NewUnit(map, player: PlayerId.Independent, isWanted: unit => unit.GetName() == name))));
    }

    private static ExplorationSiteItemList ItemsOf(ItemExplorationSite site) => (ExplorationSiteItemList)typeof(ItemExplorationSite).GetField("_items", bindingAttr: BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(site)!;

    private static Item NewItem(StrategicMap map) => map.ItemControl.GenerateItem(ItemTypes.Head | ItemTypes.Torso | ItemTypes.Attack | ItemTypes.Defense | ItemTypes.Ring | ItemTypes.Use, minValue: 0, maxValue: ushort.MaxValue)!;

    private static void AddItem(StrategicMap map, ItemExplorationSite site) => NewItem(map).Owner = ItemsOf(site);
}

public abstract partial class SeatPlayTestBase
{
    private protected static string ReceiptOf(string end, string offer) => end.Split('\n').Last(line => line.StartsWith(offer + " ", comparisonType: StringComparison.Ordinal));

    private protected static MapCoordinate PlaceOf(Structure structure) => new(structure.HexX, Y: structure.HexY, MapLevel: structure.HexLevel);
}
