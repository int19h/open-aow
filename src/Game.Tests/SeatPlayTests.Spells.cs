using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>The magic of a seat, its notes, the sums of its dangers and the dismissal of a unit.</summary>
public sealed class SeatPlaySpellTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_enemy = PlayerId.Player10;

    [InstalledCreateFact]
    public Task ACastWorksAtOnceAndAnExpensiveOneIsPreparedOverALoad() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string first = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[s_seat];
        int leader = player.Leader!.UnitId;
        Learn(player, mana: 100, SpellId.StoneSkin, SpellId.SummonBoar);
        player.Leader.SetCastingPoints(10);
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(first, orders: """{"offer":"M.75"}"""));
        string second = WaitForNext(form, rival: rival, previous: first);
        Assert.Equal(75, actual: player.MagicControl.ResearchPercentage);
        string cast = $"C{leader}.17.U{leader}", summon = $"C{leader}.31";
        Assert.Contains(rival.Status.View, static line => line.StartsWith("Magic: mana 100, income ", comparisonType: StringComparison.Ordinal) && line.Contains("M.0 M.25 M.50 M.100 set how many percent", comparisonType: StringComparison.Ordinal) && line.EndsWith("Nothing runs.", comparisonType: StringComparison.Ordinal));
        Assert.Contains(rival.Status.View, line => line.StartsWith($"{cast} Stone Skin on ", comparisonType: StringComparison.Ordinal) && line.EndsWith(", 8 mana and 5 a day: Hardens the target unit's body, increasing Defense (+2).", comparisonType: StringComparison.Ordinal));
        Assert.Contains(rival.Status.View, line => line.StartsWith($"{summon} Summon Boar, 25 mana and 4 a day, ready in 2 days: Summons a wild boar.", comparisonType: StringComparison.Ordinal));

        rival.Send(form, reply: Reply(second, orders: $$"""{"offer":"{{cast}}"},{"offer":"{{summon}}"}"""));
        string third = WaitForNext(form, rival: rival, previous: second);
        Assert.Equal([SeatOrderState.Done, SeatOrderState.Done], rival.States);
        Assert.Equal("92 mana left.", actual: rival.Status.LastOrders[0].Reason);
        Assert.True(player.Leader.GetAbilityEnabled(AbilityId.StoneSkin));
        Assert.Equal((67, SpellId.SummonBoar), (player.MagicControl.Mana, player.Leader.CastingSpellId));
        Assert.Contains(rival.Status.View, line => line.StartsWith($"C{leader} ", comparisonType: StringComparison.Ordinal) && line.Contains(" prepares Summon Boar, ready in ", comparisonType: StringComparison.Ordinal) && line.Contains($" Then it waits for a second order, {summon}. ", comparisonType: StringComparison.Ordinal));
        Assert.EndsWith($" Then a second order does, {summon}.", rival.Status.LastOrders[1].Reason);
        Assert.Contains(rival.Status.View, static line => line.Contains("Running, with the upkeep: Stone Skin on ", comparisonType: StringComparison.Ordinal));
        Assert.Equal([$"C{leader}.stop"], rival.Status.Offers.Where(static offer => offer.StartsWith('C')));

        // The load keeps the spell in preparation, and the days finish it.
        string save = SaveAs(form, rival: rival, name: "casting.oasg");
        Load(form, save: save);
        form.SeatWatch!.Play!.Resume();
        map = form.UI.Engine.StrategicMap;
        player = map.Players[s_seat];
        string request = WaitForNext(form, rival: rival, previous: third);
        while (!rival.Status.Offers.Contains(summon))
        {
            Assert.True(map.Day < 6);
            rival.Send(form, reply: Reply(request, orders: EndReply));
            request = WaitForNext(form, rival: rival, previous: request);
        }

        Assert.Contains(rival.Status.View, line => line.StartsWith($"{summon} Summon Boar, already paid and 4 a day: ", comparisonType: StringComparison.Ordinal));

        // It stands in the list of what waits until the hero casts it or gives it up, on each day.
        for (int day = 0; day < 2; day++)
        {
            Assert.Contains(rival.Status.View, line => line.Contains($" is ready with Summon Boar and waits for your order {summon}. C{leader}.stop gives the spell up", comparisonType: StringComparison.Ordinal));
            Assert.StartsWith($"Waits for your order: {summon} or C{leader}.stop", rival.Status.View[^3]);
            rival.Send(form, reply: Reply(request, orders: EndReply));
            request = WaitForNext(form, rival: rival, previous: request);
        }

        int unitCount = player.Armies.Sum(static army => army.Units.Count);
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{summon}}"}"""));
        _ = WaitForNext(form, rival: rival, previous: request);
        Assert.Equal([SeatOrderState.Done], rival.States);
        Assert.Equal(unitCount + 1, actual: player.Armies.Sum(static army => army.Units.Count));
        Assert.DoesNotContain(cast, collection: rival.Status.Offers);
        Assert.DoesNotContain("Summon Boar", string.Join('\n', values: rival.Status.View.TakeLast(3)));
    });

    [InstalledCreateFact]
    public Task EachSpellWithAPurposeHasAnOfferThatWorks() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[s_seat];
        Leader leader = player.Leader!;
        ArmyHexSprite? enemy = null;
        List<string> idle = [], failed = [];
        SpellId[] awaySpells = [SpellId.AnimateRuins, SpellId.Anarchy, SpellId.TownQuake, SpellId.TownGate, SpellId.WarpParty, SpellId.SpellWard];
        foreach (Spell spell in map.Engine.GamePack.SpellControl.RegisteredSpells.OfType<Spell>()
            .Where(spell => spell.SpellControlTypes.Contains(SpellControlTypes.Global) && spell.Purpose != SpellPurpose.Other && !awaySpells.Contains(spell.SpellId)).OrderBy(static spell => spell.SpellId.Value).ToArray())
        {
            Try(spell, distance: 6);
        }

        // Before a town of an enemy without guards. The last spell locks most of the others.
        City town = FaceTown(map, sprite: leader.ArmyOwner!.FindArmyHexSprite());
        foreach (SpellId spell in awaySpells)
        {
            GiveSite(map, site: town, player: s_enemy);
            town.SetRazed(spell == SpellId.AnimateRuins);
            Try(map.Engine.GamePack.SpellControl[spell], distance: 3);
        }

        Assert.Equal("", string.Join(", ", values: failed));

        // No water is in reach.
        Assert.Equal("Freeze Water, Vortex, Summon Mermaid", string.Join(", ", values: idle));

        // A hurt leader, a strong enemy in sight, and a price that the hero pays today.
        void Try(Spell spell, int distance)
        {
            typeof(Spell).GetProperty(nameof(Spell.BaseManaCost))!.SetValue(spell, value: 4);
            Learn(player, mana: 1_000_000, spell.SpellId);
            leader.ArmyOwner!.Units.ToArray().ToList().ForEach(static troop => troop.SetHitPoints(1));
            enemy?.Army.Units.ToArray().ToList().ForEach(static troop => troop.Killed());
            enemy = PutEnemy(map, unitCount: 8, distance: distance, isConcealed: false);
            SeatScout scout = Watch(map);
            if (SeatView.Read(scout, play: 1, decision: 1).Offers.OfType<SeatCastOffer>().FirstOrDefault() is not { } offer)
            {
                idle.Add(spell.SpellName);
            }
            else if (Carry(form, scout: scout, offer: offer) is { State: not SeatOrderState.Done } progress)
            {
                failed.Add($"{spell.SpellName}: {progress.Reason}");
            }
        }
    });

    /// <summary>The mana does not tell whether a cast worked: a price of 0 and the cheat leave it alone.</summary>
    [InstalledCreateFact]
    public Task ACastIsDoneWhateverItCosts() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[s_seat];
        Spell call = map.Engine.GamePack.SpellControl[SpellId.CallHero];
        int price = call.BaseManaCost;
        Cast(mana: 4, left: "996 mana left.");
        player.MagicControl.CheatEnabled = true;
        Cast(mana: price, left: "1000 mana left.");
        player.MagicControl.CheatEnabled = false;
        Cast(mana: 0, left: "1000 mana left.");
        SetPrice(price);

        void SetPrice(int mana) => typeof(Spell).GetProperty(nameof(Spell.BaseManaCost))!.SetValue(call, value: mana);

        void Cast(int mana, string left)
        {
            SetPrice(mana);
            Learn(player, mana: 1_000, SpellId.CallHero);
            SeatScout scout = Watch(map);
            SeatCastOffer offer = new("x", subject: "x", caster: player.Leader!.UnitId, spell: SpellId.CallHero.Value, spellName: call.SpellName, target: null);
            SeatProgress progress = Carry(form, scout: scout, offer: offer);
            Assert.Equal((SeatOrderState.Done, left), (progress.State, progress.Reason));
        }
    });

    /// <summary>A guard of independents is a target too. An army of a player comes before it.</summary>
    [InstalledCreateFact]
    public Task AStormTakesIndependents() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Learn(map.Players[s_seat], mana: 500, SpellId.LightningStorm);
        Assert.Null(FindStorm());
        int guard = FindContact(PutEnemy(map, unitCount: 8, distance: 6, isConcealed: false, player: PlayerId.Independent));
        Assert.Contains($" on E{guard}, ", FindStorm());
        int enemy = FindContact(PutEnemy(map, unitCount: 1, distance: 6, isConcealed: false));
        Assert.Contains($" on E{enemy}, ", FindStorm());

        string? FindStorm() => Facts(Watch(map)).FirstOrDefault(static line => line.Contains(" Lightning Storm ", comparisonType: StringComparison.Ordinal) && line.StartsWith('C'));

        int FindContact(ArmyHexSprite sprite) => Assert.Single(Watch(map).Contacts, contact => contact.Place == sprite.Army.Location).Number;
    });

    /// <summary>A spell that waits for something else than mana is not one to save for.</summary>
    [InstalledCreateFact]
    public Task OnlyASpellThatManaBringsIsTooDear() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[s_seat];
        Spell mastery = map.Engine.GamePack.SpellControl[SpellId.AirMastery];
        int price = mastery.BaseManaCost;
        SetPrice(0);
        Learn(player, mana: 0, SpellId.AirMastery, SpellId.StoneSkin, SpellId.LightningStorm);
        SeatScout scout = Watch(map);

        // No enemy is in sight, so mana alone brings no storm.
        string[] before = [.. Facts(scout).Where(static line => line.StartsWith("Magic: ", comparisonType: StringComparison.Ordinal))];
        Assert.Contains(" Too little mana yet for Stone Skin ", Assert.Single(before));
        Assert.DoesNotContain("Lightning Storm", before[0]);

        // The mastery runs, and nobody casts it twice.
        player.MagicControl.SetMana(1_000);
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: scout, offer: SeatView.Read(scout, play: 1, decision: 1).Offers.OfType<SeatCastOffer>().First(static offer => offer.Spell == SpellId.AirMastery.Value)).State);
        SetPrice(1);
        player.MagicControl.SetMana(0);
        string magic = Assert.Single(Facts(Watch(map)), static line => line.StartsWith("Magic: ", comparisonType: StringComparison.Ordinal));
        Assert.Contains("Running, with the upkeep: Air Mastery", magic);
        Assert.Contains(" Too little mana yet for Stone Skin ", magic);
        SetPrice(price);

        void SetPrice(int mana) => typeof(Spell).GetProperty(nameof(Spell.BaseManaCost))!.SetValue(mastery, value: mana);
    });

    /// <summary>An army without a hero gets a new number when it comes back. It is one army in the sums all the same.</summary>
    [InstalledCreateFact]
    public Task AnArmyThatComesBackCountsOnce() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        ArmyHexSprite army = PutEnemy(map, unitCount: 3, distance: 6, isConcealed: false);
        MapCoordinate first = army.Army.Location;
        int hitPoints = army.Army.Units.Sum(static troop => troop.GetHitPoints());
        SeatScout scout = Watch(map);
        Assert.Contains(Facts(scout), line => line.StartsWith("Danger ", comparisonType: StringComparison.Ordinal) && line.Contains($" together HP {hitPoints} ", comparisonType: StringComparison.Ordinal));
        SeatContact old = Assert.Single(scout.Contacts, contact => contact.Place == first);

        // It goes out of sight and comes back at another field.
        Put(map, sprite: army, place: FoggedField(map));
        scout.Observe();
        Assert.False(scout.FindContact(old.Number)!.IsSeen);
        MapCoordinate second = new SeatLand(scout).NeighborsOf(first).First(place => army.Army.CanPlace(place.X, place.Y, mapLevel: place.MapLevel) && scout.IsSeen(place));
        Put(map, sprite: army, place: second);
        string[] facts = Facts(scout);
        SeatContact back = Assert.Single(scout.Contacts, contact => contact.IsSeen && contact.Place == second);
        Assert.NotEqual(old.Number, actual: back.Number);
        string danger = Assert.Single(facts, static line => line.StartsWith("Danger in 2 days for your leader", comparisonType: StringComparison.Ordinal));
        Assert.Contains($": E{back.Number} together HP {hitPoints} ", danger);
        Assert.Contains(facts, line => line.StartsWith($"E{old.Number} ", comparisonType: StringComparison.Ordinal) && line.Contains($", perhaps the same army as E{back.Number}: ", comparisonType: StringComparison.Ordinal));
        Assert.DoesNotContain(facts, line => line.StartsWith('A') && line.Contains($"reach E{old.Number}", comparisonType: StringComparison.Ordinal));

        // Two armies in sight are two, also when they have the same units.
        _ = PutEnemy(map, unitCount: 3, distance: 6, isConcealed: false);
        Assert.Contains(Facts(scout), line => line.StartsWith("Danger in 2 days for your leader", comparisonType: StringComparison.Ordinal) && line.Contains($" together HP {2 * hitPoints} ", comparisonType: StringComparison.Ordinal));
    });

    /// <summary>A reply holds two dismissals of one army. The last unit stays.</summary>
    [InstalledCreateFact]
    public Task TwoDismissalsLeaveOneUnit() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        ArmyHexSprite pair = Raise(map, player: s_seat, isConcealed: false);
        Assert.True(pair.Army.AddUnit(NewUnit(map, player: s_seat, isConcealed: false)));
        Put(map, sprite: pair, place: FoggedField(map));
        SeatScout scout = Watch(map);
        SeatDismissOffer[] offers = [.. UnitsOf(pair.Army).Select(static unit => new SeatDismissOffer($"x.{unit.Id}", subject: "x", unit: unit.Id, unitName: unit.Name))];
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: scout, offer: offers[0]).State);
        Assert.Equal(SeatText.LastUnitStays, actual: offers[1].Refusal(scout, units: []));
        _ = Assert.Single(pair.Army.Units);
    });

    [Theory]
    [InlineData("a\u0007b\u001b[1mc", "a b [1mc")]
    [InlineData(" one\r\n two\u0085\u2028three ", "one two three")]
    [InlineData("\u0000", null)]
    public void NotesHaveNoControlSigns(string text, string? notes) => Assert.Equal(notes, actual: SeatScout.CleanNotes(text));

    [Fact]
    public void NotesCountCharactersAndNotTheirParts()
    {
        string sign = char.ConvertFromUtf32(0x1F600);
        string longest = string.Concat(Enumerable.Repeat(sign, count: SeatScout.LongestNotes));
        Assert.Equal(longest, actual: SeatScout.CleanNotes(longest + sign));
        Assert.Equal("\uFFFD", actual: SeatScout.CleanNotes(sign[..1]));
    }

    [InstalledCreateFact]
    public Task OnlyAnEnemyInSightIsATargetOrADanger() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[s_seat];
        Learn(player, mana: 500, SpellId.LightningStorm, SpellId.WarpParty, SpellId.GoldRush);
        string[] before = Facts(Watch(map));
        Assert.Contains(before, static line => line.StartsWith("No known danger in 2 days for your leader", comparisonType: StringComparison.Ordinal));
        Assert.Contains(before, static line => line.Contains("Gold Rush for example on S", comparisonType: StringComparison.Ordinal) || line.Contains("Gold Rush on S", comparisonType: StringComparison.Ordinal));

        // Who hides changes nothing at all.
        _ = PutEnemy(map, unitCount: 1, distance: 6, isConcealed: true);
        Assert.Equal(before, actual: Facts(Watch(map)));
        ArmyHexSprite strong = PutEnemy(map, unitCount: 8, distance: 6, isConcealed: false);
        SeatScout scout = Watch(map);
        string[] facts = Facts(scout);
        SeatContact contact = Assert.Single(scout.Contacts, contact => contact.Place == strong.Army.Location);
        int hitPoints = strong.Army.Units.Sum(static troop => troop.GetHitPoints()), attack = strong.Army.Units.Sum(static troop => troop.GetAttack());
        Assert.Contains(facts, line => line.StartsWith("Danger in 2 days for your leader", comparisonType: StringComparison.Ordinal) && line.Contains($": E{contact.Number} together HP {hitPoints} attack {attack}, ", comparisonType: StringComparison.Ordinal));
        Assert.Contains(facts, line => line.Contains($"Lightning Storm for example on E{contact.Number}, 80 mana, ready in ", comparisonType: StringComparison.Ordinal));
        Assert.Contains(facts, static line => line.Contains(" Warp Party, ", comparisonType: StringComparison.Ordinal));
        SeatOffer warp = SeatView.Read(scout, play: 1, decision: 1).Offers.First(static offer => offer is SeatCastOffer or SeatPrepareOffer);

        // Another enchantment of this kind runs, and a seat without mana casts nothing.
        player.MagicControl.SetMana(0);
        Assert.Contains(Facts(Watch(map)), static line => line.StartsWith("Magic: mana 0, ", comparisonType: StringComparison.Ordinal) && line.Contains(" Too little mana yet for ", comparisonType: StringComparison.Ordinal) && line.EndsWith("Warp Party 22, Lightning Storm 80, Gold Rush 90.", comparisonType: StringComparison.Ordinal));
        Assert.NotNull(warp.Refusal(scout, units: []));
        Assert.DoesNotContain(SeatView.Read(scout, play: 1, decision: 1).Offers, static offer => offer is SeatCastOffer or SeatPrepareOffer);
    });

    [InstalledCreateFact]
    public Task TheNotesComeBackInEachViewAndOverALoad() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string first = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);
        Assert.DoesNotContain(rival.Status.View, static line => line.StartsWith("Your notes: ", comparisonType: StringComparison.Ordinal));
        rival.Send(form, reply: WithNotes(first, orders: """{"offer":"M.25"}""", notes: "Take P7,\\n then  wait."));
        string second = WaitForNext(form, rival: rival, previous: first);
        Assert.Contains("Your notes: Take P7, then wait.", collection: rival.Status.View);
        rival.Send(form, reply: Reply(second, orders: """{"offer":"M.50"}"""));
        string third = WaitForNext(form, rival: rival, previous: second);
        Assert.Contains("Your notes: Take P7, then wait.", collection: rival.Status.View);
        string save = SaveAs(form, rival: rival, name: "notes.oasg");
        Load(form, save: save);
        form.SeatWatch!.Play!.Resume();
        string fourth = WaitForNext(form, rival: rival, previous: third);
        Assert.Contains("Your notes: Take P7, then wait.", collection: rival.Status.View);
        rival.Send(form, reply: WithNotes(fourth, orders: """{"offer":"M.25"}""", notes: new string('a', count: 401)));
        _ = WaitForNext(form, rival: rival, previous: fourth);
        Assert.Contains($"Your notes: {new string('a', count: 400)}", collection: rival.Status.View);

        static string WithNotes(string request, string orders, string notes) => Reply(request, orders: orders).Replace("\"why\"", newValue: $"\"notes\":\"{notes}\",\"why\"", comparisonType: StringComparison.Ordinal);
    });

    [InstalledCreateFact]
    public Task ASeatWithoutEnoughGoldReadsWhatADismissalSaves() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[s_seat];
        Assert.DoesNotContain(Facts(Watch(map)), static line => line.Contains(".dismiss.", comparisonType: StringComparison.Ordinal));
        Army army = player.Armies.First(static army => army.Units.Count is > 1 and < 8);
        player.SetGems(0);
        for (int i = 0; player.Upkeep <= player.Income; i++)
        {
            Assert.True(i < 40);
            ArmyHexSprite more = Raise(map, player: s_seat, isConcealed: false);
            Put(map, sprite: more, place: map.MapContainer[0].Fields.ToArray().First(field => IsFree(map, field: field, terrain: TerrainType.Grass) && more.Army.CanPlace(field.HexX, field.HexY, mapLevel: 0)).MapCoordinate);
            player.UpdateIncome();
        }

        SeatScout scout = Watch(map);
        string treasury = Facts(scout).First(static line => line.StartsWith("Day ", comparisonType: StringComparison.Ordinal));
        SeatDismissOffer[] offers = [.. SeatView.Read(scout, play: 1, decision: 1).Offers.OfType<SeatDismissOffer>()];
        Assert.InRange(offers.Length, low: 1, high: 3);
        Assert.DoesNotContain(offers, offer => offer.Unit == player.Leader!.UnitId);
        int saving = SeatSpells.FindUnit(scout, unit: offers[0].Unit)!.GetUpkeep(), upkeep = player.Upkeep;
        Assert.Contains($"{offers[0].Handle} {offers[0].UnitName} saves {saving}", treasury);

        // The rest of the army still takes an order after the dismissal in the same reply.
        SeatView view = SeatView.Read(scout, play: 1, decision: 1);
        SeatOffer march = view.Offers.First(offer => offer.Units.Count > 1 && offer.Units.Any(unit => unit.Id == offers[0].Unit));
        int leaving = march.Units.ToList().FindIndex(unit => unit.Id == offers[0].Unit);
        Assert.Equal(march.Units.Count - 1, actual: Bind([new() { Offer = offers[0].Handle }, new() { Offer = march.Handle }]).Reply!.Orders[1].Units.Count);
        Assert.Equal(march.Units.Count, actual: Bind([new() { Offer = march.Handle }, new() { Offer = offers[0].Handle }]).Reply!.Orders[0].Units.Count);
        Assert.Contains(offers[0].UnitName, Bind([new() { Offer = offers[0].Handle }, new() { Offer = march.Handle, Units = [leaving] }]).Refusal);
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: scout, offer: offers[0]).State);
        Assert.Equal(upkeep - saving, actual: player.Upkeep);
        Assert.Equal(SeatText.UnitStays, actual: offers[0].Refusal(scout, units: []));
        Assert.NotNull(new SeatDismissOffer("x", subject: "x", unit: player.Leader!.UnitId, unitName: "x").Refusal(scout, units: []));

        (SeatReply? Reply, string? Refusal) Bind(IReadOnlyList<SeatReplyDocument.Order> orders) => new SeatReplyDocument { Request = "1-1", Why = "x", Orders = orders }.Bind(view);
    });

    private static void Learn(Player player, int mana, params ReadOnlySpan<SpellId> spells)
    {
        player.MagicControl.Spells.Clear();
        foreach (SpellId spell in spells)
        {
            player.MagicControl.Spells.Add(spell);
        }

        player.MagicControl.SetMana(mana);
        player.Leader!.SetCastingPoints(player.Leader.GetCastingPointsMax());
    }

    private static string WaitForNext(MainForm form, Rival rival, string previous)
    {
        RunUntilQuiet(form, () => rival.Status.Request is { } next && next != previous);
        return rival.Status.Request!;
    }

    private static ArmyHexSprite PutEnemy(StrategicMap map, int unitCount, int distance, bool isConcealed, PlayerId? player = null)
    {
        PlayerId owner = player ?? s_enemy;
        if (owner != PlayerId.Independent)
        {
            map.Players.SetDiplomaticRelation(s_seat, otherPlayer: owner, relation: DiplomaticRelation.War);
        }

        ArmyHexSprite enemy = new(null) { Holder = map };
        enemy.Army.SetPlayer(owner);
        for (int i = 0; i < unitCount; i++)
        {
            Assert.True(enemy.Army.AddUnit(isConcealed
                ? NewUnit(map, player: owner, isConcealed: true)
                : NewUnit(map, player: owner, isWanted: static unit => unit.UnitLevel == 4 && unit.MoveTypes.Contains(MoveTypes.Walking) && !unit.GetAbilityEnabled(AbilityId.Invisibility))));
        }

        MapCoordinate home = map.Players[s_seat].Leader!.Location;
        Put(map, sprite: enemy, place: map.MapContainer[home.MapLevel].Fields.ToArray()
            .Where(field => field.TryGetTerrain() == TerrainType.Grass && field.FindArmyHexSprite() is null && field.FindNoneTransparentHexSprite<Structure>() is null && enemy.Army.CanPlace(field.HexX, field.HexY, mapLevel: field.HexLevel)
                && !map.FoggedForPlayer(field.HexX, field.HexY, mapLevel: field.HexLevel, player: s_seat)
                && map.Players[s_seat].Armies.All(army => SeatScout.Distance(army.Location, second: field.MapCoordinate) > Math.Min(4, distance - 1)))
            .OrderBy(field => Math.Abs(SeatScout.Distance(field.MapCoordinate, second: home) - distance)).First().MapCoordinate);
        return enemy;
    }
}
