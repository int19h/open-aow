using System.Globalization;
using Aow.Game.Events;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.World.Map;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>What a seat offers the other players that it met.</summary>
public sealed class SeatPlayDiplomacyTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_enemy = PlayerId.Player10;
    private static readonly PlayerId s_other = PlayerId.Player12;

    [InstalledCreateFact]
    public Task AnOfferOfPeaceGetsAnAnswerAndTheRecordKeepsIt() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string first = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player seat = map.Players[s_seat];

        // The enemy makes peace with the other one and with nobody else, so it refuses.
        Meet(map, first: s_seat, second: s_enemy, relation: DiplomaticRelation.War);
        Meet(map, first: s_enemy, second: s_other, relation: DiplomaticRelation.Peace);
        seat.SetGems(250);
        seat.MagicControl.SetMana(0);
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(first, orders: """{"offer":"S1.0"}"""));
        string second = WaitForNext(form, rival: rival, previous: first);
        int gold = seat.Gems;
        string line = LineOf(rival.Status.View);
        Assert.Contains(", war since day 1. What the ", line);
        Assert.EndsWith(". L10.peace, L10.peace.G100, L10.peace.G200 offers peace; L10.give.G100 gives that and asks for nothing", line);

        // The second offer of a day is refused, also in the same reply, and the gold of the first one is paid.
        rival.Send(form, reply: Reply(second, orders: """{"offer":"L10.peace.G100"},{"offer":"L10.peace"}"""));
        string third = WaitForNext(form, rival: rival, previous: second);
        Assert.Equal([SeatOrderState.Done, SeatOrderState.Refused], rival.States);
        Assert.Equal(["The answer comes before your next turn.", "You made an offer today, and a player takes one each day."], rival.Status.LastOrders.Select(static order => order.Reason));
        Assert.Equal(gold - 100, actual: seat.Gems);
        Assert.EndsWith("Day 1 you offered peace with 100 gold: no answer yet. You made an offer today, and a player takes one each day.", LineOf(rival.Status.View));
        Assert.DoesNotContain(rival.Status.Offers, static offer => offer.StartsWith("L10", comparisonType: StringComparison.Ordinal));

        rival.Send(form, reply: Reply(third, orders: EndReply));
        string request = WaitForNext(form, rival: rival, previous: third);
        Assert.Equal((2, DiplomaticRelation.War), (map.Day, map.Players.GetDiplomaticRelation(s_seat, otherPlayer: s_enemy)));
        line = LineOf(rival.Status.View);
        Assert.Contains("Day 1 you offered peace with 100 gold: refused. L10.peace, L10.peace.G100, L10.peace.G200 offers peace; L10.give.G100 ", line);

        // The event list of the game forgets the answer after three days, and the record and a load keep it.
        for (int day = 2; day < 6; day++)
        {
            rival.Send(form, reply: Reply(request, orders: EndReply));
            request = WaitForNext(form, rival: rival, previous: request);
        }

        string save = SaveAs(form, rival: rival, name: "peace.oasg");
        string[] before = [.. rival.Status.View];
        Load(form, save: save);
        form.SeatWatch!.Play!.Resume();
        RunUntil(form, () => rival.Status.Request is not null);
        Assert.Equal(before, actual: rival.Status.View);
        Assert.Contains("Day 1 you offered peace with 100 gold: refused. L10.peace, ", LineOf(rival.Status.View));
    });

    [InstalledCreateFact]
    public Task AComputerPlayerWhoLikesTheRaceOfTheSeatAcceptsPeace() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string first = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        // The third player gets the race of the seat, which the Orcs like least.
        map.Players[s_other].SetRace(map.Players[s_seat].PlayerRace);
        map.Players[s_seat].SetRace(map.Players[s_enemy].PlayerRace);
        Meet(map, first: s_seat, second: s_enemy, relation: DiplomaticRelation.War);
        Meet(map, first: s_enemy, second: s_other, relation: DiplomaticRelation.War);
        Meet(map, first: s_seat, second: s_other, relation: DiplomaticRelation.War);
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(first, orders: """{"offer":"S1.0"}"""));
        string second = WaitForNext(form, rival: rival, previous: first);
        rival.Send(form, reply: Reply(second, orders: """{"offer":"L10.peace"},{"offer":"L12.peace"},{"offer":"END"}"""));
        _ = WaitForNext(form, rival: rival, previous: second);
        Assert.Equal((DiplomaticRelation.Peace, DiplomaticRelation.War), (map.Players.GetDiplomaticRelation(s_seat, otherPlayer: s_enemy), map.Players.GetDiplomaticRelation(s_seat, otherPlayer: s_other)));
        string line = LineOf(rival.Status.View);
        Assert.Contains(", peace since day 1. What the ", line);
        Assert.Contains(". Day 1 you offered peace: accepted. L10.alliance", line);
    });

    [InstalledCreateFact]
    public Task TheOffersAreTheOnesOfTheWindow() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player seat = map.Players[s_seat];
        seat.SetGems(0);
        seat.MagicControl.SetMana(120);
        Assert.DoesNotContain(Facts(Watch(map)), static line => line.StartsWith("L1", comparisonType: StringComparison.Ordinal));
        Meet(map, first: s_seat, second: s_enemy, relation: DiplomaticRelation.Unknown);
        Assert.Equal(["L10.peace", "L10.peace.M100", "L10.give.M100", "L10.war"], HandlesOf(map));

        // The days that a computer player waits stand nowhere in the window, so they close no offer and no line tells them.
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.Peace);
        Assert.Equal(["L10.alliance", "L10.alliance.M100", "L10.give.M100", "L10.war"], HandlesOf(map));
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.Alliance);
        Assert.Equal(["L10.give.M100", "L10.break"], HandlesOf(map));
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.Peace);
        Assert.DoesNotContain("before day", LineOf(Facts(Watch(map))));

        // A player who is out is not there, and an offer to him is refused.
        SeatScout scout = Watch(map);
        SeatOffer war = SeatView.Read(scout, play: 1, decision: 1).FindOffer("L10.war")!;
        Assert.Null(war.Refusal(scout, units: []));
        map.Players[s_enemy].Status = PlayerStatus.Terminated;
        Assert.Equal("The diplomacy window does not have this for this player anymore.", actual: war.Refusal(scout, units: []));
        Assert.Empty(HandlesOf(map));
    });

    [InstalledCreateFact]
    public Task AWarAndTheEndOfAnAllianceHappenAtOnce() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string first = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Meet(map, first: s_seat, second: s_enemy, relation: DiplomaticRelation.Alliance);
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(first, orders: """{"offer":"S1.0"}"""));
        string second = WaitForNext(form, rival: rival, previous: first);
        rival.Send(form, reply: Reply(second, orders: """{"offer":"L10.break"}"""));
        string third = WaitForNext(form, rival: rival, previous: second);
        Assert.Equal([SeatOrderState.Done], rival.States);
        Assert.Equal(DiplomaticRelation.Peace, actual: map.Players.GetDiplomaticRelation(s_seat, otherPlayer: s_enemy));
        rival.Send(form, reply: Reply(third, orders: """{"offer":"L10.war"}"""));
        _ = WaitForNext(form, rival: rival, previous: third);
        Assert.Equal(DiplomaticRelation.War, actual: map.Players.GetDiplomaticRelation(s_seat, otherPlayer: s_enemy));
        Assert.Contains("L10.peace", collection: rival.Status.Offers);
    });

    [InstalledCreateFact]
    public Task TheLineOfAPlayerTellsNothingThatTheWindowHides() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Meet(map, first: s_seat, second: s_enemy, relation: DiplomaticRelation.War);
        string[] facts = Facts(Watch(map));

        // The seat never met the other one, and the treasury and the plans of the enemy are his own.
        Meet(map, first: s_enemy, second: s_other, relation: DiplomaticRelation.War);
        map.Players[s_enemy].SetGems(9_999);
        map.Players[s_enemy].MagicControl.SetMana(9_999);
        Assert.Equal(facts, actual: Facts(Watch(map)));
        Meet(map, first: s_seat, second: s_other, relation: DiplomaticRelation.Peace);
        Assert.Contains($". Has war with {map.Players[s_other].GetName()}. ", LineOf(Facts(Watch(map))));
    });

    [InstalledCreateFact]
    public Task APersonRefusesOnDayOneAndAcceptsOnDayTwo() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        (StrategicMap map, string request) = MeetPerson(form, rival: rival);
        request = Send(form, rival: rival, request: request, orders: """{"offer":"L10.peace"}""");

        // A load between the offer and its answer keeps the offer.
        string line = LineOf(rival.Status.View);
        Assert.Contains("Day 1 you offered peace: no answer yet. You made an offer today", line);
        string save = SaveAs(form, rival: rival, name: "open.oasg");
        Load(form, save: save);
        form.SeatWatch!.Play!.Resume();
        RunUntil(form, () => rival.Status.Request is not null);
        Assert.Equal(line, actual: LineOf(rival.Status.View));
        map = form.UI.Engine.StrategicMap;
        request = EndTurn(form, rival: rival, request: rival.Status.Request!, answer: static action => action.Reject());
        Assert.Equal((2, DiplomaticRelation.War), (map.Day, map.Players.GetDiplomaticRelation(s_seat, otherPlayer: s_enemy)));
        Assert.Contains("Day 1 you offered peace: refused. L10.peace", LineOf(rival.Status.View));
        request = Send(form, rival: rival, request: request, orders: """{"offer":"L10.peace"}""");
        Assert.Equal([SeatOrderState.Done], rival.States);
        _ = EndTurn(form, rival: rival, request: request, answer: static action => action.Accept());
        Assert.Equal((3, DiplomaticRelation.Peace), (map.Day, map.Players.GetDiplomaticRelation(s_seat, otherPlayer: s_enemy)));
        Assert.Contains("Day 1 you offered peace: refused. Day 2 you offered peace: accepted. L10.alliance", LineOf(rival.Status.View));
    });

    [InstalledCreateFact]
    public Task AnOfferWithoutAnAnswerIsNoRefusal() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        (StrategicMap map, string request) = MeetPerson(form, rival: rival);
        map.Players[s_seat].SetGems(250);
        request = Send(form, rival: rival, request: request, orders: """{"offer":"L10.peace.G100"}""");
        int gold = map.Players[s_seat].Gems;
        request = EndTurn(form, rival: rival, request: request, answer: null);
        Assert.Equal(2, actual: map.Day);
        Assert.InRange(map.Players[s_seat].Gems, low: gold + 50, high: gold + 150);
        Assert.Contains("Day 1 you offered peace with 100 gold: no answer. L10.peace", LineOf(rival.Status.View));
        _ = Send(form, rival: rival, request: request, orders: """{"offer":"L10.peace"}""");
        Assert.Equal([SeatOrderState.Done], rival.States);
    });

    // A war with a player whom a person plays, and the first view after the seat met him.
    private static (StrategicMap Map, string Request) MeetPerson(MainForm form, Rival rival)
    {
        string first = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players[s_enemy].PlayerType = PlayerType.Human;
        Meet(map, first: s_seat, second: s_enemy, relation: DiplomaticRelation.War);
        Press(form, button: ResumeButton);
        _ = Send(form, rival: rival, request: first, orders: """{"offer":"S1.0"}""");

        // The game gives a person a chair at the screen when a map starts.
        string save = SaveAs(form, rival: rival, name: "person.oasg");
        Load(form, save: save);
        form.SeatWatch!.Play!.Resume();
        RunUntil(form, () => rival.Status.Request is not null);
        return (form.UI.Engine.StrategicMap, rival.Status.Request!);
    }

    private static string Send(MainForm form, Rival rival, string request, string orders)
    {
        rival.Send(form, reply: Reply(request, orders: orders));
        return WaitForNext(form, rival: rival, previous: request);
    }

    // Ends the turn of the seat. The person answers the open offer in his turn, or leaves it, and ends his turn.
    private static string EndTurn(MainForm form, Rival rival, string request, Func<DiplomaticAction, Verdict>? answer)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        bool isAnswered = answer is null, isOver = false;
        rival.Send(form, reply: Reply(request, orders: EndReply));
        RunUntilQuiet(form, () =>
        {
            CloseNotices(form);
            if (!isOver && map.CurrentPlayer == s_enemy && !map.Players[s_enemy].IsBusy)
            {
                // A new turn shows its events in a window of their own, and the turn does not end below it.
                foreach (WindowControl window in form.UI.General.Manager.Children.OfType<WindowControl>().Where(static window => window.Visible && window.Modal).ToArray())
                {
                    window.Visible = false;
                }

                if (!isAnswered)
                {
                    isAnswered = true;
                    EventLogbook logbook = map.Players[s_enemy].EventLogbook;
                    Assert.True(answer!(Enumerable.Range(0, count: logbook.Count).Select(index => logbook[index]).OfType<DiplomaticActionEventLog>().Last().Action).IsAllowed);
                }
                else
                {
                    isOver = map.EndTurn();
                }
            }

            return rival.Status.Request is { } next && next != request;
        });
        return rival.Status.Request!;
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

    private static void Meet(StrategicMap map, PlayerId first, PlayerId second, DiplomaticRelation relation)
    {
        map.Players[first].PlayerSeen(second);
        map.Players[second].PlayerSeen(first);
        map.Players.SetDiplomaticRelation(first, otherPlayer: second, relation: relation);
    }

    private static string LineOf(IEnumerable<string> lines)
        => Assert.Single(lines, static line => line.StartsWith(string.Create(CultureInfo.InvariantCulture, handler: $"L{s_enemy.Index} "), comparisonType: StringComparison.Ordinal));

    private static string[] HandlesOf(StrategicMap map)
        => [.. SeatView.Read(Watch(map), play: 1, decision: 1).Offers.Select(static offer => offer.Handle).Where(static handle => handle.StartsWith('L'))];
}
