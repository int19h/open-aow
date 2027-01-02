using System.Text.Json;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>What the game asks at the start of a turn: a hero for gold, a new level, and the research.</summary>
public sealed class SeatPlayQuestionTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;

    [InstalledCreateFact]
    public Task AHeroWhoAsksForGoldIsAnOfferWithTheFactsOfTheWindow() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[s_seat];
        player.SetGems(5_000);
        // A hero of a higher level asks only later in a game.
        map.Day = 30;
        map.SynchronizeBegin();
        player.MakeHeroEmerge(Player.HeroEmergeMode.Normal);
        map.SynchronizeEnd();
        CloseNotices(form);
        HeroJoinEventLog invitation = Enumerable.Range(0, count: player.EventLogbook.Count).Select(index => player.EventLogbook[index]).OfType<HeroEmergeEventLog>().Single().CreateHeroJoinEventLog()!;
        Hero hero = map.UnitControl.FindUnitInPlay<Hero>(invitation.FirstUnitId)!;
        string handle = $"H{hero.UnitId}.hire";

        // Without the gold the line stays and says so, and it has no handle to order.
        SeatScout scout = Watch(map);
        player.SetGems(invitation.Gold - 1);
        Assert.Contains(Facts(scout), line => line.StartsWith($"H{hero.UnitId} {hero.GetName()} offers to join for {invitation.Gold} gold at ", comparisonType: StringComparison.Ordinal) && line.Contains(", you cannot pay now. Level ", comparisonType: StringComparison.Ordinal));
        Assert.Empty(SeatView.Read(scout, play: 1, decision: 1).Offers.OfType<SeatHireOffer>());

        // A town without work says so when the seat can pay for none of its units.
        Assert.DoesNotContain(Facts(scout), static line => line.Contains("its cheapest unit costs", comparisonType: StringComparison.Ordinal));
        player.SetGems(1);
        Assert.Contains(Facts(scout), static line => line.StartsWith("S1 City ", comparisonType: StringComparison.Ordinal) && line.Contains(" idle, ", comparisonType: StringComparison.Ordinal) && line.Contains(", its cheapest unit costs ", comparisonType: StringComparison.Ordinal));
        player.SetGems(5_000);
        string line = Assert.Single(Facts(scout), line => line.StartsWith($"{handle} {hero.GetName()} offers", comparisonType: StringComparison.Ordinal));
        Assert.Contains($"Level {hero.GetLevel()}, HP {hero.GetHitPoints()}/{hero.Hits} attack {hero.GetAttack()} ", line);
        SeatHireOffer offer = Assert.Single(SeatView.Read(scout, play: 1, decision: 1).Offers.OfType<SeatHireOffer>());
        Assert.Equal($"They ask for {invitation.Gold} gold, and the order was for 1. Nobody paid.", actual: new SeatHireOffer(offer.Handle, subject: offer.Subject, hero: offer.Hero, heroName: offer.HeroName, gold: 1).Refusal(scout, units: []));

        // The hero comes once and is paid once, whatever a save interrupts.
        string start = SaveAs(form, rival: rival, name: "hire.oasg");
        (int breakCount, string end) = CompareBreaks(form, rival: rival, start: start, orders: $$"""{"offer":"{{handle}}"}""", strideOfFrames: 1);
        Assert.True(breakCount > 0);
        Assert.StartsWith($"{handle} Done Joined: ", ReceiptOf(end, offer: handle));
        Assert.EndsWith($". Paid {invitation.Gold} gold.", ReceiptOf(end, offer: handle));
        map = form.UI.Engine.StrategicMap;
        Assert.Equal(5_000 - invitation.Gold, actual: map.Players[s_seat].Gems);
        Assert.Equal(s_seat, actual: map.UnitControl.FindUnitInPlay<Hero>(hero.UnitId)!.Player);
        Assert.DoesNotContain(Facts(Watch(map)), line => line.StartsWith($"H{hero.UnitId}", comparisonType: StringComparison.Ordinal));
    });

    [InstalledCreateFact]
    public Task ALevelHasItsChoicesInOneOrder() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Hero hero = map.Players[s_seat].Leader!;
        Assert.DoesNotContain(rival.Status.View, static line => line.StartsWith('H') && line.Contains(".level ", comparisonType: StringComparison.Ordinal));
        hero.SetExperience(hero.GetExperience() + 15);
        map.SynchronizeBegin();
        hero.ValidateHeroUpgrade();
        map.SynchronizeEnd();
        Assert.True(hero.UpgradePending);
        int points = hero.GetSkillPoints(), attack = hero.UnitAttack, moves = hero.UnitMoves;
        string handle = $"H{hero.UnitId}.level", start = SaveAs(form, rival: rival, name: "level.oasg");
        Load(form, save: start);
        string request = rival.WaitForRequest(form);
        string line = Assert.Single(rival.Status.View, line => line.StartsWith(handle, comparisonType: StringComparison.Ordinal));
        Assert.Contains($" has {points} skill points to spend today. ", line);
        Assert.Contains(" 0 attack +1 5; 1 defense +1 5; ", line);

        // A reply names the choices by their numbers, and a wrong one is refused as a whole.
        foreach ((string orders, string reason) in new[]
        {
            ($$"""{"offer":"{{handle}}"}""", $"Order 1: {handle} needs choices, each a number from 0 to "),
            ($$"""{"offer":"{{handle}}","choices":[99]}""", $"Order 1: {handle} needs choices, each a number from 0 to "),
            ("""{"offer":"END","choices":[0]}""", "Order 1: END takes no choices."),
        })
        {
            rival.Send(form, reply: Reply(request, orders: orders));
            RunUntil(form, () => rival.Status.RefusedReply is { } refused && refused.StartsWith(reason, comparisonType: StringComparison.Ordinal));
        }

        // More than the points pay for spends nothing.
        SeatScout scout = Watch(form.UI.Engine.StrategicMap);
        SeatLevelOffer offer = Assert.Single(SeatView.Read(scout, play: 1, decision: 1).Offers.OfType<SeatLevelOffer>());
        Assert.Equal($"The hero cannot learn attack +1 with the {points % 5} points left. Nothing is spent.", actual: offer.Choose([.. Enumerable.Repeat(0, count: (points / 5) + 1)]).Refusal(scout, units: []));
        int last = offer.Skills.ToList().FindIndex(static skill => skill.Kind == SeatSkillKind.Movement), lastCost = offer.Skills[last].Cost;
        (int breakCount, string end) = CompareBreaks(form, rival: rival, start: start, orders: $$"""{"offer":"{{handle}}","choices":[0,{{last}}]}""", strideOfFrames: 1);
        Assert.True(breakCount > 0);
        Assert.Equal($"{handle} Done {points - 5 - lastCost} points are left for the next level.", actual: ReceiptOf(end, offer: handle));
        hero = form.UI.Engine.StrategicMap.Players[s_seat].Leader!;
        Assert.Equal((attack + 1, moves + 1, false), (hero.UnitAttack, hero.UnitMoves, hero.UpgradePending));
        Assert.DoesNotContain(rival.Status.View, line => line.StartsWith(handle, comparisonType: StringComparison.Ordinal));
    });

    [InstalledCreateFact]
    public Task TheWindowsOfTheStartOfATurnAreOffersAndResearchIsOneOfThem() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        string research = Assert.Single(rival.Status.View, static line => line.StartsWith("Research: none, ", comparisonType: StringComparison.Ordinal));
        string study = Assert.Single(rival.Status.Offers.Where(static offer => offer.StartsWith("R.", comparisonType: StringComparison.Ordinal)).Take(1));
        Assert.Matches($"{study.Replace(".", newValue: "\\.", comparisonType: StringComparison.Ordinal)} [^,]+, [A-Za-z]+ level [0-9]+ [A-Za-z]+, [0-9]+ points, [0-9]+ days", research);
        List<EventView> windows = [];
        form.UI.Engine.StrategicMap.ExecutingEventLog += (_, e) => windows.Add(e.Info.Log.View());
        Press(form, button: ResumeButton);

        // No answer leaves the question open: the day ends without research, and the next view asks again without a window.
        rival.Send(form, reply: Reply(request, orders: """{"offer":"END"}"""));
        RunUntilQuiet(form, () => rival.Status is { Day: 2, Request: not null });
        Assert.DoesNotContain(windows, static window => window == EventView.StartResearch || window == EventView.HeroUpgrade || window == EventView.HeroJoin);
        Assert.Contains(rival.Status.View, static line => line.StartsWith("Research: none, ", comparisonType: StringComparison.Ordinal));
        request = rival.Status.Request!;
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{study}}"}"""));
        RunUntilQuiet(form, () => rival.Status.Request is { } next && next != request);
        Assert.Equal(study, actual: $"R.{form.UI.Engine.StrategicMap.Players[s_seat].MagicControl.ResearchSpellId?.Value}");
        Assert.DoesNotContain(rival.Status.Offers, static offer => offer.StartsWith("R.", comparisonType: StringComparison.Ordinal));
        Assert.Contains(rival.Status.View, static line => line.StartsWith("Research: ", comparisonType: StringComparison.Ordinal) && line.Contains(" points left, ", comparisonType: StringComparison.Ordinal));
    });
}

