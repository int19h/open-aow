using System.Globalization;
using System.Text.Json;
using Aow.Formats;
using Aow.Game.Draw;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Game.World.Terrain;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>Saves of what the seat knows, and saves in the middle of a journey and of an attack.</summary>
public sealed class SeatPlaySaveTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_enemy = PlayerId.Player2;

    [InstalledCreateFact]
    public Task ALoadGivesTheWholeRecordBack() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        (ArmyHexSprite outpost, PlayerStructure site, MapCoordinate post, MapCoordinate away) = Outpost(map);
        ArmyHexSprite guard = Raise(map, player: s_enemy, isConcealed: false);
        GiveSite(map, site: site, player: s_enemy);
        Put(map, sprite: guard, place: PlaceOf(site));
        ArmyHexSprite walker = Raise(map, player: s_enemy, isConcealed: false);
        MapCoordinate near = new SeatLand(Watch(map)).NeighborsOf(post).First();
        Put(map, sprite: walker, place: near);
        Run(form, count: 2);

        // The seat looks away. The owner, the guard, the ground and the other army change out of sight.
        Put(map, sprite: outpost, place: away);
        Run(form, count: 2);
        Assert.True(map.FoggedForPlayer(post.X, post.Y, mapLevel: 0, player: s_seat));
        GiveSite(map, site: site, player: PlayerId.Player3);
        Assert.True(guard.Army.AddUnit(NewUnit(map, player: s_enemy, isConcealed: false)));
        Put(map, sprite: walker, place: FoggedField(map));
        _ = map.ChangeTerrain(null, post.X, post.Y, mapLevel: 0, radius: 0, terrainType: TerrainType.Dirt);
        Assert.NotNull(map.Engine.GamePack.FireControl.PlaceFire(near.X, near.Y, mapLevel: 0, fireType: FireType.Large));
        Run(form, count: 2);
        SeatScout truth = new(map, seat: s_seat);
        SeatGround[] known = SeatGround.FromText(form.SeatWatch!.Play!.Sightings.Ground[0]);
        Assert.Equal(2, new[] { post, near }.Count(place => known[(place.Y * map.MapContainer.Width) + place.X] != truth.GroundOfMap(0)[(place.Y * map.MapContainer.Width) + place.X]));

        string save = SaveAs(form, rival: rival, name: "record.oasg");
        string before = JsonSerializer.Serialize(form.SeatWatch.Play.Sightings);
        string[] facts = Facts(new SeatScout(map, seat: s_seat, previous: form.SeatWatch.Play.Sightings));
        string packed = JsonDocument.Parse(File.ReadAllText(FileSeatStore.CompanionOf(save))).RootElement.GetProperty("play").GetProperty("sightings").GetString()!;
        Load(form, save: save);
        Assert.Equal(before, actual: JsonSerializer.Serialize(form.SeatWatch.Play!.Sightings));
        StrategicMap loaded = form.UI.Engine.StrategicMap;
        Assert.Equal(facts, actual: Facts(new SeatScout(loaded, seat: s_seat, previous: form.SeatWatch.Play.Sightings)));
        Assert.InRange(packed.Length, low: 1, high: 8_000);

        // The record belongs to this map. On another one it is not used at all.
        Assert.Equal(before, actual: JsonSerializer.Serialize(SeatPack.Read(packed, scout: new SeatScout(loaded, seat: s_seat))));
        GiveSite(loaded, site: loaded.Players[PlayerId.Player3].Structures[0], player: s_enemy);
        _ = loaded.ChangeTerrain(null, post.X, post.Y, mapLevel: 0, radius: 0, terrainType: TerrainType.Desert);
        Assert.Null(SeatPack.Read(packed, scout: new SeatScout(loaded, seat: s_seat)));
        Assert.Null(SeatPack.Read(packed[..^40], scout: new SeatScout(loaded, seat: s_seat)));
    });

    [InstalledCreateFact]
    public Task ASaveInTheMiddleOfAJourneyGoesOnToTheSameEvening() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        string start = SaveAs(form, rival: rival, name: "start.oasg");

        // The scout walks by its own order, and the ram by the end of the turn and again on the next day.
        string[] ways = [.. rival.Status.Offers.Where(static handle => handle.StartsWith("A92.go.U", comparisonType: StringComparison.Ordinal))];
        string orders = $$"""{"offer":"{{ways[1]}}","units":[1]},{"offer":"{{ways[0]}}","units":[2]},{"offer":"END"}""";
        (int breakCount, _) = CompareBreaks(form, rival: rival, start: start, orders: orders, strideOfFrames: 23);
        Assert.True(breakCount > 4, userMessage: $"{breakCount} breaks");
    });
}

