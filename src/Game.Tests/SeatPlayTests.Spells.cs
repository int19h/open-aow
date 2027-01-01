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
        Assert.Contains(rival.Status.View, line => line.StartsWith($"C{leader} ", comparisonType: StringComparison.Ordinal) && line.Contains(" prepares Summon Boar, ready in ", comparisonType: StringComparison.Ordinal));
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
        int unitCount = player.Armies.Sum(static army => army.Units.Count);
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{summon}}"}"""));
        _ = WaitForNext(form, rival: rival, previous: request);
        Assert.Equal([SeatOrderState.Done], rival.States);
        Assert.Equal(unitCount + 1, actual: player.Armies.Sum(static army => army.Units.Count));
        Assert.DoesNotContain(cast, collection: rival.Status.Offers);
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
        Assert.Equal("Vortex, Summon Mermaid", string.Join(", ", values: idle));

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
        Assert.Contains(Facts(Watch(map)), static line => line.StartsWith("Magic: mana 0, ", comparisonType: StringComparison.Ordinal) && line.Contains(" Too little mana yet for ", comparisonType: StringComparison.Ordinal) && line.EndsWith("Gold Rush 40, Lightning Storm 80.", comparisonType: StringComparison.Ordinal));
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

    // Gives one order while the player plays the seat.
    private static SeatProgress Carry(MainForm form, SeatScout scout, SeatOffer offer)
    {
        Assert.Null(offer.Refusal(scout, units: offer.Units));
        scout.MarkOrder();
        SeatProgress progress = offer.Start(scout, units: offer.Units);
        RunUntilQuiet(form, () => !scout.Player.IsBusy);
        return progress.State == SeatOrderState.Running ? offer.Continue(scout, units: offer.Units, isWanted: true) : progress;
    }

    private static ArmyHexSprite PutEnemy(StrategicMap map, int unitCount, int distance, bool isConcealed)
    {
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        ArmyHexSprite enemy = new(null) { Holder = map };
        enemy.Army.SetPlayer(s_enemy);
        for (int i = 0; i < unitCount; i++)
        {
            Assert.True(enemy.Army.AddUnit(isConcealed
                ? NewUnit(map, player: s_enemy, isConcealed: true)
                : NewUnit(map, player: s_enemy, isWanted: static unit => unit.UnitLevel == 4 && unit.MoveTypes.Contains(MoveTypes.Walking) && !unit.GetAbilityEnabled(AbilityId.Invisibility))));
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
