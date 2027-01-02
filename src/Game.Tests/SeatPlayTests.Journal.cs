using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Aow.Formats;
using Aow.Game.Draw;
using Aow.Game.Net;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>The journal of a seat: saves and loads in the middle of a turn, a program that stops, and a replay without it.</summary>
public sealed class SeatPlayOrderSaveTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    [InstalledCreateFact]
    public Task ASaveAroundEachOrderGoesOnToTheSameNextDay() => RunAlone(static (form, rival) =>
    {
        // The turn without a break.
        _ = rival.WaitForRequest(form);
        rival.Send(form, reply: RecordedReply);
        (string View, int Seed, byte[] Save) expected = Finish("whole");
        Assert.Contains("Day 2 gold 238", expected.View);

        // Before the reply, after it, and after each order. The last one is the next day.
        for (int doneCount = -1; doneCount <= 3; doneCount++)
        {
            Load(form, save: rival.SavePath(TestData.PlayedSaveName));
            string request = rival.WaitForRequest(form);
            if (doneCount >= 0)
            {
                rival.Send(form, reply: RecordedReply.Replace("1-1-f002790f", newValue: request, comparisonType: StringComparison.Ordinal));
            }

            for (int i = 0; i < doneCount; i++)
            {
                Press(form, button: StepButton);
                int count = i + 1;
                RunUntilQuiet(form, () => rival.States.Count(static state => state == SeatOrderState.Done) == count && rival.Status.State is "paused" or "waiting");
            }

            SeatStatus before = rival.Status;
            string save = SaveAs(form, rival: rival, name: $"break{doneCount + 1}.oasg");
            SeatStatus after = rival.Status;
            Assert.Equal((before.State, before.Request, before.Day), actual: (after.State, after.Request, after.Day));
            Assert.Equal(before.LastOrders.Select(static order => order.State), after.LastOrders.Select(static order => order.State));

            // The file of the save holds the text of the open view only, and the play holds all of them.
            string? openRequest = before.Request ?? (doneCount < 3 ? request : null);
            Assert.All(FileSeatStore.ReadJournal(FileSeatStore.CompanionOf(save)).OfType<SeatJournalEntry.Requested>(), entry => Assert.Equal(entry.Request == openRequest, actual: entry.View.Count != 0));
            Assert.All(form.SeatWatch!.Play!.Journal.OfType<SeatJournalEntry.Requested>(), static entry => Assert.NotEmpty(entry.View));

            Load(form, save: save);
            string? oldRequest = before.Request;
            SeatOrderState[] states = [.. Enumerable.Range(0, count: 3).Select(index => index < doneCount ? SeatOrderState.Done : SeatOrderState.Accepted)];
            Assert.Equal(doneCount < 0 ? [] : states, rival.States);
            if (doneCount is -1 or 3)
            {
                // The open request is asked again, and a late reply for the time before the load stays out.
                string open = rival.WaitForRequest(form);
                Assert.NotEqual(oldRequest, actual: open);
                Assert.Equal(oldRequest!.Split('-')[1..], open.Split('-')[1..]);
                rival.Send(form, reply: Reply(oldRequest, orders: EndReply));
                Assert.Equal((open, "waiting"), actual: (rival.Status.Request, rival.Status.State));
                if (doneCount == -1)
                {
                    rival.Send(form, reply: RecordedReply.Replace("1-1-f002790f", newValue: open, comparisonType: StringComparison.Ordinal));
                }
            }
            else
            {
                // The player still decides when the orders go on, and a second reply changes nothing.
                RunUntilQuiet(form, () => rival.Status.State == "paused");
                rival.Send(form, reply: Reply(request, orders: EndReply));
                Assert.Contains("already has a reply", rival.Status.RefusedReply);
                Assert.Equal(states, rival.States);
            }

            (string View, int Seed, byte[] Save) actual = Finish($"end{doneCount + 1}");
            Assert.Equal(expected.View, actual: actual.View);
            Assert.Equal(expected.Seed, actual: actual.Seed);
            Assert.Equal(expected.Save, actual: actual.Save);

            // Each order started once and was done once over the two plays.
            IReadOnlyList<SeatJournalEntry> journal = form.SeatWatch!.Play!.Journal;
            foreach (string handle in new[] { "S3.1", "A92.6", "END" })
            {
                Assert.Equal([SeatOrderState.Running, SeatOrderState.Done], [.. journal.OfType<SeatJournalEntry.Receipt>().Where(receipt => receipt.Offer == handle).Select(static receipt => receipt.State)]);
            }
        }

        (string View, int Seed, byte[] Save) Finish(string name)
        {
            Press(form, button: ResumeButton);
            RunUntilQuiet(form, () => rival.Status is { Day: 2, Request: not null });
            StrategicMap map = form.UI.Engine.StrategicMap;
            string save = rival.SavePath($"{name}.oasg");
            int seed = map.DefendersSeed;
            map.Engine.SaveHsm(save, progress: null, profile: GameProfile.WorldMap);
            return (string.Join('\n', values: rival.Status.View), seed, File.ReadAllBytes(save));
        }
    });

    [InstalledCreateFact]
    public Task ASaveWhileAnOrderRunsKeepsItOnce() => RunAlone(static (form, rival) =>
    {
        // The save of a player who leaves comes at any moment: in the frame that gives the order, and in each frame until it is done.
        foreach ((string order, string handle) in new[] { ("""{"offer":"S3.1"}""", "S3.1"), ("""{"offer":"A92.6","units":[1]}""", "A92.6") })
        {
            string? expected = null;
            int interruptedCount = 0;
            for (int frameCount = 0; expected is null || interruptedCount == frameCount; frameCount++)
            {
                Load(form, save: rival.SavePath(TestData.PlayedSaveName));
                string request = rival.WaitForRequest(form);
                rival.Send(form, reply: Reply(request, orders: order));
                SeatPlay play = form.SeatWatch!.Play!;
                play.Step();
                _ = play.Advance();
                Assert.Equal(SeatOrderState.Running, play.LastReply!.Orders[0].State);
                Run(form, count: frameCount);
                if (play.Stage != SeatStage.Running)
                {
                    break;
                }

                interruptedCount++;
                string save = rival.SavePath($"{handle}-{frameCount}.oasg");
                form.UI.Engine.SaveHsm(save, progress: null, profile: GameProfile.WorldMap);
                string whole = Finish(play);
                expected ??= whole;
                Assert.Equal(expected, actual: whole);
                Load(form, save: save);
                SeatPlay loaded = form.SeatWatch.Play!;
                loaded.Step();
                string resumed = Finish(loaded);
                Assert.True(expected == resumed, userMessage: $"{handle} after {frameCount} frames:\n{expected}\n{resumed}");
            }

            Assert.True(interruptedCount > 1, userMessage: $"{handle}: {interruptedCount}");
        }

        string Finish(SeatPlay play)
        {
            RunUntilQuiet(form, () => play.Stage == SeatStage.Waiting && play.LastReply!.Orders[0].State != SeatOrderState.Running);
            Assert.Equal(SeatOrderState.Done, play.LastReply!.Orders[0].State);

            // A load puts units that left their army on a field beside it, and they see more from there (deviations.md section 220).
            return string.Join('\n', values: play.Journal.OfType<SeatJournalEntry.Requested>().Last().View.Where(static line => !line.StartsWith("Map ", comparisonType: StringComparison.Ordinal)));
        }
    });

    [InstalledCreateFact]
    public Task ALoadIntoABusyMapNeverTurnsTheCountersBack() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        rival.Send(form, reply: RecordedReply);
        string save = SaveAs(form, rival: rival, name: "planned.oasg");

        // A window of the game is open from the load on, so frames run before the orders go on. A save is a token event of the seat that leaves them alone.
        form.UI.Engine.Hooks.BeforeStartLoadedMap = static map => map.LockExecuteEventLog();
        Load(form, save: save);
        StrategicMap map = form.UI.Engine.StrategicMap;
        SeatPlay play = form.SeatWatch!.Play!;
        Assert.Equal("watching", rival.Status.State);
        TokenExecutor executor = map.TokenManager.TokenExecutor;
        int loaded = executor.TokenCounter;
        _ = SaveAs(form, rival: rival, name: "busy.oasg");
        int newest = executor.TokenCounter;
        Assert.True(newest > loaded, userMessage: $"{loaded} {newest}");
        map.UnlockExecuteEventLog();
        RunUntilQuiet(form, () =>
        {
            Assert.True(executor.TokenCounter >= newest, userMessage: $"{executor.TokenCounter} after {newest}");
            newest = executor.TokenCounter;
            return play.Stage == SeatStage.Paused;
        });
        Assert.Equal([SeatOrderState.Accepted, SeatOrderState.Accepted, SeatOrderState.Accepted], rival.States);
    });

    [InstalledCreateFact]
    public Task AReceiptTellsWhatTheOrderDidBeforeThePlayerChangedIt() => RunAlone(static (form, rival) =>
    {
        // The player acts in the first frame in which the game takes an order, before the seat is asked again.
        SeatPlay play = Start(rival.WaitForRequest(form), order: """{"offer":"S3.1"}""");
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[PlayerId.Player1];
        City city = player.Structures.OfType<City>().First(static city => city.Production.Queue.Count != 0);
        Assert.Null(play.LastReply!.Orders[0].Offer.FindEffect(new SeatScout(map, seat: PlayerId.Player2), units: []));
        Assert.True(city.Production.DeleteProduction(0));
        CheckDone();
        Assert.Empty(city.Production.Queue);

        // Another unit in the queue is not the unit of the order.
        Assert.True(city.Produce(0, queue: false));
        RunUntilQuiet(form, () => city.Production.Queue.Count != 0 && !player.IsBusy);
        Assert.Null(play.LastReply.Orders[0].Offer.FindEffect(new SeatScout(map, seat: PlayerId.Player1), units: []));

        play = Start(rival.WaitForRequest(form), order: """{"offer":"A92.6","units":[1]}""");
        Army moved = player.Armies.First(army => army.Units.Any(unit => unit.UnitId == play.LastReply!.Orders[0].Units[0].Id));
        ArmyHexSprite sprite = moved.FindArmyHexSprite()!;
        TroopSelection ram = TroopSelection.Of(moved.Units, selected: moved.Units.Where(unit => unit.UnitId == play.LastReply!.Orders[0].Units[0].Id));
        Assert.True(ArmyHexSprite.MoveArmyMapCoordinate(sprite, units: ram, x: 98, y: 100, mapLevel: 0, force: false));
        CheckDone();

        SeatPlay Start(string request, string order)
        {
            rival.Send(form, reply: Reply(request, orders: order));
            SeatPlay started = form.SeatWatch!.Play!;
            started.Step();
            _ = started.Advance();
            Assert.Equal(SeatOrderState.Running, started.LastReply!.Orders[0].State);
            for (int i = 0; i < FrameLimit && form.UI.Engine.StrategicMap.Players[PlayerId.Player1].IsBusy; i++)
            {
                form.UI.Engine.StrategicMap.NewFrame();
            }

            return started;
        }

        void CheckDone()
        {
            RunUntilQuiet(form, () => play.Stage == SeatStage.Waiting && !player.IsBusy);
            Assert.Equal((SeatOrderState.Done, null), actual: (play.LastReply!.Orders[0].State, play.LastReply.Orders[0].Reason));
            Assert.Equal([SeatOrderState.Running, SeatOrderState.Done], play.Journal.OfType<SeatJournalEntry.Receipt>().TakeLast(2).Select(static receipt => receipt.State));
        }
    });

    [InstalledCreateFact]
    public Task ASaveWithoutItsCompanionAndANewGameStartAFreshPlay() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        rival.Send(form, reply: RecordedReply);
        string save = SaveAs(form, rival: rival, name: "kept.oasg");
        string bare = rival.SavePath("bare.oasg");
        File.Copy(save, destFileName: bare);
        Load(form, save: bare);
        Assert.False(form.SeatWatch!.Play!.Journal.OfType<SeatJournalEntry.Replied>().Any());
        Assert.Equal(request.Split('-')[1..], rival.WaitForRequest(form).Split('-')[1..]);

        // Another game took the name of the save, and the companion stayed.
        File.Copy(rival.SavePath(TestData.PlayedSaveName), destFileName: save, overwrite: true);
        Load(form, save: save);
        Assert.Empty(rival.States);
        _ = rival.WaitForRequest(form);

        // A new game in the same session, and then the save with its plan again.
        rival.Send(form, reply: Reply(rival.Status.Request!, orders: """{"offer":"S3.1"},{"offer":"END"}"""));
        string planned = SaveAs(form, rival: rival, name: "planned.oasg");
        Load(form, save: Path.Combine(InstalledSave.Root, "Scenario", "Custom", "After the Fall.HSM"));
        Assert.Equal(1, form.UI.Engine.StrategicMap.Day);
        Assert.Empty(rival.States);
        SeatJournalEntry.Started started = Assert.IsType<SeatJournalEntry.Started>(form.SeatWatch.Play!.Journal[0]);
        Assert.False(started.IsLoaded);
        Load(form, save: planned);
        Assert.Equal([SeatOrderState.Accepted, SeatOrderState.Accepted], rival.States);

        // A player who took over finds the seat in the same hands.
        Press(form, button: TakeOverButton);
        string taken = SaveAs(form, rival: rival, name: "taken.oasg");
        Load(form, save: taken);
        Assert.Equal("taken over", rival.Status.State);
        Assert.Equal([SeatOrderState.Cancelled, SeatOrderState.Cancelled], rival.States);
        Assert.Equal(1, form.UI.Engine.StrategicMap.Day);
    });
}