/// <summary>A save in the middle of the end of a turn and around a battle.</summary>
public sealed class SeatPlayTurnEndSaveTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_enemy = PlayerId.Player2;

    [InstalledCreateFact]
    public Task ASaveInTheMiddleOfTheEndOfATurnWalksEachJourneyOnce() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        _ = map.ExploreArea(98, 100, mapLevel: 0, player: s_seat, range: 20);
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(request, orders: EndReply));
        RunUntilQuiet(form, () => rival.Status is { Day: 2, Request: not null });

        // The two places with the latest arrival.
        string[] ways = [.. rival.Status.View.Select(static line => System.Text.RegularExpressions.Regex.Match(line, pattern: "^(A92\\.go\\.\\w+) .*?day ([0-9]+),")).Where(static match => match.Success)
            .OrderByDescending(static match => int.Parse(match.Groups[2].Value, provider: CultureInfo.InvariantCulture)).Select(static match => match.Groups[1].Value).Take(2)];
        request = rival.Status.Request!;
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{ways[0]}}","units":[2]},{"offer":"{{ways[1]}}","units":[3]},{"offer":"END"}"""));
        RunUntilQuiet(form, () => rival.Status is { Day: 3, Request: not null });
        Assert.Equal(2, form.SeatWatch!.Play!.Sightings.Journeys.Count);
        string start = SaveAs(form, rival: rival, name: "evening.oasg");
        (int breakCount, string end) = CompareBreaks(form, rival: rival, start: start, orders: EndReply, strideOfFrames: 11);
        Assert.True(breakCount > 6, userMessage: $"{breakCount} breaks");

        // The scout meets an enemy on its way. The stop keeps the turn open, also when a save comes between the stop and
        // the end of the order, while the ram walks.
        Assert.Matches("END Stopped .* stopped on the way to .* came near", end);
    });

    [InstalledCreateFact]
    public Task ASaveAroundABattleFightsItOnce() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        string start = SaveAs(form, rival: rival, name: "start.oasg");
        (int breakCount, string end) = CompareBreaks(form, rival: rival, start: start, orders: """{"offer":"A92.attack.E1"}""", strideOfFrames: 7, endsWithBattle: true);
        Assert.True(breakCount > 4, userMessage: $"{breakCount} breaks");
        Assert.Contains("A92.attack.E1 Done Won.", end);
    });

    [InstalledCreateFact]
    public Task ABattleThatLeavesBothSidesInPlaceIsFoughtOnce() => RunAlone(static (form, rival) =>
    {
        // A Spider Queen holds the rams and never strikes (deviations.md section 143), and the map looks as before.
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        (ArmyHexSprite outpost, _, MapCoordinate post, MapCoordinate away) = Outpost(map);
        ArmyHexSprite attacker = RaiseUnits(s_seat, unitName: "Spider Queen", count: 1), target = RaiseUnits(s_enemy, unitName: "Battering Ram", count: 3);
        MapCoordinate[] fields = [.. new SeatLand(Watch(map)).NeighborsOf(post).Where(field => attacker.Army.CanPlace(field.X, field.Y, mapLevel: 0))];
        Put(map, sprite: attacker, place: fields[0]);
        MapCoordinate place = fields.Skip(1).First(field => SeatScout.Distance(field, second: fields[0]) == 1);
        Put(map, sprite: target, place: place);

        // An army beside the place joins a battle.
        Put(map, sprite: outpost, place: away);
        string name = $"{SeatGroup.Of(attacker.Army).Name}.attack.";
        string start = SaveAs(form, rival: rival, name: "queen.oasg");
        Load(form, save: start);
        _ = rival.WaitForRequest(form);
        string line = rival.Status.View.First(line => line.StartsWith('E') && line.Contains($" {place.X},{place.Y},", comparisonType: StringComparison.Ordinal));
        string offer = Assert.Single(rival.Status.Offers, handle => handle == name + line[..line.IndexOf(' ')]);
        int battleCount = form.UI.Engine.StrategicMap.Players[s_seat].EventLogbook.Count;
        (int breakCount, string end) = CompareBreaks(form, rival: rival, start: start, orders: $$"""{"offer":"{{offer}}"}""", strideOfFrames: 2, endsWithBattle: true);
        Assert.True(breakCount > 2, userMessage: $"{breakCount} breaks");
        Assert.Contains("The target is still there.", end);
        Assert.Equal(battleCount + 1, actual: form.UI.Engine.StrategicMap.Players[s_seat].EventLogbook.Count);

        ArmyHexSprite RaiseUnits(PlayerId player, string unitName, int count)
        {
            ArmyHexSprite army = new(null) { Holder = map };
            army.Army.SetPlayer(player);
            for (int i = 0; i < count; i++)
            {
                Assert.True(army.Army.AddUnit(NewUnit(map, player: player, isWanted: unit => unit.GetName() == unitName)));
            }

            return army;
        }
    });
}

