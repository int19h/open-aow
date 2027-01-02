using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>The works that the production window has for an own town and for another own place.</summary>
public sealed class SeatPlayWorkTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;

    [InstalledCreateFact]
    public Task ATownOffersItsWorksWithPriceAndDays() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        City town = CitiesOf(map).First(static city => city.Player == s_seat);
        string name = $"S{Watch(map).FindSite(PlaceOf(town))!.Number}";
        map.Players[s_seat].SetGems(1_000);

        // A wall of wood, and then one of stone.
        int cost = town.FortifyCost()!.Value;
        Assert.Contains($"Walls, in 2 days, for gold: {cost} wood {name}.wall", collection: Facts(Watch(map)));
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: Watch(map), offer: Offer(map, handle: $"{name}.wall")).State);
        Assert.Equal((1_000 - cost, true), (map.Players[s_seat].Gems, town.Production.Queue[0].Order is Fortify));
        Assert.Contains(Facts(Watch(map)), line => line.StartsWith($"{name} City ", comparisonType: StringComparison.Ordinal) && line.Contains(" Fortifying, 2 days left, pays ", comparisonType: StringComparison.Ordinal));

        // The stop brings the gold back, as the window of the town says.
        Assert.Contains($"Stop the work and get this gold back: {name}.stop {cost}", collection: Facts(Watch(map)));
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: Watch(map), offer: Offer(map, handle: $"{name}.stop")).State);
        Assert.Equal((1_000, 0), (map.Players[s_seat].Gems, town.Production.Queue.Count));
        town.SetWallType((int)WallType.Wood);
        Assert.Contains(Facts(Watch(map)), line => line.EndsWith($"{town.FortifyCost()} stone {name}.wall", comparisonType: StringComparison.Ordinal));
        town.SetWallType((int)WallType.Stone);
        Assert.DoesNotContain(Facts(Watch(map)), static line => line.StartsWith("Walls, ", comparisonType: StringComparison.Ordinal));

        // The upgrade, with a price that the seat cannot pay and with one that it can.
        map.Players[s_seat].SetGems(10);
        Assert.Contains($"Upgrade of a town, in 3 days, for gold. Then it can install the units of that level: Too dear now: 250 to level 2 {name}", collection: Facts(Watch(map)));
        Assert.DoesNotContain(View(map).Offers, static offer => offer is SeatUpgradeOffer);
        map.Players[s_seat].SetGems(1_000);
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: Watch(map), offer: Offer(map, handle: $"{name}.up")).State);
        Assert.Equal((750, true), (map.Players[s_seat].Gems, town.Production.Queue[0].Order is Upgrade));
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: Watch(map), offer: Offer(map, handle: $"{name}.stop")).State);

        // Plunder: the days and the gold of the rules, and the race likes the seat less at once.
        string loot = Assert.Single(Facts(Watch(map)), static line => line.StartsWith("Plunder a town, ", comparisonType: StringComparison.Ordinal));
        Assert.EndsWith($": {name}.loot {town.Income * 3}/{town.Size}", loot);
        int liking = map.Races.GetRace(town.Race).GetPlayerRelationValue(s_seat);
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: Watch(map), offer: Offer(map, handle: $"{name}.loot")).State);
        Assert.Equal((liking - 30, town.LootTime()), (map.Races.GetRace(town.Race).GetPlayerRelationValue(s_seat), town.Production.Settings.TurnsLeft));
    });

    [InstalledCreateFact]
    public Task ATownBuildsOnlyUnitsThatItHasInstalled() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        City town = CitiesOf(map).First(static city => city.Player == s_seat);
        string name = $"S{Watch(map).FindSite(PlaceOf(town))!.Number}";
        map.Players[s_seat].SetGems(1_000);
        town.SetUpgradeLevel(2);
        ProductionControl production = town.Production;
        int slot = Enumerable.Range(0, count: production.UnitProductions.Count).First(index => !production.UnitProductions[index].Researched);
        string build = $"{name}.{slot}", install = $"{name}.install.{slot}";
        string unitName = form.UI.Engine.GamePack.UnitResources[production.UnitProductions[slot].UnitIndex].GetUnitName();

        // The window has the button for the installation and none to build.
        Assert.Contains(Facts(Watch(map)), line => line.StartsWith("Install a unit for gold/days, so that the place can build it: ", comparisonType: StringComparison.Ordinal) && line.Contains($"{install} {unitName} {production.UnitResearchGold(slot)}/{production.UnitResearchTime(slot)}", comparisonType: StringComparison.Ordinal));
        Assert.DoesNotContain(View(map).Offers, offer => offer.Handle == build);
        SeatBuildOffer early = new(build, subject: name, place: PlaceOf(town), placeName: town.GetName(), slot: slot, unitIndex: production.UnitProductions[slot].UnitIndex, unitName: unitName);
        Assert.Equal(SeatText.UnitIsNotInstalled, actual: early.Refusal(Watch(map), units: []));
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: Watch(map), offer: Offer(map, handle: install)).State);
        Assert.Equal(1_000 - production.UnitResearchGold(slot), actual: map.Players[s_seat].Gems);
        production.Settings.TurnsLeft = 1;

        Press(form, button: ResumeButton);

        // The first reply is for the view from before these orders, and the second one ends the day.
        while (map.Day == 1)
        {
            rival.Send(form, reply: Reply(request, orders: EndReply));
            string previous = request;
            RunUntilQuiet(form, () =>
            {
                CloseNotices(form);
                return rival.Status.Request is { } next && next != previous;
            });
            request = rival.Status.Request!;
        }

        Assert.Equal((2, true), (map.Day, production.UnitProductions[slot].Researched));
        Assert.Contains(View(map).Offers, offer => offer.Handle == build && offer.Refusal(Watch(map), units: []) is null);
        Assert.DoesNotContain(View(map).Offers, offer => offer.Handle == install);

        // A town without any unit to build has no work either, and the list of what waits names it.
        production.ExecuteDeleteProductions();
        production.UnitProductions.Clear();
        Assert.Contains(Facts(Watch(map)), line => line.Contains($"Places that build units, with no work running: {install.Split('.')[0]}", comparisonType: StringComparison.Ordinal));
    });

    [InstalledCreateFact]
    public Task ATownTakesAnotherRace() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        City town = CitiesOf(map).First(static city => city.Player == s_seat), other = CitiesOf(map).First(city => city.Player == PlayerId.Player10 && city.Race != town.Race);
        Assert.DoesNotContain(View(map).Offers, static offer => offer is SeatMigrateOffer);

        // The race of an ally comes as well.
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: other.Player!.Value, relation: DiplomaticRelation.Alliance);
        string handle = $"S{Watch(map).FindSite(PlaceOf(town))!.Number}.migrate.{other.Race}";
        string line = Assert.Single(Facts(Watch(map)), static line => line.StartsWith("Bring another race into a town, ", comparisonType: StringComparison.Ordinal));
        Assert.Contains($"{handle} ", line);
        Assert.Matches($@"{System.Text.RegularExpressions.Regex.Escape(handle)} \w+ {town.MigrationTime(other.Race)}\b", line);
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: Watch(map), offer: Offer(map, handle: handle)).State);
        Assert.Equal(new Migrate(other.Race), actual: town.Production.Queue[0].Order);
    });

    [InstalledCreateFact]
    public Task AStrongArmyBurnsItsPlaceAndABuilderRaisesItAgain() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players[s_seat].SetGems(1_000);
        PlayerStructure mine = Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<Mine>().First();
        GiveSite(map, site: mine, player: s_seat);
        SeatScout scout = Watch(map);
        string place = $"P{scout.FindSite(PlaceOf(mine))!.Number}";
        Assert.DoesNotContain(View(map).Offers, static offer => offer is SeatRazeOffer);
        ArmyHexSprite leaders = map.Players[s_seat].Leader!.ArmyOwner!.FindArmyHexSprite()!;
        Put(map, sprite: leaders, place: PlaceOf(mine));
        Assert.Contains(Facts(scout), line => line.StartsWith("Burn a place down today for no gold", comparisonType: StringComparison.Ordinal) && line.Contains($"{place}.raze", comparisonType: StringComparison.Ordinal));
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: scout, offer: Offer(map, handle: $"{place}.raze")).State);
        Assert.True(mine.IsRazed);
        Assert.DoesNotContain(View(map).Offers, static offer => offer is SeatRebuildOffer);

        // A unit that builds is used up. Another army with one reads the way to the place.
        Unit builder = NewUnit(map, player: s_seat, isWanted: static unit => unit.GetAbilityEnabled(AbilityId.Construct));
        Assert.True(leaders.Army.AddUnit(builder));
        scout.Observe();
        string army = SeatGroup.Of(leaders.Army).Name, handle = $"{army}.rebuild.{place}";
        (int cost, int days) = mine.RebuildInfo;
        Assert.Contains($"Rebuild a razed place for gold/days, the unit that does it is used up: {handle} {mine.GetName()} {cost}/{days} by unit {leaders.Army.Units.IndexOf(builder)}", collection: Facts(scout));
        SeatOffer rebuild = Offer(map, handle: handle);
        Assert.Equal(builder.UnitId, actual: rebuild.LeavingUnit);
        int gold = map.Players[s_seat].Gems;
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: scout, offer: rebuild).State);
        Assert.Equal((s_seat, gold - cost, false), (mine.BuildingPlayer, map.Players[s_seat].Gems, leaders.Army.Units.Contains(builder)));
    });

    [InstalledCreateFact]
    public Task AGuildBuildsAndInstallsToo() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players[s_seat].SetGems(1_000);
        ProductionPlace guild = Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<BuildersGuild>().First(static place => place.Player == PlayerId.Independent);
        GiveSite(map, site: guild, player: s_seat);
        string name = $"P{Watch(map).FindSite(PlaceOf(guild))!.Number}";
        Assert.Contains(Facts(Watch(map)), line => line.Contains($"{name} {guild.GetName()} ", comparisonType: StringComparison.Ordinal) && line.Contains($" idle, pays {guild.GetIncome()} gold", comparisonType: StringComparison.Ordinal) && line.Contains($": {name}.0 ", comparisonType: StringComparison.Ordinal));
        Assert.Contains(View(map).Offers, offer => offer is SeatInstallOffer && offer.Subject == name);
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: Watch(map), offer: Offer(map, handle: $"{name}.0")).State);
        Assert.Equal(new ProduceUnit(0, GroupId: 0), actual: guild.ProductionControl.Queue[0].Order);
    });

    private static SeatView View(StrategicMap map) => SeatView.Read(Watch(map), play: 1, decision: 1);

    private static SeatOffer Offer(StrategicMap map, string handle) => Assert.Single(View(map).Offers, offer => offer.Handle == handle);
}