/// <summary>The journal of the play, and what a reply that does not fit and a program that stops do to it.</summary>
public sealed class SeatPlayJournalTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    [InstalledCreateFact]
    public Task AProgramThatStopsLeavesAGameThatGoesOn() => RunAlone(static (form, rival) =>
    {
        // A player who watches step by step is never cut off.
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        WaitLonger(form);
        Assert.Equal(("waiting", request), actual: (rival.Status.State, rival.Status.Request));

        // No reply at all: the turn ends, and the reply that comes then is late.
        Press(form, button: ResumeButton);
        RunUntilQuiet(form, () => map.Day == 2);
        form.SeatWatch!.Play!.Pause();
        Assert.Equal(request, actual: rival.Status.LastRequest);
        Assert.Equal("No orders came in 0.3 seconds. The game ends the turn of this seat.", rival.Status.LastWhy);
        Assert.Contains(rival.Status.LastWhy, collection: form.SeatWatch.Panel.Lines);
        rival.Send(form, reply: RecordedReply);
        Assert.Equal($"The reply for request {request} came too late. The game already went on without it.", rival.Status.RefusedReply);
        SeatJournalEntry.Replied entry = Assert.Single(form.SeatWatch.Play.Journal.OfType<SeatJournalEntry.Replied>());
        Assert.True(entry.IsDefault);
        Assert.Contains(form.SeatWatch.Play.Journal, filter: static item => item is SeatJournalEntry.Refused { Reason: var reason } && reason.Contains("too late", comparisonType: StringComparison.Ordinal));

        // The program stops after its reply: every accepted order runs, and the next day ends by itself. The same holds
        // when the game is saved and loaded after any of the orders.
        for (int doneCount = 0; doneCount < 3; doneCount++)
        {
            Load(form, save: rival.SavePath(TestData.PlayedSaveName));
            string open = rival.WaitForRequest(form);
            rival.Send(form, reply: RecordedReply.Replace("1-1-f002790f", newValue: open, comparisonType: StringComparison.Ordinal));
            for (int i = 0; i < doneCount; i++)
            {
                Press(form, button: StepButton);
                int count = i + 1;
                RunUntilQuiet(form, () => rival.States.Count(static state => state == SeatOrderState.Done) == count && rival.Status.State == "paused");
            }

            Load(form, save: SaveAs(form, rival: rival, name: $"stop{doneCount}.oasg"));
            StrategicMap loaded = form.UI.Engine.StrategicMap;
            Press(form, button: ResumeButton);
            RunUntilQuiet(form, () => loaded.Day == 3);
            IReadOnlyList<SeatJournalEntry> journal = form.SeatWatch.Play!.Journal;
            Assert.Equal([false, true], [.. journal.OfType<SeatJournalEntry.Replied>().Select(static reply => reply.IsDefault)]);
            Assert.Equal(["S3.1", "A92.6", "END", "END"], [.. journal.OfType<SeatJournalEntry.Receipt>().Where(static receipt => receipt.State == SeatOrderState.Done).Select(static receipt => receipt.Offer)]);
        }
    }, waitLimit: TimeSpan.FromSeconds(0.3));

    [InstalledCreateFact]
    public Task TwoRepliesThatDoNotFitEndTheTurn() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Press(form, button: ResumeButton);

        // One wrong name costs its order. The others run, and the turn stays open.
        rival.Send(form, reply: Reply(request, orders: """{"offer":"M.75"},{"offer":"S99.9"},{"offer":"S99.9"},{"offer":"END"}"""));
        string first = request;
        RunUntilQuiet(form, () => rival.Status.Request is { } next && next != first);
        request = rival.Status.Request!;
        Assert.Equal((1, 75), (map.Day, map.Players[PlayerId.Player1].MagicControl.ResearchPercentage));
        Assert.Equal([SeatOrderState.Done, SeatOrderState.Refused, SeatOrderState.Stopped], rival.States);
        Assert.Equal(("S99.9", SeatText.NoSuchOffer), (rival.Status.LastOrders[1].Offer, rival.Status.LastOrders[1].Reason));

        // A wrong name that is only the subject of other orders does not stop them.
        string subject = rival.Status.Offers.First(static offer => offer.StartsWith('S') && !offer.EndsWith(".stop", comparisonType: StringComparison.Ordinal)).Split('.')[0];
        string build = rival.Status.Offers.First(offer => offer.StartsWith($"{subject}.", comparisonType: StringComparison.Ordinal) && !offer.EndsWith(".stop", comparisonType: StringComparison.Ordinal));
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{subject}}"},{"offer":"{{build}}"},{"offer":"END"}"""));
        string second = request;
        RunUntilQuiet(form, () => rival.Status.Request is { } next && next != second);
        request = rival.Status.Request!;
        Assert.Equal([SeatOrderState.Refused, SeatOrderState.Done, SeatOrderState.Stopped], rival.States);

        // A reply for another request is no try for this one.
        rival.Send(form, reply: Reply("7-00000000", orders: EndReply));
        rival.Send(form, reply: Reply(request, orders: """{"offer":"S99.9"}"""));
        Assert.Equal(request, actual: rival.Status.Request);
        rival.Send(form, reply: """{"request": """);
        Assert.Equal(request, actual: rival.Status.LastRequest);
        Assert.Equal("2 replies did not fit. The game ends the turn of this seat.", rival.Status.LastWhy);
        RunUntilQuiet(form, () => map.Day == 2 && rival.Status.Request is not null);

        // The next request has its two tries again.
        rival.Send(form, reply: "no reply");
        Assert.Equal("waiting", rival.Status.State);
    });

    [InstalledCreateFact]
    public async Task ARecordedRunGoesTheSameWayWithoutTheProgram()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-seat-");
        try
        {
            string first = Path.Combine(folder.FullName, "first"), replay = Path.Combine(folder.FullName, "replay"), changed = Path.Combine(folder.FullName, "changed");
            _ = Directory.CreateDirectory(first);
            _ = await RunHeadless(first);
            string journal = Path.Combine(first, "run", "seat-journal.jsonl");
            string log = await Replay(replay, source: journal, isComplete: true);
            Assert.DoesNotContain("refused", log);
            Assert.Contains("the seat starts anew: ", log);
            foreach (string name in new[] { "day-01.asg", "day-02.asg", "day-03.asg", "day-03.asg.seat.json", "events.jsonl", "trace.jsonl", "segments.jsonl", "seat-journal.jsonl" })
            {
                Assert.True(File.ReadAllBytes(Path.Combine(first, "run", name)).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(replay, "run", name))), userMessage: name);
            }

            // A record that ends too early stops the run with the request that has no decision.
            string part = Path.Combine(folder.FullName, "part.jsonl");
            await File.WriteAllLinesAsync(part, contents: File.ReadLines(journal).Where(static line => !line.Contains("\"day\":2", comparisonType: StringComparison.Ordinal)));
            Assert.Contains("The recorded decisions have no reply for request 1-2-", await Replay(changed, source: part, isComplete: false));

            // A decision of a day that the run finished and that nobody asked for shows another course.
            string longer = Path.Combine(folder.FullName, "longer.jsonl");
            await File.WriteAllLinesAsync(longer, contents:
            [
                .. File.ReadLines(journal),
                .. File.ReadLines(journal).Where(static line => line.Contains("\"request\":\"1-1-", comparisonType: StringComparison.Ordinal))
                    .Select(static line => line.Replace("\"1-1-", newValue: "\"1-9-", comparisonType: StringComparison.Ordinal).Replace("\"decision\":1,", newValue: "\"decision\":9,", comparisonType: StringComparison.Ordinal)),
            ]);
            Assert.Contains("The record has a reply for request 1-9-f002790f on day 1, and this run never asked for it.", await Replay(Path.Combine(folder.FullName, "other"), source: longer, isComplete: false));
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        static async Task<string> Replay(string folder, string source, bool isComplete)
        {
            _ = Directory.CreateDirectory(folder);
            using Process process = StartHeadless(folder, seatArguments: ["--model-replay", source]);
            Task<string> stderr = process.StandardError.ReadToEndAsync();
            string log = await process.StandardOutput.ReadToEndAsync() + await stderr;
            await process.WaitForExitAsync();
            Assert.True(process.ExitCode == 0 == isComplete, userMessage: log);
            Assert.False(Directory.Exists(Path.Combine(folder, "seat")));
            return log;
        }
    }

    [Fact]
    public void AJournalEntryReadsBackAsItWasWritten()
    {
        SeatUnit scout = new(94, Name: "Elven Scout");
        SeatJournalEntry[] entries =
        [
            new SeatJournalEntry.Started(Play: 2, Seat: 1, Day: 3, IsLoaded: true),
            new SeatJournalEntry.Requested("2-7-00c0ffee", Decision: 7, Day: 3, View: ["Day 3", "END"]),
            new SeatJournalEntry.Refused("2-7-00c0ffee", Reason: "No.", Usage: new SeatUsage(1, Cost: 0.5m), IsUnused: true),
            new SeatJournalEntry.Replied("2-7-00c0ffee", IsDefault: false, Why: "Go \u2192 north.", Orders:
            [
                new SeatJournalEntry.PlannedOrder { Offer = new SeatBuildOffer("S3.1", subject: "S3", place: new MapCoordinate(1, Y: 2, MapLevel: 0), placeName: "Toadwood", slot: 1, unitIndex: 5, unitName: "Elf Swordsman") },
                new SeatJournalEntry.PlannedOrder { Offer = new SeatStepOffer("A92.6", subject: "A92", source: new MapCoordinate(3, Y: 4, MapLevel: 1), target: new MapCoordinate(3, Y: 3, MapLevel: 1), units: [new SeatUnit(7, Name: "Lundar"), scout]), Units = [scout] },
                new SeatJournalEntry.PlannedOrder { Offer = new SeatEndOffer(3) },
            ]),
            new SeatJournalEntry.Receipt("2-7-00c0ffee", Offer: "S3.1", State: SeatOrderState.Refused, Reason: "Not enough gold."),
            new SeatJournalEntry.Dropped("2-7-00c0ffee", Reason: SeatText.CancelledByPlayer),
        ];
        string[] lines = [.. entries.Select(static entry => JsonSerializer.Serialize(entry, options: SeatJson.LineOptions))];
        SeatJournalEntry[] read = [.. lines.Select(static line => JsonSerializer.Deserialize<SeatJournalEntry>(line, options: SeatJson.LineOptions)!)];
        Assert.Equal(lines, read.Select(static entry => JsonSerializer.Serialize(entry, options: SeatJson.LineOptions)));
        SeatJournalEntry.Replied reply = Assert.IsType<SeatJournalEntry.Replied>(read[3]);
        Assert.Equal("Build Elf Swordsman in Toadwood", reply.Orders[0].Offer.Describe([]));
        Assert.Equal("Move Elven Scout to 3,3", reply.Orders[1].Offer.Describe(reply.Orders[1].Units));
        Assert.Equal(94, reply.Orders[1].Units[0].Id);
        Assert.Equal((0.5m, true), (Assert.IsType<SeatJournalEntry.Refused>(read[2]).Usage?.Cost, Assert.IsType<SeatJournalEntry.Refused>(read[2]).IsUnused));

        // A reply that is no reply still says what it cost, when that part of it can be read.
        Assert.Equal([0.5m, null, null], new[] { """{"orders":1,"usage":{"cost":0.5}}""", """{"usage":1}""", "{" }.Select(static text => SeatReplyDocument.Read(text) is { Document: null, Usage: var usage } ? usage?.Cost : -1));
        Assert.True(reply.Orders[2].Offer.EndsTurn);
    }

    // An offer that the journal cannot hold fails here. At a load its companion is only left out.
    [Fact]
    public void EachKindOfOfferReadsBackAsItWasWritten()
    {
        Type[] kinds = [.. typeof(SeatOffer).Assembly.GetTypes().Where(static type => type.IsSubclassOf(typeof(SeatOffer)) && !type.IsAbstract)];
        Assert.Contains(typeof(SeatBuildOffer), collection: kinds);
        foreach (Type kind in kinds)
        {
            int count = 0;
            ParameterInfo[] parameters = Assert.Single(kind.GetConstructors()).GetParameters();
            SeatOffer offer = (SeatOffer)Activator.CreateInstance(kind, args: [.. parameters.Select(parameter => Sample(parameter.ParameterType, number: ++count))])!;
            string text = JsonSerializer.Serialize(offer, options: SeatJson.LineOptions);
            SeatOffer read = JsonSerializer.Deserialize<SeatOffer>(text, options: SeatJson.LineOptions)!;
            Assert.Equal(kind, actual: read.GetType());
            Assert.Equal(text, actual: JsonSerializer.Serialize(read, options: SeatJson.LineOptions));
            foreach (ParameterInfo parameter in parameters)
            {
                PropertyInfo? property = kind.GetProperty(parameter.Name!, bindingAttr: BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                Assert.True(property is not null, userMessage: $"{kind.Name} has no public property for {parameter.Name}.");
                if (parameter.ParameterType != typeof(SeatParley))
                {
                    Assert.Equal(property.GetValue(offer), actual: property.GetValue(read));
                }
            }
        }

        static object Sample(Type type, int number) => type == typeof(string) ? $"text {number}"
            : type == typeof(int) ? number
            : type == typeof(bool) ? true
            : type == typeof(SeatGoalKind) ? SeatGoalKind.Hold
            : type == typeof(SeatOverture) ? SeatOverture.Alliance
            : type == typeof(SeatTarget) ? new SeatTarget($"P{number} a town", Place: new MapCoordinate(number, Y: 2, MapLevel: 0), Site: number, IsOwnerKnown: true, Owner: 2)
            : type == typeof(SeatPrey) ? new SeatPrey($"E{number}", Place: new MapCoordinate(number, Y: 3, MapLevel: 0), Contact: number, Site: null, UnitCount: 4)
            : type == typeof(SeatParley) ? new SeatParley($"E{number}", Place: new MapCoordinate(number, Y: 3, MapLevel: 0), Contact: number, Site: null, Gold: 90, Joiners: [new SeatUnit(number, Name: $"unit {number}")])
            : type == typeof(SeatSpellTarget) ? new SeatSpellTarget($"E{number}", Name: $"E{number}", Place: new MapCoordinate(number, Y: 3, MapLevel: 0), Unit: 5, Contact: number)
            : type == typeof(MapCoordinate) ? new MapCoordinate(number, Y: number + 1, MapLevel: 1)
            : type == typeof(SeatUnit) ? new SeatUnit(number, Name: $"unit {number}")
            : type == typeof(IReadOnlyList<SeatUnit>) ? new SeatUnit[] { new(number, Name: $"unit {number}") }
            : type == typeof(IReadOnlyList<SeatSkill>) ? new SeatSkill[] { new("attack +1", Cost: 5, Kind: SeatSkillKind.Attack), new("Archery", Cost: 10, Kind: SeatSkillKind.Ability, Ability: 7) }
            : type == typeof(IReadOnlyList<int>) ? new[] { 1, 0, 0 }
            : throw new InvalidOperationException($"Add a sample of {type} for the new kind of offer.");
    }

    [Fact]
    public void AHeldJournalGetsItsLinesAfterANewPlayStarted()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-seat-");
        try
        {
            FileSeatStore store = FileSeatStore.InFolder(folder.FullName);
            SeatJournalEntry[] first = [new SeatJournalEntry.Started(Play: 1, Seat: 1, Day: 1, IsLoaded: false), new SeatJournalEntry.Refused(null, Reason: "No.")];
            string journal = Path.Combine(folder.FullName, "journal-1.jsonl");
            store.StartJournal([]);

            // FileShare.None holds the file on each platform: .NET takes an advisory lock where the system has no mandatory one.
            using (new FileStream(journal, mode: FileMode.Open, access: FileAccess.Read, share: FileShare.None))
            {
                store.Append(first[0]);
                store.StartJournal([]);
                store.Append(first[1]);
            }

            store.Append(first[1]);
            Assert.Equal([first[0]], FileSeatStore.ReadJournal(journal));
            Assert.Equal([first[1], first[1]], FileSeatStore.ReadJournal(Path.Combine(folder.FullName, "journal-2.jsonl")));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}

public abstract partial class SeatPlayTestBase
{
    private protected const string StepButton = "Seat01Btn";
    private protected const string ResumeButton = "Seat00Btn";
    private protected const string TakeOverButton = "Seat10Btn";
    private protected const string EndReply = """{"offer":"END"}""";

    // The player saves through the game, which writes the file in one of the next frames.
    private protected static string SaveAs(MainForm form, Rival rival, string name)
    {
        string save = rival.SavePath(name);
        Assert.True(form.UI.Engine.StrategicMap.SaveGame(save));
        RunUntil(form, () => File.Exists(FileSeatStore.CompanionOf(save)));
        Run(form, count: 2);
        return save;
    }

    // The notice of a new turn belongs to the player, and it holds the game.
    private protected static void RunUntilQuiet(MainForm form, Func<bool> isReached) => RunUntil(form, () =>
    {
        form.UI.NewTurnDialog.Window.Visible = false;
        return isReached();
    });

    private protected static void WaitLonger(MainForm form)
    {
        long started = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(0.6))
        {
            Run(form, count: 1);
        }
    }
}