public abstract partial class SeatPlayTestBase
{
    // Plays one reply from a save without a break. A second run of it writes a save after each of some counts of frames,
    // and then each of these saves goes on to the end. All runs end with the same view, the same receipts and the same
    // journeys. A save between the start and the end of a step makes the game walk that step again, so a battle that
    // comes after it has other dice. Then the battles are only counted. A save between the battle and the step into the
    // place leaves the winners beside it, so an order that ends with a battle compares the receipts. Returns the count
    // of the breaks and the end of the run without one.
    private protected static (int BreakCount, string End) CompareBreaks(MainForm form, Rival rival, string start, string orders, int strideOfFrames, bool endsWithBattle = false)
    {
        SeatPlay play = Begin();
        int battlesBefore = CountBattles();
        string expected = Finish();
        int battleCount = CountBattles() - battlesBefore;

        List<(string Save, int FrameCount, bool IsBattleOpen)> breaks = [];
        play = Begin();
        _ = play.Advance();
        for (int frameCount = 0; play.Stage == SeatStage.Running; frameCount++)
        {
            if (frameCount % strideOfFrames == 0)
            {
                string save = rival.SavePath($"break-{breaks.Count + 1}.oasg");
                form.UI.Engine.SaveHsm(save, progress: null, profile: GameProfile.WorldMap);
                breaks.Add((save, frameCount, CountBattles() - battlesBefore < battleCount));
            }

            CloseNotices(form);
            Run(form, count: 1);
        }

        // A save changes nothing in the game that goes on.
        Assert.Equal(expected, actual: Finish());
        List<string> differences = [];
        foreach ((string save, int frameCount, bool isBattleOpen) in breaks)
        {
            Load(form, save: save);
            play = form.SeatWatch!.Play!;
            Assert.True(play.LastReply?.Orders.Count > 0, userMessage: $"The record was not used after {frameCount} frames.");
            play.Resume();
            string end = Finish();
            Assert.Equal(battleCount, actual: CountBattles() - battlesBefore);
            if (end != expected && !isBattleOpen)
            {
                string[] first = expected.Split('\n'), second = end.Split('\n');
                differences.Add($"after {frameCount} frames:\n- {string.Join("\n- ", values: first.Except(second))}\n+ {string.Join("\n+ ", values: second.Except(first))}");
            }
        }

        Assert.True(differences.Count == 0, userMessage: string.Join('\n', values: differences));
        return (breaks.Count, expected);

        SeatPlay Begin()
        {
            Load(form, save: start);
            string request = rival.WaitForRequest(form);
            rival.Send(form, reply: Reply(request, orders: orders));
            SeatPlay started = form.SeatWatch!.Play!;
            Assert.Equal(request, actual: started.LastReply!.Request);
            started.Resume();
            return started;
        }

        string Finish()
        {
            RunUntil(form, () =>
            {
                CloseNotices(form);
                return play.Stage == SeatStage.Waiting;
            });
            return Describe(play, hasView: !endsWithBattle);
        }

        int CountBattles() => new SeatScout(form.UI.Engine.StrategicMap, seat: s_seat).Battles().Count();

        // A load puts units that left their army on a field beside it, and they see more from there (deviations.md section 220).
        static string Describe(SeatPlay play, bool hasView) => string.Join('\n', values: play.Journal.OfType<SeatJournalEntry.Requested>().Last().View.Where(line => hasView && !line.StartsWith("Map ", comparisonType: StringComparison.Ordinal))
            .Concat(play.LastReply!.Orders.Select(static order => $"{order.Offer.Handle} {order.State} {order.Reason}"))
            .Append(JsonSerializer.Serialize(play.Sightings.Journeys)));
    }

    // The notices of a battle, of a join and of found items belong to the player.
    private protected static void CloseNotices(MainForm form)
    {
        form.UI.NewTurnDialog.Window.Visible = false;
        form.UI.ItemsFoundDialog.Window.Visible = false;
        if (form.UI.FastBattleWindow.MainWindow.Visible)
        {
            form.UI.FastBattleWindow.CloseButClick();
        }

        if (form.UI.ArmyEventDialog.ArmyEventWindow.Visible)
        {
            form.UI.ArmyEventDialog.CloseClick();
        }
    }
}
