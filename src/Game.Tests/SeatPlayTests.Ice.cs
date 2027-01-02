using System.Globalization;
using System.Text.RegularExpressions;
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

/// <summary>Ice under the armies of a seat: what melts and when, who is lost, and how a way over it is planned.</summary>
public sealed class SeatPlayIceTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_enemy = PlayerId.Player10;

    /// <summary>
    /// The rule that each word of the seat about magic ice rests on: ice that the seat made on a day is there at the end of
    /// its next turn, and the turn after that melts it at the earliest. Who neither swims nor flies is lost then.
    /// </summary>
    [InstalledCreateFact]
    public Task MagicIceMeltsAtTheSecondTurnOfItsMakerAndDrownsWhoWalks() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        MapCoordinate[] lake = Lake(map, count: 2);
        Unit walker = NewUnit(map, player: s_seat, isWanted: static unit => !unit.ValidTerrain(terrainType: TerrainType.Water.ToOriginal(), overlayType: MovementTables.FirstOverlay));
        Unit flier = NewUnit(map, player: s_seat, isWanted: static unit => unit.GetAbilityEnabled(AbilityId.Flying) && !unit.IsTransporter());
        Unit swimmer = NewUnit(map, player: s_seat, isWanted: static unit => unit.GetAbilityEnabled(AbilityId.Swimming));
        Freeze(map, places: lake, days: 2, caster: s_seat);
        ArmyHexSprite sprite = Raise(map, units: [walker, flier, swimmer], place: lake[0]);
        Army army = sprite.Army;
        request = EndTurn(form, rival: rival, request: request);
        Assert.Equal((2, 3, TerrainType.Ice), (map.Day, army.Units.Count, TerrainAt(map, place: lake[0])));
        _ = EndTurn(form, rival: rival, request: request);
        Assert.Equal((3, TerrainType.Water), (map.Day, TerrainAt(map, place: lake[0])));
        Assert.Equal(new Troop[] { flier, swimmer }, actual: army.Units);
        Assert.True(walker.HasLeftGame);
    });

    /// <summary>A way of two days over ice that the seat made is sure.</summary>
    [InstalledCreateFact]
    public Task AWayOfTwoDaysOverOwnIceLosesNobody() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (MapCoordinate shore, MapCoordinate[] row, PlayerStructure site) = Strait(map, width: 10);
        MapCoordinate end = PlaceOf(site);
        Army army = Raise(map, units: [NewWalker(map), NewWalker(map)], place: shore).Army;
        Freeze(map, places: row, days: 2, caster: s_seat);
        request = Wake(form, rival: rival, request: request);
        string name = SeatGroup.Of(army).Name, go = WayOf(rival, army: name, site: site);
        Assert.Matches($@"^{Regex.Escape(go)} .*day 2, tonight \d+,\d+,0, on magic ice that can melt on day 3", LineOf(rival, start: go));
        request = EndTurn(form, rival: rival, request: request, orders: $$"""{"offer":"{{go}}"},""");
        Assert.Equal((2, TerrainType.Ice), (map.Day, TerrainAt(map, place: army.Location)));
        Assert.StartsWith($"{name} {SeatView.PlaceText(army.Location)} on magic ice that can melt on day 3. All units drown then. 0 ", LineOf(rival, start: name));

        // The load keeps the day, and the group goes on with its way.
        string save = SaveAs(form, rival: rival, name: "ice.oasg");
        Load(form, save: save);
        form.SeatWatch!.Play!.Resume();
        map = form.UI.Engine.StrategicMap;
        request = WaitForNext(form, rival: rival, previous: request);
        Assert.Contains(" on magic ice that can melt on day 3. All units drown then. 0 ", LineOf(rival, start: name));
        _ = EndTurn(form, rival: rival, request: request);
        army = Assert.Single(map.Players[s_seat].Armies, army => SeatGroup.Of(army).Name == name);
        Assert.Equal((3, 2), (map.Day, army.Units.Count));
        Assert.True(SeatScout.Distance(army.Location, second: end) <= 1);
        Assert.Equal(TerrainType.Water, actual: TerrainAt(map, place: row[0]));
    });

    /// <summary>A way of three days is not. It has the reason and the day, and only its own word starts it.</summary>
    [InstalledCreateFact]
    public Task AWayOfThreeDaysOverOwnIceNeedsItsOwnWord() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (MapCoordinate shore, MapCoordinate[] row, PlayerStructure site) = Strait(map, width: 16);
        Army army = Raise(map, units: [NewWalker(map), NewUnit(map, player: s_seat, isWanted: static unit => unit.GetAbilityEnabled(AbilityId.Flying) && !unit.IsTransporter())], place: shore).Army;
        Freeze(map, places: row, days: 2, caster: s_seat);
        request = Wake(form, rival: rival, request: request);
        string name = SeatGroup.Of(army).Name, go = WayOf(rival, army: name, site: site);
        Assert.EndsWith(".risk", go);
        Assert.Matches(@"\. The way ends day 2 at \d+,\d+,0 on magic ice that can melt on day 3\. Units 1 drown then\.$", LineOf(rival, start: go));
        Assert.DoesNotContain(rival.Status.Offers, offer => offer.StartsWith($"{name}.take.", comparisonType: StringComparison.Ordinal) && !offer.EndsWith(".risk", comparisonType: StringComparison.Ordinal));

        // The same order without the word is refused.
        SeatScout scout = Watch(map);
        SeatUnit[] units = [.. SeatGroup.Of(army).Units];
        SeatSite known = scout.FindSite(PlaceOf(site))!;
        SeatTarget target = new("a place", Place: known.Place, Site: known.Number, IsOwnerKnown: known.IsOwnerKnown, Owner: known.Owner);
        Assert.Contains(" on magic ice", new SeatGoOffer("go", subject: name, target: target, units: units).Refusal(scout, units: units));
        Assert.Contains(" on magic ice", new SeatGoalOffer("take", subject: name, goal: SeatGoalKind.Take, target: target, unitCount: 0, units: units).Refusal(scout, units: units));
        Assert.Null(new SeatGoOffer("go", subject: name, target: target, units: units, takesIceRisk: true).Refusal(scout, units: units));

        // With the word they go, and the ice melts under them.
        request = EndTurn(form, rival: rival, request: request, orders: $$"""{"offer":"{{go}}"},""");
        Troop walker = army.Units[1];
        _ = EndTurn(form, rival: rival, request: request);
        Assert.Equal((3, 1, true), (map.Day, army.Units.Count, walker.HasLeftGame));
    });

    /// <summary>A unit that freezes the water brings its stack over any water. After its death the last ice has its day.</summary>
    [InstalledCreateFact]
    public Task APathOfFrostIsABridgeThatLastsTwoDaysLonger() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (MapCoordinate shore, _, _) = Strait(map, width: 20);
        Unit maker = NewUnit(map, player: s_seat, isWanted: static unit => unit.GetAbilityEnabled(AbilityId.PathOfFrost) && !unit.IsTransporter());
        Unit walker = NewWalker(map);
        Army army = Raise(map, units: [walker, maker], place: shore).Army;
        request = Wake(form, rival: rival, request: request);
        string name = SeatGroup.Of(army).Name;
        string go = rival.Status.View.First(line => line.StartsWith($"{name}.go.P", comparisonType: StringComparison.Ordinal) && line.Contains($", over the ice that {maker.GetName()} makes", comparisonType: StringComparison.Ordinal)).Split(' ')[0];
        request = EndTurn(form, rival: rival, request: request, orders: $$"""{"offer":"{{go}}"},""");
        while (TerrainAt(map, place: army.Location) != TerrainType.Ice)
        {
            Assert.True(map.Day < 5);
            request = EndTurn(form, rival: rival, request: request);
        }

        Assert.Equal(2, actual: army.Units.Count);
        string line = LineOf(rival, start: name);
        Assert.Contains($" on magic ice, safe while {maker.GetName()} lives, else it can melt on day ", line);

        maker.Killed();
        request = Wake(form, rival: rival, request: request);
        line = LineOf(rival, start: name);
        int day = int.Parse(Regex.Match(line, pattern: @" on magic ice that can melt on day (\d+)\. All units drown then\. ").Groups[1].ValueSpan, provider: CultureInfo.InvariantCulture);
        Assert.True(day > map.Day, userMessage: line);
        while (map.Day < day - 1)
        {
            request = EndTurn(form, rival: rival, request: request);
            Assert.False(walker.HasLeftGame);
        }

        _ = EndTurn(form, rival: rival, request: request);
        Assert.Equal((day, true), (map.Day, walker.HasLeftGame));
    });

    /// <summary>Below the surface an army holds the ice under it. The game keeps a field as it is when the army cannot stand on the other ground.</summary>
    [InstalledCreateFact]
    public Task IceBelowTheSurfaceStaysUnderAnArmy() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        MapField field = map.MapContainer[1].Fields.ToArray().First(field => field.TryGetTerrain() == TerrainType.UndergroundWater && field.FindArmyHexSprite() is null && field.OverlayType.ToOriginal() == MovementTables.FirstOverlay);
        Freeze(map, places: [field.MapCoordinate], days: 2, caster: s_seat);
        Unit walker = NewWalker(map);
        string name = SeatGroup.Of(Raise(map, units: [walker], place: field.MapCoordinate).Army).Name;
        request = Wake(form, rival: rival, request: request);
        Assert.Contains(" on magic ice, it does not melt under an army down here. 0 ", LineOf(rival, start: name));
        for (int i = 0; i < 3; i++)
        {
            request = EndTurn(form, rival: rival, request: request);
        }

        Assert.Equal((4, false, TerrainType.UndergroundIce), (map.Day, walker.HasLeftGame, field.TryGetTerrain()));
    });

    /// <summary>A storm of fire melts natural and magic ice at once, and who walks there is lost. The offer says so.</summary>
    [InstalledCreateFact]
    public Task AStormOfFireMeltsTheIceUnderAnArmy() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[s_seat];
        Leader leader = player.Leader!;
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        typeof(Spell).GetProperty(nameof(Spell.BaseManaCost))!.SetValue(map.Engine.GamePack.SpellControl[SpellId.FireStorm], value: 4);
        MapCoordinate place = map.MapContainer[0].Fields.ToArray().Where(field => IsFree(map, field: field, terrain: TerrainType.Grass) && !map.FoggedForPlayer(field.HexX, field.HexY, mapLevel: 0, player: s_seat))
            .Select(static field => field.MapCoordinate).Where(field => player.Armies.All(army => SeatScout.Distance(army.Location, second: field) > 4)).MinBy(field => SeatScout.Distance(field, second: leader.Location));
        foreach (bool isMagic in (bool[])[false, true])
        {
            _ = map.ChangeTerrain(null, place.X, place.Y, mapLevel: 0, radius: 0, terrainType: TerrainType.Ice);
            if (isMagic)
            {
                Freeze(map, places: [place], days: 2, caster: s_enemy);
            }

            Unit walker = Strong(static unit => !unit.ValidTerrain(terrainType: TerrainType.Water.ToOriginal(), overlayType: MovementTables.FirstOverlay));
            Unit flier = Strong(static unit => unit.GetAbilityEnabled(AbilityId.Flying));
            Unit swimmer = Strong(static unit => unit.GetAbilityEnabled(AbilityId.Swimming));
            _ = Raise(map, units: [walker, flier, swimmer], place: place, player: s_enemy);
            player.MagicControl.Spells.Clear();
            player.MagicControl.Spells.Add(SpellId.FireStorm);
            player.MagicControl.SetMana(1_000);
            leader.SetCastingPoints(leader.GetCastingPointsMax());
            SeatScout scout = Watch(map);
            SeatView view = SeatView.Read(scout, play: 1, decision: 1);
            SeatCastOffer offer = Assert.Single(view.Offers.OfType<SeatCastOffer>());
            Assert.Contains(", the ice there melts and 1 of 3 units drown unless another one carries them: ", Assert.Single(view.Lines, line => line.StartsWith($"{offer.Handle} ", comparisonType: StringComparison.Ordinal)));
            Assert.Contains(view.Lines, line => line.StartsWith('E') && line.Contains($" {SeatView.PlaceText(place)} on {(isMagic ? "magic" : "natural")} ice, seen now", comparisonType: StringComparison.Ordinal));
            Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: scout, offer: offer).State);
            Assert.Equal((TerrainType.Water, true, false, false), (TerrainAt(map, place: place), walker.HasLeftGame, flier.HasLeftGame, swimmer.HasLeftGame));
            flier.Killed();
            swimmer.Killed();
        }

        Unit Strong(Predicate<Unit> isWanted)
        {
            Unit unit = NewUnit(map, player: s_enemy, isWanted: unit => unit.UnitLevel >= 2 && !unit.IsTransporter() && !unit.GetAbilityEnabled(AbilityId.Invisibility) && isWanted(unit));
            unit.SetHitPoints((sbyte)unit.Hits);
            return unit;
        }
    });

    /// <summary>The days of somebody else's ice and the roll of an own spell stay unknown. A stop on ice of unknown age needs its own word.</summary>
    [InstalledCreateFact]
    public Task TheDaysOfIceThatNobodyShowsStayUnknown() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (MapCoordinate shore, MapCoordinate[] row, _) = Strait(map, width: 10);
        map.SetFogEnabled(false);
        string name = SeatGroup.Of(Raise(map, units: [NewWalker(map), NewWalker(map)], place: shore).Army).Name;
        foreach (PlayerId caster in (PlayerId[])[s_enemy, s_seat])
        {
            string[][] facts = [.. Enumerable.Range(2, count: 3).Select(days =>
            {
                Melt(map, places: row);
                SeatScout scout = Watch(map);
                Freeze(map, places: row, days: days, caster: caster);
                return Facts(scout);
            })];
            Assert.Equal(facts[0], actual: facts[1]);
            Assert.Equal(facts[0], actual: facts[2]);
            Assert.Contains(facts[0], line => line.StartsWith($"{name}.go.P", comparisonType: StringComparison.Ordinal) && (caster == s_seat
                ? line.Contains(", over magic ice that can melt on day 3", comparisonType: StringComparison.Ordinal)
                : line.Contains(".risk ", comparisonType: StringComparison.Ordinal) && line.Contains("The way ends day 1 at ", comparisonType: StringComparison.Ordinal) && line.EndsWith(" on magic ice of unknown age that can melt tonight. All units drown then.", comparisonType: StringComparison.Ordinal)));
        }

        // The danger of the leader comes before all enemies, and the text explains magic ice once.
        string[] dry = Facts(Watch(map));
        Put(map, sprite: map.Players[s_seat].Leader!.ArmyOwner!.FindArmyHexSprite()!, place: row[0]);
        string[] wet = Facts(Watch(map));
        Assert.StartsWith("Danger for your leader: on magic ice", wet.First(static line => line.StartsWith("Danger ", comparisonType: StringComparison.Ordinal)));
        Assert.DoesNotContain(dry, static line => line.StartsWith("Danger for your leader: on", comparisonType: StringComparison.Ordinal));
        Assert.Single(wet, expected: SeatText.IceLegend);
    });

    /// <summary>Who attacks from ice can end the day there, when nobody wins. That needs the word, and a field of land beside the place makes it sure.</summary>
    [InstalledCreateFact]
    public Task AnAttackFromIceNeedsTheWordAndOneFromLandDoesNot() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (MapCoordinate shore, MapCoordinate[] row, PlayerStructure site) = Strait(map, width: 3);
        map.SetFogEnabled(false);
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        GiveSite(map, site: site, player: s_enemy);
        _ = Raise(map, units: [NewUnit(map, player: s_enemy, isConcealed: false)], place: PlaceOf(site), player: s_enemy);
        Army army = Raise(map, units: [NewWalker(map)], place: shore).Army;
        string name = SeatGroup.Of(army).Name;
        foreach (MapCoordinate place in FieldsAround(site))
        {
            _ = map.ChangeTerrain(null, place.X, place.Y, mapLevel: 0, radius: 0, terrainType: TerrainType.Water);
            Freeze(map, places: [place], days: 2, caster: s_enemy);
        }

        Freeze(map, places: row, days: 2, caster: s_enemy);
        SeatScout scout = Watch(map);
        int number = scout.FindSite(PlaceOf(site))!.Number;
        string[] facts = Facts(scout);
        Assert.Contains(facts, line => line.StartsWith($"{name}.attack.", comparisonType: StringComparison.Ordinal) && line.Contains(".risk today, ", comparisonType: StringComparison.Ordinal)
            && line.EndsWith(" on magic ice of unknown age that can melt tonight. All units drown then.", comparisonType: StringComparison.Ordinal) && line.Contains(". Units that do not get in end day 1 at ", comparisonType: StringComparison.Ordinal));
        Assert.Contains(facts, line => line.StartsWith($"{name}.take.P{number}.risk: ", comparisonType: StringComparison.Ordinal));
        Assert.DoesNotContain(facts, line => line.StartsWith($"{name}.take.P{number}: ", comparisonType: StringComparison.Ordinal));
        SeatAttackOffer attack = Assert.Single(View().Offers.OfType<SeatAttackOffer>(), offer => offer.Subject == name);
        Assert.Contains("do not get in", new SeatAttackOffer(attack.Handle, subject: name, prey: attack.Prey, units: attack.Units).Refusal(scout, units: attack.Units));

        // From a field of land beside the place they fight without the word, also when another field is nearer.
        MapCoordinate coast = FieldsAround(site).First(field => SeatScout.Distance(field, second: shore) == FieldsAround(site).Min(other => SeatScout.Distance(other, second: shore)) + 1);
        map.ClearTerrain(coast.X, coast.Y, mapLevel: 0, radius: 0, terrainType: null);
        _ = map.ChangeTerrain(null, coast.X, coast.Y, mapLevel: 0, radius: 0, terrainType: TerrainType.Grass);
        facts = Facts(Watch(map));
        Assert.Contains(facts, line => line.StartsWith($"{name}.attack.", comparisonType: StringComparison.Ordinal) && !line.Contains(".risk", comparisonType: StringComparison.Ordinal));
        Assert.Contains(facts, line => line.StartsWith($"{name}.take.P{number}: ", comparisonType: StringComparison.Ordinal) && line.EndsWith($" {site.GetName()} ", comparisonType: StringComparison.Ordinal));

        // A way beside the place goes past the fields of ice there and is not over before the land.
        scout = Watch(map);
        ArmyHexSprite sprite = army.FindArmyHexSprite()!;
        SeatGoOffer go = Assert.Single(View().Offers.OfType<SeatGoOffer>(), offer => offer.Subject == name && offer.Target.Site == number);
        SeatProgress progress = Carry(form, scout: scout, offer: go);
        while (progress.State == SeatOrderState.Running)
        {
            RunUntilQuiet(form, () => !scout.Player.IsBusy);
            progress = go.Continue(scout, units: go.Units, isWanted: true);
        }

        Assert.Equal(SeatOrderState.Done, actual: progress.State);
        Assert.Equal(coast, actual: army.Location);
        Put(map, sprite: sprite, place: shore);

        // With less movement today the units wait on the shore. From the ice they go back to it for the night, and without
        // the movement for that they have no safe night.
        army.Units[0].MovePoints = 20;
        facts = Facts(Watch(map));
        Assert.Contains(facts, line => line.StartsWith($"{name}.take.P{number}: ", comparisonType: StringComparison.Ordinal));
        Put(map, sprite: army.FindArmyHexSprite()!, place: row[0]);
        army.Units[0].MovePoints = 10;
        facts = Facts(Watch(map));
        Assert.Contains(facts, line => line.StartsWith($"{name}.go.P{number} ", comparisonType: StringComparison.Ordinal) && line.Contains($" day 2, tonight {SeatView.PlaceText(shore)}", comparisonType: StringComparison.Ordinal));
        Assert.Contains(facts, line => line.StartsWith($"{name}.take.P{number}: ", comparisonType: StringComparison.Ordinal));
        army.Units[0].MovePoints = 3;
        facts = Facts(Watch(map));
        Assert.DoesNotContain(facts, line => line.StartsWith($"{name}.attack.", comparisonType: StringComparison.Ordinal));
        Assert.Contains(facts, line => line.StartsWith($"{name}.take.P{number}.risk: ", comparisonType: StringComparison.Ordinal));
        Assert.DoesNotContain(facts, line => line.StartsWith($"{name}.take.P{number}: ", comparisonType: StringComparison.Ordinal));

        SeatView View() => SeatView.Read(scout, play: 1, decision: 1);
    });

    /// <summary>A talk ends beside the talkers when they do not join, so from ice it needs the word as well.</summary>
    [InstalledCreateFact]
    public Task ATalkFromIceNeedsTheWord() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (MapCoordinate shore, MapCoordinate[] row, PlayerStructure site) = Strait(map, width: 4);
        map.SetFogEnabled(false);
        map.Players[s_seat].SetGems(10_000);
        for (int race = 0; race < map.Races.Count; race++)
        {
            map.Races.GetRace(race).SetPlayerRelationValue(s_seat, relationValue: 90);
        }

        MapCoordinate camp = new(site.HexX, Y: site.HexY - 1, MapLevel: 0);
        _ = Raise(map, units: [NewUnit(map, player: PlayerId.Independent, isWanted: static unit => unit.GetRace() is not null && unit.MoveTypes == MoveTypes.Walking && !unit.GetAbilityEnabled(AbilityId.GrassConcealment) && !unit.GetAbilityEnabled(AbilityId.Invisibility))], place: camp, player: PlayerId.Independent);
        string name = SeatGroup.Of(Raise(map, units: [NewWalker(map)], place: shore).Army).Name;
        Freeze(map, places: row, days: 2, caster: s_enemy);
        SeatScout scout = Watch(map);
        SeatTalkOffer talk = Assert.Single(SeatView.Read(scout, play: 1, decision: 1).Offers.OfType<SeatTalkOffer>(), offer => offer.Subject == name);
        Assert.EndsWith(".risk", talk.Handle);
        Assert.Contains(Facts(scout), line => line.StartsWith($"{talk.Handle} today, ", comparisonType: StringComparison.Ordinal) && line.Contains(". Units that do not get in end day 1 at ", comparisonType: StringComparison.Ordinal));
        Assert.Contains("do not get in", new SeatTalkOffer(talk.Handle, subject: name, parley: talk.Parley, units: talk.Units).Refusal(scout, units: talk.Units));
        Assert.Null(talk.Refusal(scout, units: talk.Units));
    });

    /// <summary>The line of a town, the line of an army, the order and the goal at the end of the turn take the same way.</summary>
    [InstalledCreateFact]
    public Task AWayAroundTheIceIsTheSameForTheTownTheArmyAndTheOrder() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (MapCoordinate shore, MapCoordinate[] row, PlayerStructure site) = Strait(map, width: 14, isTown: true);
        map.SetFogEnabled(false);
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        GiveSite(map, site: site, player: s_enemy);
        _ = Raise(map, units: [NewUnit(map, player: s_enemy, isConcealed: false)], place: PlaceOf(site), player: s_enemy);
        Army army = Raise(map, units: [NewWalker(map)], place: shore).Army;
        string name = SeatGroup.Of(army).Name;
        Freeze(map, places: row, days: 2, caster: s_enemy);
        request = Wake(form, rival: rival, request: request);
        Assert.Equal([".risk"], HandleEnds());

        // A row of land beside the ice, a little longer than the ice.
        foreach (MapCoordinate place in row.Append(new MapCoordinate(shore.X, Y: shore.Y + 1, MapLevel: 0)).Append(new MapCoordinate(shore.X, Y: shore.Y - 1, MapLevel: 0)).Append(new MapCoordinate(shore.X, Y: site.HexY - 1, MapLevel: 0)))
        {
            foreach (int column in (int[])[-2, -1])
            {
                if (column == -2 || place.Y == shore.Y + 1 || place.Y == shore.Y - 1 || place.Y == site.HexY - 1)
                {
                    map.ClearTerrain(place.X + column, place.Y, mapLevel: 0, radius: 0, terrainType: null);
                    _ = map.ChangeTerrain(null, place.X + column, place.Y, mapLevel: 0, radius: 0, terrainType: TerrainType.Grass);
                }
            }
        }

        request = Wake(form, rival: rival, request: request);
        Assert.Equal([""], HandleEnds());

        // The end of the turn walks the same way, and the goal goes on.
        _ = EndTurn(form, rival: rival, request: request, orders: $$"""{"offer":"{{name}}.take.{{Number()}}"},""");
        Assert.Equal((2, shore.X - 2, TerrainType.Grass), (map.Day, army.Location.X, TerrainAt(map, place: army.Location)));
        Assert.True(army.Location.Y > shore.Y + 2);
        Assert.Contains($"{name}.stop", collection: rival.Status.Offers);

        string Number() => Assert.Single(rival.Status.View, line => line.StartsWith('P') && line.Contains($" {SeatView.PlaceText(PlaceOf(site))}", comparisonType: StringComparison.Ordinal)).Split(' ')[0];

        // The ends of the handles for the goal to take the town, in all lines and offers.
        string[] HandleEnds()
        {
            Regex handle = new(@$"\b{name}\.take\.{Number()}(\.risk)?(?=[ :,]|$)");
            Assert.Contains(rival.Status.View, line => line.StartsWith($"{Number()} ", comparisonType: StringComparison.Ordinal) && handle.IsMatch(line));
            Assert.Contains(rival.Status.View, line => !line.StartsWith('P') && handle.IsMatch(line));
            return [.. rival.Status.View.Concat(rival.Status.Offers).SelectMany(line => handle.Matches(line)).Select(static match => match.Groups[1].Value).Distinct()];
        }
    });

    /// <summary>
    /// The straight way over the ice is the cheapest one and too long for the time that the ice is sure. A longer way goes
    /// over land to a narrow place, and no night of it is on the ice. The view offers both, because the straight one is sooner.
    /// </summary>
    [InstalledCreateFact]
    public Task ALongerWayWithoutANightOnTheIceHasThePlainWord() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (MapCoordinate shore, MapCoordinate[] row, PlayerStructure site) = Strait(map, width: 15, isTown: true);
        Army army = Raise(map, units: [NewWalker(map), NewWalker(map)], place: shore).Army;
        Freeze(map, places: row, days: 4, caster: s_seat);
        _ = PlantBank(map, shore: shore, row: row, caster: s_seat);
        request = Wake(form, rival: rival, request: request);
        string name = SeatGroup.Of(army).Name, number = Assert.Single(rival.Status.View, line => line.StartsWith('P') && line.Contains($" {SeatView.PlaceText(PlaceOf(site))}", comparisonType: StringComparison.Ordinal)).Split(' ')[0];
        string go = $"{name}.go.{number}", take = $"{name}.take.{number}";
        Assert.Matches(@" day 4, tonight \d+,\d+,0, over magic ice that can melt on day 3, unseen \d+$", LineOf(rival, start: go));
        Assert.Matches(@" day 3, .*\. The way ends day 2 at \d+,\d+,0 on magic ice that can melt on day 3\. All units drown then\.$", LineOf(rival, start: $"{go}.risk"));
        Assert.Matches($@" {Regex.Escape(take)} day 4[^;]*; {Regex.Escape(take)}\.risk day 3, a night on ice that can melt", LineOf(rival, start: number));
        Assert.Contains($"{take}, {take}.risk (there on day 3 and not on day 4. The way ends day 2 at ", Assert.Single(rival.Status.View, line => line.StartsWith($"goals to choose {name}.", comparisonType: StringComparison.Ordinal)));
        Assert.Equal(["", ".risk"], rival.Status.Offers.Where(offer => offer.StartsWith(take, comparisonType: StringComparison.Ordinal)).Select(offer => offer[take.Length..]));

        // The end of the turn walks the longer way.
        _ = EndTurn(form, rival: rival, request: request, orders: $$"""{"offer":"{{go}}"},""");
        Assert.Equal((2, 2, TerrainType.Grass), (map.Day, army.Units.Count, TerrainAt(map, place: army.Location)));
        Assert.Contains(" day 4, tonight ", LineOf(rival, start: go));
    });

    /// <summary>
    /// Nobody knows how long the ice of somebody else holds. The units get to a narrow place with movement left for the
    /// first field of ice, so only a night on the shore before it makes the way safe. The straight way is no sooner.
    /// </summary>
    [InstalledCreateFact]
    public Task UnitsWaitOnTheShoreForADayThatIsLongEnoughForTheIce() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (MapCoordinate shore, MapCoordinate[] row, PlayerStructure site) = Strait(map, width: 7);
        Army army = Raise(map, units: [NewWalker(map)], place: shore).Army;
        Freeze(map, places: row, days: 4, caster: s_enemy);
        MapCoordinate end = PlantBank(map, shore: shore, row: row, caster: s_enemy);
        request = Wake(form, rival: rival, request: request);
        string go = WayOf(rival, army: SeatGroup.Of(army).Name, site: site);
        Assert.Contains($" day 2, tonight {SeatView.PlaceText(end)}, over magic ice of unknown age that can melt tonight", LineOf(rival, start: go));
        request = EndTurn(form, rival: rival, request: request, orders: $$"""{"offer":"{{go}}"},""");
        Assert.Equal((2, end), (map.Day, army.Location));
        _ = EndTurn(form, rival: rival, request: request);
        Assert.Equal((3, 1, 1), (map.Day, army.Units.Count, SeatScout.Distance(army.Location, second: PlaceOf(site))));
    });

    /// <summary>Land beside a row of ice, two fields away and as long as the row but for four fields of ice at its end.</summary>
    /// <returns>The last field of the land before the four.</returns>
    private static MapCoordinate PlantBank(StrategicMap map, MapCoordinate shore, MapCoordinate[] row, PlayerId caster)
    {
        MapCoordinate[] bank = [.. row.Select(static place => place with { X = place.X - 2 })];
        Plant(map, places: [.. bank[..^4], .. new[] { shore.Y, row[^1].Y + 1 }.SelectMany(y => new[] { new MapCoordinate(shore.X - 2, Y: y, MapLevel: 0), new MapCoordinate(shore.X - 1, Y: y, MapLevel: 0) })]);
        Freeze(map, places: bank[^4..], days: 4, caster: caster);
        return bank[^5];
    }

    private static void Plant(StrategicMap map, IReadOnlyList<MapCoordinate> places)
    {
        foreach (MapCoordinate place in places)
        {
            map.ClearTerrain(place.X, place.Y, mapLevel: 0, radius: 0, terrainType: null);
            _ = map.ChangeTerrain(null, place.X, place.Y, mapLevel: 0, radius: 0, terrainType: TerrainType.Grass);
        }
    }

    private static IEnumerable<MapCoordinate> FieldsAround(PlayerStructure site) => Enumerable.Range(1, count: HexGeometry.NeighborCount)
        .Select(number => HexGeometry.CenterHexNumberToHex(site.HexX, site.HexY, hexNumber: number)).Select(static field => new MapCoordinate(field.X, Y: field.Y, MapLevel: 0));

    /// <summary>The spell that freezes water says which land it joins and how long the way is sure. The group that waits there goes over it.</summary>
    [InstalledCreateFact]
    public Task FreezeWaterIsOfferedAsABridge() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[s_seat];
        Leader leader = player.Leader!;
        (MapCoordinate shore, MapCoordinate[] row, _) = Strait(map, width: 2);
        Army army = leader.ArmyOwner!;
        Put(map, sprite: army.FindArmyHexSprite()!, place: shore);
        typeof(Spell).GetProperty(nameof(Spell.BaseManaCost))!.SetValue(map.Engine.GamePack.SpellControl[SpellId.FreezeWater], value: 4);
        player.MagicControl.Spells.Clear();
        player.MagicControl.Spells.Add(SpellId.FreezeWater);
        player.MagicControl.SetMana(1_000);
        leader.SetCastingPoints(leader.GetCastingPointsMax());
        request = Wake(form, rival: rival, request: request);
        string name = SeatGroup.Of(army).Name, cast = $"C{leader.UnitId}.{SpellId.FreezeWater.Value}.{name}";
        Assert.Matches($@"^{Regex.Escape(cast)} Freeze Water on the water at \d+,\d+,0, so that {name} gets to the land at \d+,\d+,0( and P\d+ .+ behind it)?, 4 mana, a sure way to the end of day 2: ", LineOf(rival, start: cast));
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{cast}}"}"""));
        request = WaitForNext(form, rival: rival, previous: request);
        Assert.Equal([SeatOrderState.Done], rival.States);
        string go = Assert.Single(rival.Status.View, line => line.StartsWith($"{name}.go.P", comparisonType: StringComparison.Ordinal) && line.Contains(", over magic ice that can melt on day 3", comparisonType: StringComparison.Ordinal)).Split(' ')[0];
        int unitCount = army.Units.Count;
        request = EndTurn(form, rival: rival, request: request, orders: $$"""{"offer":"{{go}}"},""");
        request = EndTurn(form, rival: rival, request: request);
        Assert.Equal(unitCount, actual: army.Units.Count);
        Assert.NotEqual(TerrainType.Ice, actual: TerrainAt(map, place: army.Location));
        Assert.NotEqual(shore, actual: army.Location);
    });

    // A turn of the seat without an order. The first reply can be for a view from before the test changed the map.
    private static string EndTurn(MainForm form, Rival rival, string request, string orders = "")
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        int day = map.Day;
        string current = request;
        while (map.Day == day)
        {
            rival.Send(form, reply: Reply(current, orders: $"{orders}{EndReply}"));
            string previous = current;
            RunUntilQuiet(form, () =>
            {
                CloseNotices(form);
                return rival.Status.Request is { } next && next != previous;
            });
            current = rival.Status.Request!;
        }

        return current;
    }

    // The way of the army to the site.
    private static string WayOf(Rival rival, string army, PlayerStructure site)
    {
        string number = Assert.Single(rival.Status.View, line => line.StartsWith('P') && line.Contains($" {SeatView.PlaceText(PlaceOf(site))}", comparisonType: StringComparison.Ordinal)).Split(' ')[0];
        return Assert.Single(rival.Status.Offers, offer => offer == $"{army}.go.{number}" || offer == $"{army}.go.{number}.risk");
    }

    private static string LineOf(Rival rival, string start) => Assert.Single(rival.Status.View, line => line.StartsWith($"{start} ", comparisonType: StringComparison.Ordinal));

    private static TerrainType? TerrainAt(StrategicMap map, MapCoordinate place) => map.MapContainer.GetField(place.X, place.Y, place.MapLevel).TryGetTerrain();

    /// <summary>A row of water fields with nobody on it, one beside the other.</summary>
    private static MapCoordinate[] Lake(StrategicMap map, int count)
        => map.MapContainer[0].Fields.ToArray()
            .Select(field => Enumerable.Range(0, count: count).Select(i => new MapCoordinate(field.HexX, Y: field.HexY + i, MapLevel: 0)).ToArray())
            .First(row => row.All(place => place.Y < map.MapContainer.Height && map.MapContainer.GetField(place.X, place.Y, 0) is { } water && water.TryGetTerrain() == TerrainType.Water && water.OverlayType.ToOriginal() == MovementTables.FirstOverlay && water.FindArmyHexSprite() is null));

    private static Unit NewWalker(StrategicMap map)
        => NewUnit(map, player: s_seat, isWanted: static unit => !unit.ValidTerrain(terrainType: TerrainType.Water.ToOriginal(), overlayType: MovementTables.FirstOverlay) && !unit.GetAbilityEnabled(AbilityId.PathOfFrost) && !unit.IsTransporter());

    /// <summary>A lake with a place for the seat on one island, a field of land on the other side, and a row of water between the two.</summary>
    private static (MapCoordinate Shore, MapCoordinate[] Row, PlayerStructure Site) Strait(StrategicMap map, int width, bool isTown = false)
    {
        map.ExplorationEnabled = false;
        MapCoordinate[] armies = [.. Enumerable.Range(1, count: 12).SelectMany(player => map.Players[PlayerId.FromInt32(player)].Armies).Select(static army => army.Location).Where(static place => place.IsPlaced)];
        PlayerStructure site = Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<PlayerStructure>()
            .Where(site => (site is City) == isTown && site.HexLevel == 0 && (site.Player is null || site.Player == PlayerId.Independent) && (isTown || SeatUnits.FindArmy(map, location: PlaceOf(site)) is null) && site.HexY > width + 5
                && Enumerable.Range(1, count: width + 3).All(i => map.MapContainer.GetField(site.HexX, site.HexY - i, 0) is var field && field.FindArmyHexSprite() is null && field.FindNoneTransparentHexSprite<Structure>() is null))
            .OrderBy(CountNear).ThenByDescending(site => armies.Min(place => SeatScout.Distance(place, second: PlaceOf(site)))).First();

        // Nobody else comes near the lake.
        foreach (Troop troop in map.Players[PlayerId.Independent].Armies.SelectMany(static army => army.Units).ToArray())
        {
            troop.Killed();
        }

        foreach (MapField field in map.MapContainer[0].Fields)
        {
            if (Math.Abs(field.HexX - site.HexX) <= 3 && field.HexY >= site.HexY - width - 6 && field.HexY <= site.HexY + 3 && field.FindArmyHexSprite() is null && field.FindNoneTransparentHexSprite<Structure>() is null)
            {
                map.ClearTerrain(field.HexX, field.HexY, mapLevel: 0, radius: 0, terrainType: null);
                _ = map.ChangeTerrain(null, field.HexX, field.HexY, mapLevel: 0, radius: 0, terrainType: TerrainType.Water);
            }
        }

        MapCoordinate[] row = [.. Enumerable.Range(1, count: width + 3).Select(i => new MapCoordinate(site.HexX, Y: site.HexY - i, MapLevel: 0))];
        foreach (MapCoordinate land in (MapCoordinate[])[row[0], row[^2], row[^1]])
        {
            _ = map.ChangeTerrain(null, land.X, land.Y, mapLevel: 0, radius: 0, terrainType: TerrainType.Grass);
        }

        return (row[^2], [.. row[1..^2].Reverse()], site);

        int CountNear(PlayerStructure site) => Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]!)
            .Count(other => other != site && other.HexLevel == 0 && SeatScout.Distance(PlaceOf(other), second: new MapCoordinate(site.HexX, Y: site.HexY - width - 2, MapLevel: 0)) <= width + 3);
    }

    private static string WaitForNext(MainForm form, Rival rival, string previous)
    {
        RunUntilQuiet(form, () =>
        {
            CloseNotices(form);
            return rival.Status.Request is { } next && next != previous;
        });
        return rival.Status.Request!;
    }

    // An order for the split of the power brings the next view, which knows what the test changed.
    private static string Wake(MainForm form, Rival rival, string request)
    {
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{rival.Status.Offers.First(static offer => offer.StartsWith("M.", comparisonType: StringComparison.Ordinal))}}"}"""));
        return WaitForNext(form, rival: rival, previous: request);
    }

    private static void Freeze(StrategicMap map, IReadOnlyList<MapCoordinate> places, int days, PlayerId caster)
    {
        foreach (MapCoordinate place in places)
        {
            _ = map.ChangeTerrain(null, place.X, place.Y, mapLevel: place.MapLevel, radius: 0, terrainType: place.MapLevel == 0 ? TerrainType.Ice : TerrainType.UndergroundIce);
            FrozenWaterHexSprite ice = new(null) { Holder = map };
            _ = map.PlaceHex(ice, place.X, place.Y, mapLevel: place.MapLevel);
            ice.DaysRemaining = days;
            ice.CasterPlayer = caster;
        }
    }

    private static void Melt(StrategicMap map, IReadOnlyList<MapCoordinate> places)
    {
        foreach (MapCoordinate place in places)
        {
            _ = map.ChangeTerrain(null, place.X, place.Y, mapLevel: place.MapLevel, radius: 0, terrainType: TerrainType.Water);
        }
    }

    private static ArmyHexSprite Raise(StrategicMap map, IReadOnlyList<Unit> units, MapCoordinate place, PlayerId? player = null)
    {
        ArmyHexSprite sprite = new(null) { Holder = map };
        sprite.Army.SetPlayer(player ?? s_seat);
        foreach (Unit unit in units)
        {
            Assert.True(sprite.Army.AddUnit(unit));
        }

        Put(map, sprite: sprite, place: place);
        return sprite;
    }
}