/// <summary>Items on the ground and the end of a match, on the own small map.</summary>
public sealed class SeatPlayMatchTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_enemy = PlayerId.Player10;

    [InstalledCreateFact]
    public Task ABagShowsItsContentOnlyToAnArmyOnItsField() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Army army = map.Players[s_seat].Armies[0];
        string name = SeatGroup.Of(army).Name;
        string bag = Assert.Single(rival.Status.View, static line => line.StartsWith("I1 ", comparisonType: StringComparison.Ordinal));
        Assert.EndsWith($" seen now: {SeatText.UnknownItems}", bag);
        Assert.DoesNotContain(rival.Status.View, static line => line.Contains("Oak Shield", comparisonType: StringComparison.Ordinal));
        Assert.Contains(rival.Status.View, static line => line.EndsWith(", free item places: unit 0 8, no order", comparisonType: StringComparison.Ordinal));
        Assert.Contains($"{name}.go.I1", collection: rival.Status.Offers);

        // Two bags that differ only in their content give the same view.
        ItemHexSprite sprite = map.MapContainer[0].Fields.ToArray().Select(static field => field.FindOwnedChild<ItemHexSprite>(ItemHexSprite.ClassId)).OfType<ItemHexSprite>().Single();
        MapCoordinate place = sprite.Items.Location;
        SeatScout scout = Watch(map);
        string[] facts = Facts(scout);
        Item removed = sprite.Items.OfType<Item>().First();
        removed.Owner = null;
        Assert.Equal(facts, actual: Facts(scout));
        removed.Owner = sprite.Items;

        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{name}}.go.I1"}"""));
        RunUntil(form, () => rival.Status.Request is { } next && next != request);
        Assert.Contains(rival.Status.View, static line => line.StartsWith("I1 ", comparisonType: StringComparison.Ordinal) && line.Contains("Oak Shield", comparisonType: StringComparison.Ordinal) && line.Contains("River Dagger", comparisonType: StringComparison.Ordinal));
        string pick = $"{name}.pick.I1";
        Assert.Contains(rival.Status.View, line => line.StartsWith($"{pick} now, ", comparisonType: StringComparison.Ordinal));
        string start = SaveAs(form, rival: rival, name: "pick.oasg");
        (int breakCount, string end) = CompareBreaks(form, rival: rival, start: start, orders: $$"""{"offer":"{{pick}}"}""", strideOfFrames: 1);
        Assert.True(breakCount > 0);
        Assert.Matches($"^{pick} Done Items: .*Oak Shield \\(Marel Ostvik\\).*\\.$", ReceiptOf(end, offer: pick));
        Assert.Contains("River Dagger (Marel Ostvik)", ReceiptOf(end, offer: pick));

        // The empty field has no bag anymore, and a bag that somebody took out of sight stays in the record with its day.
        scout = Watch(form.UI.Engine.StrategicMap);
        Assert.Null(scout.FindBag(place));
        SeatBag old = new(7, Place: new MapCoordinate(30, Y: 12, MapLevel: 0), SeenDay: 1, IsSeen: false, Items: null);
        scout = new SeatScout(form.UI.Engine.StrategicMap, seat: s_seat, previous: JsonSerializer.Deserialize<SeatSightings>(JsonSerializer.Serialize(scout.Sightings with { Bags = [old], NextBagNumber = 8 })));
        Assert.Contains(Facts(scout), static line => line.StartsWith("I7 30,12,0 last seen day 1: ", comparisonType: StringComparison.Ordinal));
        Assert.Equal(8, actual: scout.Sightings.NextBagNumber);
    });

    [InstalledCreateFact]
    public Task ASurrenderIsAloneInItsReplyAndEndsTheMatch() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);

        // A reply for another request and one that does not fit cost the program something too.
        rival.Send(form, reply: """{"request":"1-9-00000000","orders":[{"offer":"END"}],"why":"A test.","usage":{"calls":1,"inputTokens":500,"outputTokens":10,"cost":0.5}}""");
        rival.Send(form, reply: $$$"""{"request":"{{{request}}}","orders":[{"offer":"S1.0"},{"offer":"SURRENDER"}],"why":"A test.","usage":{"calls":3,"inputTokens":700,"outputTokens":20,"cost":0.25}}""");
        RunUntil(form, () => rival.Status.RefusedReply == "Order 2: SURRENDER has to be the only order of its reply.");
        rival.Send(form, reply: $$$"""{"request":"{{{request}}}","orders":[{"offer":"SURRENDER"}],"why":"A test.","usage":{"calls":2,"inputTokens":900,"outputTokens":30,"cost":0.0125}}""");
        SeatResult result = WaitForResult(form, rival: rival);
        Assert.Equal((SeatOutcome.Surrender, 0, 1, 1), (result.Outcome, (int)result.Score, result.Day, result.RefusedReplies));
        Assert.Equal(new SeatUsage(2, InputTokens: 900, OutputTokens: 30, Cost: 0.0125m), actual: result.Usage);
        using JsonDocument file = JsonDocument.Parse(result.ToJson());
        Assert.Equal(["1 500 10 0.5", "3 700 20 0.25"], new[] { "unusedUsage", "refusedUsage" }.Select(name => file.RootElement.TryGetProperty(name, out JsonElement usage) ? string.Join(' ', values: usage.EnumerateObject().Select(static value => value.Value.ToString())) : name));
        Assert.Equal([1, 10, 12], result.Players.Select(static player => player.Player));
        Assert.Equal(GameOverStatus.Lost, actual: result.Players[0].State);
        Assert.Equal("The match is over on day 1: surrender.", actual: rival.Status.Text);
    });

    [InstalledCreateFact]
    public Task TheLastEnemyIsAVictory() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Press(form, button: ResumeButton);
        foreach (PlayerId enemy in new[] { s_enemy, PlayerId.Player12 })
        {
            map.TokenManager.GetTokenControl(enemy).AddEvent(new GameOverTokenEvent(null) { Holder = map.Engine, Player = enemy, GameOverStatus = GameOverStatus.Lost });
        }

        rival.Send(form, reply: Reply(request, orders: EndReply));
        SeatResult result = WaitForResult(form, rival: rival);
        Assert.Equal((SeatOutcome.Victory, 1), (result.Outcome, (int)result.Score));
    });

    [InstalledCreateFact]
    public Task TheLastDayEndsTheMatchWithAScoreAlsoAfterALoad() => RunAlone(isSmallMap: true, lastDay: 1, play: static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        Assert.Contains(rival.Status.View, static line => line.StartsWith("The match ends after day 1. ", comparisonType: StringComparison.Ordinal));
        Assert.Equal(1, actual: form.SeatWatch!.Play!.Journal.OfType<SeatJournalEntry.Started>().Single().LastDay);

        // The day is in the journal, so a play that only has the save knows it.
        Load(form, save: SaveAs(form, rival: rival, name: "limit.oasg"));
        request = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(request, orders: """{"offer":"END"}"""));
        SeatResult result = WaitForResult(form, rival: rival);
        Assert.Equal((SeatOutcome.Limit, 2, 1), (result.Outcome, result.Day, result.LastDay ?? 0));
        double towns = (double)result.Players[0].Towns / result.Players.Sum(static player => player.Towns), units = (double)result.Players[0].UnitValue / result.Players.Sum(static player => player.UnitValue);
        Assert.Equal((towns + units) / 2, actual: result.Score, precision: 3);
        Assert.InRange(result.Score, low: 0.01, high: 0.99);
    });

    private static SeatResult WaitForResult(MainForm form, Rival rival)
    {
        RunUntilQuiet(form, () => rival.Status.State == "over");
        string path = Directory.GetFiles(rival.Folder, searchPattern: "result-*.json").Order(StringComparer.Ordinal).Last();
        return JsonSerializer.Deserialize<SeatResult>(File.ReadAllText(path), options: SeatJson.Options)!;
    }
}
