using System.Reflection;
using Aow.Engine.Collections;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;

namespace Aow.Game.Tests;

/// <summary>
/// The order AutoSelect keeps when transfer prices tie, and the draws GenerateTransferUnits
/// takes for one seed. Issue 725 records both before the candidate list changes.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class CampaignTransferOrderTests
{
    [Fact]
    public void EqualCandidatesKeepTodaysOrder()
    {
        GameEngine engine = EngineFixture.Engine;
        int previousSeed = engine.Random.Seed;
        WorldMapCampaign? previousCampaign = engine.Campaign;
        try
        {
            AssertHigherPriceIsChosenFirst(engine);
            AssertEqualPricesKeepTheQuicksortOrder(engine);
        }
        finally
        {
            engine.Random.Seed = previousSeed;
            SetCampaign(engine, campaign: previousCampaign);
        }
    }

    [Fact]
    public void TheWindowAddsTheCandidateTheListNames()
    {
        GameEngine engine = EngineFixture.Engine;
        WorldMapCampaign? previousCampaign = engine.Campaign;
        WorldMapCampaign campaign = new(null) { Holder = engine };
        SetCampaign(engine, campaign: campaign);
        try
        {
            CampaignTransferSettings settings = campaign.TransferSettings;
            AddHero(settings, price: 20);
            AddHero(settings, price: 20);
            AddItem(settings, engine: engine, price: 20);
            AddItem(settings, engine: engine, price: 20);
            AddUnit(settings, engine: engine, price: 20);
            AddUnit(settings, engine: engine, price: 20);
            SetTransferPointsMax(settings, value: 20);
            settings.ClearSelection();

            IReadOnlyList<CampaignTransferCandidate> candidates = settings.Candidates;
            Assert.Equal(6, candidates.Count);
            _ = Assert.IsType<CampaignTransferCandidate.HeroChoice>(candidates[0]);
            _ = Assert.IsType<CampaignTransferCandidate.HeroChoice>(candidates[1]);
            CampaignTransferCandidate.ItemChoice firstItem = Assert.IsType<CampaignTransferCandidate.ItemChoice>(candidates[2]);
            CampaignTransferCandidate.ItemChoice secondItem = Assert.IsType<CampaignTransferCandidate.ItemChoice>(candidates[3]);
            _ = Assert.IsType<CampaignTransferCandidate.UnitChoice>(candidates[4]);
            _ = Assert.IsType<CampaignTransferCandidate.UnitChoice>(candidates[5]);
            Assert.Equal(0, firstItem.Index);
            Assert.Equal(1, secondItem.Index);
            Assert.Same(settings.Items.ItemOrNull(1), secondItem.Item);
            Assert.All(candidates, action: candidate => Assert.Equal(20, candidate.Price));
            Assert.All(candidates, action: candidate => Assert.Equal(CampaignTransferState.Available, candidate.State));

            using Component owner = new(null);
            using CampaignTransferDialog dialog = new(new UIContext(engine));
            DialogControls.Fill(dialog, owner: owner);
            dialog.LItemsSelect(dialog.AvailableItem2CheckBox, slot: 1);
            dialog.AddBtnClick();

            Assert.Equal([1], settings.SelectedItems);
            Assert.Equal(CampaignTransferState.Selected, settings.Candidates[3].State);
            Assert.Equal(0, settings.TransferPointsLeft);
        }
        finally
        {
            SetCampaign(engine, campaign: previousCampaign);
            campaign.Dispose();
        }
    }

    [Fact]
    public void GenerateTransferUnitsKeepsTodaysDraws()
    {
        GameEngine engine = EngineFixture.Engine;
        int previousSeed = engine.Random.Seed;
        Action<RandomTraceEvent>? previousTrace = engine.Random.Trace;
        WorldMapCampaign? previousCampaign = engine.Campaign;
        WorldMapCampaign campaign = new(null) { Holder = engine };
        SetCampaign(engine, campaign: campaign);
        try
        {
            CampaignTransferSettings settings = campaign.TransferSettings;
            UnitUserList pool = new(null) { Holder = engine };
            // Level 4 is offered only after two earlier races. This campaign has none, so the
            // level-4 troop is never drawn.
            Add(pool, level: 4, marker: 40);
            Add(pool, level: 3, marker: 1);
            Add(pool, level: 3, marker: 2);
            Add(pool, level: 3, marker: 3);
            Add(pool, level: 2, marker: 4);
            Add(pool, level: 2, marker: 5);
            Add(pool, level: 2, marker: 6);
            Add(pool, level: 1, marker: 7);
            Add(pool, level: 1, marker: 8);
            Add(pool, level: 1, marker: 9);

            engine.Random.Seed = 1;
            List<RandomTraceEvent> draws = [];
            engine.Random.Trace = draws.Add;
            settings.GenerateTransferUnits(pool);

            Assert.Equal([1, 3, 2, 4, 6, 5, 7, 8, 9], Markers(settings));
            (int Range, int Result)[] expectedDraws =
            [
                (3, 0),
                (2, 1),
                (1, 0),
                (3, 0),
                (2, 1),
                (1, 0),
                (3, 0),
                (2, 0),
                (1, 0),
            ];
            Assert.Equal(expectedDraws, draws.Select(draw => ((int)draw.Argument!, (int)draw.Result)));
            pool.Dispose();
        }
        finally
        {
            engine.Random.Trace = previousTrace;
            engine.Random.Seed = previousSeed;
            SetCampaign(engine, campaign: previousCampaign);
            campaign.Dispose();
        }
    }

    // One of each kind. 30 points takes the item, 50 takes the item and the unit, 60 takes all three.
    private static void AssertHigherPriceIsChosenFirst(GameEngine engine)
    {
        WorldMapCampaign campaign = new(null) { Holder = engine };
        SetCampaign(engine, campaign: campaign);
        try
        {
            CampaignTransferSettings settings = campaign.TransferSettings;
            AddHero(settings, price: 10);
            AddItem(settings, engine: engine, price: 30);
            AddUnit(settings, engine: engine, price: 20);
            AssertSelection(settings, points: 30, heroes: [], items: [0], units: []);
            AssertSelection(settings, points: 50, heroes: [], items: [0], units: [0]);
            AssertSelection(settings, points: 60, heroes: [0], items: [0], units: [0]);
        }
        finally
        {
            campaign.Dispose();
        }
    }

    // Two of each kind, every price 20. The build order is heroes, then items, then units.
    // Delphi's descending quicksort exchanges equals, so the picks are not list order.
    // 20 points takes the first pick. Each later budget adds the next pick.
    private static void AssertEqualPricesKeepTheQuicksortOrder(GameEngine engine)
    {
        WorldMapCampaign campaign = new(null) { Holder = engine };
        SetCampaign(engine, campaign: campaign);
        try
        {
            CampaignTransferSettings settings = campaign.TransferSettings;
            AddHero(settings, price: 20);
            AddHero(settings, price: 20);
            AddItem(settings, engine: engine, price: 20);
            AddItem(settings, engine: engine, price: 20);
            AddUnit(settings, engine: engine, price: 20);
            AddUnit(settings, engine: engine, price: 20);
            AssertSelection(settings, points: 20, heroes: [], items: [1], units: []);
            AssertSelection(settings, points: 40, heroes: [], items: [1], units: [0]);
            AssertSelection(settings, points: 60, heroes: [], items: [1, 0], units: [0]);
            AssertSelection(settings, points: 80, heroes: [], items: [1, 0], units: [0, 1]);
            AssertSelection(settings, points: 100, heroes: [1], items: [1, 0], units: [0, 1]);
            AssertSelection(settings, points: 120, heroes: [1, 0], items: [1, 0], units: [0, 1]);
            Assert.Equal(0, settings.SelectedTransferGold);
            Assert.Equal(0, settings.SelectedTransferMana);
            Assert.Equal(0, settings.TransferPointsLeft);
        }
        finally
        {
            campaign.Dispose();
        }
    }

    private static void AssertSelection(CampaignTransferSettings settings, int points, int[] heroes, int[] items, int[] units)
    {
        SetTransferPointsMax(settings, value: points);
        settings.AutoSelect();
        Assert.Equal(heroes, settings.SelectedHeroes);
        Assert.Equal(items, settings.SelectedItems);
        Assert.Equal(units, settings.SelectedUnits);
    }

    private static void AddHero(CampaignTransferSettings settings, int price)
    {
        PricedHero hero = new(price) { Holder = settings.FindEngine() };
        hero.SetOwner(settings.Heroes);
    }

    private static void AddItem(CampaignTransferSettings settings, GameEngine engine, int price)
    {
        Item item = new(null) { Holder = engine };
        SetObtainValue(item, value: price);
        item.SetOwner(settings.Items);
    }

    private static void AddUnit(CampaignTransferSettings settings, GameEngine engine, int price)
    {
        PricedUnit unit = new(price, level: 1) { Holder = engine };
        Assert.True(settings.Units.AddUnit(unit));
    }

    private static void Add(UnitUserList pool, int level, int marker)
    {
        MarkedUnit unit = new(level, marker: marker) { Holder = pool.FindEngine() };
        Assert.True(pool.AddUnit(unit));
    }

    private static int[] Markers(CampaignTransferSettings settings)
    {
        int[] markers = new int[settings.Units.Count];
        for (int i = 0; i < markers.Length; i++)
        {
            markers[i] = ((MarkedUnit)settings.Units[i]).Marker;
        }

        return markers;
    }

    private static void SetCampaign(GameEngine engine, WorldMapCampaign? campaign)
    {
        PropertyInfo property = typeof(GameEngine).GetProperty(nameof(GameEngine.Campaign))
            ?? throw new InvalidOperationException(nameof(GameEngine.Campaign));
        property.SetValue(obj: engine, value: campaign);
    }

    private static void SetTransferPointsMax(CampaignTransferSettings settings, int value)
    {
        PropertyInfo property = typeof(CampaignTransferSettings).GetProperty(nameof(CampaignTransferSettings.TransferPointsMax))
            ?? throw new InvalidOperationException(nameof(CampaignTransferSettings.TransferPointsMax));
        property.SetValue(obj: settings, value: value);
    }

    private static void SetObtainValue(Item item, int value)
    {
        FieldInfo field = typeof(Item).GetField("_obtainValue", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("The obtain value field is missing.");
        field.SetValue(item, value: value);
    }

    private sealed class PricedHero(int price) : Hero(null)
    {
        public override int GetCampaignTransferPoints() => price;
    }

    private sealed class PricedUnit(int price, int level) : Troop(null)
    {
        public override int UnitLevel => level;

        public override int GetCampaignTransferPoints() => price;
    }

    private sealed class MarkedUnit(int level, int marker) : Troop(null)
    {
        public override int UnitLevel => level;

        public int Marker { get; } = marker;
    }
}
