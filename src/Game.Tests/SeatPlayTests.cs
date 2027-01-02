using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Headless;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>
/// A seat that another program plays through two files (deviations.md section 363), on the save After the Fall with
/// seed 229. Each game runs in its own process, so the engine stays off the shared fixture.
/// </summary>
public sealed class SeatPlayTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    [InstalledCreateFact]
    public async Task TheWorkedTurnEndsTheSameInTheWindowAndInTheHeadlessHost()
    {
        if (IsChild())
        {
            Play(PlayWorkedTurn);
            return;
        }

        string[] windows = [ViewOf(await RunChild()), ViewOf(await RunChild())];
        string[] headless = [await RunHeadless(), await RunHeadless()];
        Assert.Contains("Day 2 gold 238 income 17 upkeep 14 mana 15", windows[0]);
        Assert.Contains(" days left, pays ", windows[0]);
        Assert.Contains("A92 98,100,0 0 Leader Lundar/10/36, 1 Battering Ram/10/20, 2 Elf Archer/5/26", windows[0]);
        Assert.Contains("A94 97,99,0 0 Elven Scout/7/36", windows[0]);
        Assert.Equal(windows[0], actual: windows[1]);
        Assert.Equal(windows[0], actual: headless[0]);
        Assert.Equal(windows[0], actual: headless[1]);

        static string ViewOf(string log) => JsonSerializer.Deserialize<string>(log.Split('\n').Select(static line => line.Trim()).First(static line => line.StartsWith(ViewMarker, comparisonType: StringComparison.Ordinal))[ViewMarker.Length..])!;
    }

    [InstalledCreateFact]
    public Task AReplyThatDoesNotFitIsRefusedAndTheGameKeepsWaiting() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (int Seed, int Frame, int Gems) before = Snapshot(map);
        Refuse(Reply("7-00000000", orders: """{"offer":"END"}"""), reason: "request 7-00000000, and the open request is");
        Refuse("""{"request": """, reason: "not the expected JSON");
        Refuse(RecordedReply.Replace("\"why\"", newValue: "\"goal\"", comparisonType: StringComparison.Ordinal), reason: "not the expected JSON");
        Refuse(Reply(request, orders: ""), reason: "no orders");
        Refuse(Reply(request, orders: """{"offer":"S99.9"}"""), reason: "no offer S99.9");
        Refuse(Reply(request, orders: """{"offer":"A92.6","units":[1]},{"offer":"A92.1","units":[1]}"""), reason: "Elven Scout already has an order");
        Refuse(Reply(request, orders: """{"offer":"A92.6","units":[9]}"""), reason: "no unit 9");
        Refuse(Reply(request, orders: """{"offer":"END"},{"offer":"S3.1"}"""), reason: "after the end of the turn");
        Assert.Equal(before, actual: Snapshot(map));

        // With a wrong name only the end of the turn would run, so the program tries again.
        Refuse(Reply(request, orders: """{"offer":"S99.9"},{"offer":"END"}"""), reason: "no offer S99.9");

        // The reply that fits waits for the player. A second one changes nothing.
        rival.Send(form, reply: RecordedReply);
        Assert.Equal("paused", rival.Status.State);
        rival.Send(form, reply: Reply(request, orders: """{"offer":"END"}"""));
        Assert.Contains($"Request {request} already has a reply", rival.Status.RefusedReply);
        Assert.Equal(["S3.1", "A92.6", "END"], rival.Status.LastOrders.Select(static order => order.Offer));
        Assert.All(rival.Status.LastOrders, static order => Assert.Equal(SeatOrderState.Accepted, order.State));
        Assert.Equal(before, actual: Snapshot(map));

        void Refuse(string text, string reason)
        {
            rival.Send(form, reply: text);
            SeatStatus status = rival.Status;
            Assert.Equal("waiting", status.State);
            Assert.Equal(request, actual: status.Request);
            Assert.Contains(reason, status.RefusedReply);
        }
    });

    [InstalledCreateFact]
    public Task StepRunsOneOrderAndThePauseHoldsTheEndOfTheTurn() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[PlayerId.Player1];
        rival.Send(form, reply: RecordedReply);
        Press(form, button: "Seat01Btn");
        RunUntil(form, () => rival.Status is { State: "paused", LastOrders: [{ State: SeatOrderState.Done }, ..] });
        Assert.Equal([SeatOrderState.Done, SeatOrderState.Accepted, SeatOrderState.Accepted], rival.States);
        Assert.Equal(235, player.Gems);
        Press(form, button: "Seat01Btn");
        RunUntil(form, () => rival.Status is { State: "paused", LastOrders: [_, { State: SeatOrderState.Done }, ..] });
        Assert.Equal([SeatOrderState.Done, SeatOrderState.Done, SeatOrderState.Accepted], rival.States);

        // The turn does not end, however long the player looks.
        (int Seed, int Frame, int Gems) before = Snapshot(map);
        Run(form, count: 50);
        Assert.Equal(before, actual: Snapshot(map));
        Assert.Equal(1, map.Day);
        Press(form, button: "Seat00Btn");
        RunUntil(form, () => map.Day == 2);
        Assert.Equal(SeatOrderState.Done, rival.States[2]);
    });

    [InstalledCreateFact]
    public Task AStepThatItsReplyDoesNotNeedStartsNothingOfTheNextReply() => RunAlone(static (form, rival) =>
    {
        // The last order runs when the player presses Step once more.
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        rival.Send(form, reply: Reply(request, orders: """{"offer":"A92.6","units":[1]}"""));
        PressDuringOrder();
        string second = WaitForNext(request);
        AssertHeld(second);

        // The player gives an order between the press of Step and the frame that runs it.
        string third = WaitForNext(second);
        rival.Send(form, reply: Reply(third, orders: """{"offer":"A94.6"},{"offer":"END"}"""));
        Click(form, button: "Seat01Btn");
        ArmyHexSprite army = map.Players[PlayerId.Player1].Armies[0].FindArmyHexSprite()!;
        (int x, int y) = HexGeometry.CenterHexNumberToHex(army.HexX, army.HexY, hexNumber: 4);
        Assert.True(ArmyHexSprite.MoveArmyMapCoordinate(army, units: TroopSelection.Of(army.Army.Units, selected: [army.Army.Units[1]]), x, y, mapLevel: army.HexLevel, force: false));
        Assert.All(form.SeatWatch!.Play!.LastReply!.Orders, static order => Assert.Equal(SeatOrderState.Cancelled, order.State));
        AssertHeld(WaitForNext(third));

        void PressDuringOrder()
        {
            Press(form, button: "Seat01Btn");
            Assert.Equal(SeatOrderState.Running, form.SeatWatch!.Play!.LastReply!.Orders[0].State);
            Press(form, button: "Seat01Btn");
            Assert.Equal(SeatOrderState.Running, form.SeatWatch.Play.LastReply.Orders[0].State);
        }

        string WaitForNext(string previous)
        {
            RunUntil(form, () => rival.Status.Request is { } next && next != previous);
            return rival.Status.Request!;
        }

        // The end of the turn waits for a Step of its own. The player then drops it, and a new view follows.
        void AssertHeld(string open)
        {
            rival.Send(form, reply: Reply(open, orders: """{"offer":"END"}"""));
            Run(form, count: 30);
            Assert.Equal("paused", rival.Status.State);
            Assert.Equal([SeatOrderState.Accepted], rival.States);
            Assert.Equal(1, map.Day);
            Press(form, button: "Seat10Btn");
            Press(form, button: "Seat01Btn");
        }
    });

    [InstalledCreateFact]
    public Task AnOrderThatBecameIllegalStopsTheEndOfTheTurn() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        rival.Send(form, reply: RecordedReply);
        map.Players[PlayerId.Player1].SetGems(0);
        Press(form, button: "Seat00Btn");
        RunUntil(form, () => rival.Status.Request is { } next && next != request);
        Assert.Equal([SeatOrderState.Refused, SeatOrderState.Done, SeatOrderState.Stopped], rival.States);
        Assert.Equal("Not enough gold.", rival.Status.LastOrders[0].Reason);
        Assert.Equal(SeatText.StoppedByFailure, rival.Status.LastOrders[2].Reason);
        Assert.Equal(1, map.Day);
    });

    [InstalledCreateFact]
    public Task AnOrderOfThePlayerCancelsTheRestAndTakeOverLeavesTheTurnToThePlayer() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        rival.Send(form, reply: RecordedReply);
        Press(form, button: "Seat01Btn");
        RunUntil(form, () => rival.Status is { State: "paused", LastOrders: [{ State: SeatOrderState.Done }, ..] });

        ArmyHexSprite army = map.Players[PlayerId.Player1].Armies[0].FindArmyHexSprite()!;
        (int x, int y) = HexGeometry.CenterHexNumberToHex(army.HexX, army.HexY, hexNumber: 4);
        TroopSelection ram = TroopSelection.Of(army.Army.Units, selected: [army.Army.Units[2]]);
        Assert.True(ArmyHexSprite.MoveArmyMapCoordinate(army, units: ram, x, y, mapLevel: army.HexLevel, force: false));
        Assert.Equal([SeatOrderState.Done, SeatOrderState.Cancelled, SeatOrderState.Cancelled], [.. form.SeatWatch!.Play!.LastReply!.Orders.Select(static order => order.State)]);
        RunUntil(form, () => rival.Status.Request is { } next && next != request);
        Assert.Equal("Battering Ram", map.MapContainer[army.HexLevel].GetField(x, y).FindArmyHexSprite()!.Army.Units[0].GetName());
        Assert.Equal(SeatText.CancelledByPlayer, rival.Status.LastOrders[2].Reason);

        string second = rival.Status.Request!;
        Press(form, button: "Seat10Btn");
        int frame = map.Frame;
        Run(form, count: 5);
        Assert.Equal(frame + 5, actual: map.Frame);
        Assert.Equal("taken over", rival.Status.State);
        rival.Send(form, reply: Reply(second, orders: """{"offer":"END"}"""));
        Assert.Contains("the open request is none", rival.Status.RefusedReply);
        Assert.Equal(1, map.Day);
        Press(form, button: "Seat00Btn");
        Run(form, count: 2);
        Assert.NotEqual(second, actual: rival.WaitForRequest(form));
    });

    [InstalledCreateFact]
    public Task TheViewDoesNotChangeWithWhatTheSeatCannotSee() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId seat = PlayerId.Player1;

        // The units at home see what hides, so an army of the seat without that gift stands far away.
        ArmyHexSprite outpost = Raise(map, player: seat, isConcealed: false);
        MapField center = map.MapContainer[0].Fields.ToArray().First(field => field.HexX is > 10 and < 80 && field.HexY is > 10 and < 80
            && IsFreeGrass(new HexPosition(field.HexX, field.HexY)) && Path(field.HexX, field.HexY).All(IsFreeGrass));
        HexPosition[] fields = Path(center.HexX, center.HexY);
        Assert.True(map.PlaceHex(outpost, center.HexX, center.HexY, mapLevel: 0));
        outpost.Army.UpdateExploration();
        outpost.Army.UpdateUnfog();
        Run(form, count: 1);
        string[] before = View();

        // Under the fog: the army and the treasury of a computer player.
        MapField fogged = map.MapContainer[0].Fields.ToArray().First(field => field.HexX > 10 && field.HexY > 10 && IsFreeGrass(new HexPosition(field.HexX, field.HexY)) && map.FoggedForPlayer(field.HexX, field.HexY, mapLevel: 0, player: seat));
        Assert.True(map.PlaceHex(Raise(map, player: PlayerId.Player2, isConcealed: false), fogged.HexX, fogged.HexY, mapLevel: 0));
        map.Players[PlayerId.Player2].SetGems(map.Players[PlayerId.Player2].Gems + 1_000);
        Assert.Equal(before, View());

        // On a field that the outpost sees, two steps away: a unit that hides on grass. Every unit detects what stands beside it.
        ArmyHexSprite concealed = Raise(map, player: PlayerId.Player2, isConcealed: true);
        Place(concealed, place: fields[1]);
        Assert.False(map.FoggedForPlayer(fields[1].X, fields[1].Y, mapLevel: 0, player: seat));
        Assert.True(concealed.Army.FullyConcealed);
        Assert.Equal(before, View());

        // Beside the outpost both kinds show themselves.
        ArmyHexSprite visible = Raise(map, player: PlayerId.Player2, isConcealed: false);
        Assert.True(visible.Army.AddUnit(NewUnit(map, player: PlayerId.Player2, isConcealed: true)));
        Place(visible, place: fields[0]);
        string contact = Assert.Single(View().Except(before), line => line.Contains($" {map.Players[PlayerId.Player2].GetName()} (no relation yet) {fields[0].X},{fields[0].Y},0 seen now: ", comparisonType: StringComparison.Ordinal));
        Assert.StartsWith("E", contact);

        bool IsFreeGrass(HexPosition place)
        {
            MapField field = map.MapContainer[0].GetField(place.X, place.Y);
            return field.TryGetTerrain() is TerrainType.Grass && outpost.Army.CanPlace(place.X, place.Y, mapLevel: 0) && field.FindArmyHexSprite() is null && field.FindNoneTransparentHexSprite<Structure>() is null;
        }

        // The next two fields to the south-east.
        HexPosition[] Path(int x, int y)
        {
            HexPosition next = HexGeometry.CenterHexNumberToHex(x, y, hexNumber: 3);
            return [next, HexGeometry.CenterHexNumberToHex(next.X, next.Y, hexNumber: 3)];
        }

        void Place(ArmyHexSprite army, HexPosition place)
        {
            Assert.True(map.PlaceHex(army, place.X, place.Y, mapLevel: 0));
            Run(form, count: 1);
        }

        string[] View() => [.. SeatView.Read(Watch(map), play: 1, decision: 1).Lines];
    });

    [InstalledCreateFact]
    public Task AReplyForAnotherGameStaysOut() => RunAlone(static (form, rival) =>
    {
        // A file that lies there before the first request.
        _ = Directory.CreateDirectory(rival.Folder);
        rival.Write(RecordedReply);
        string request = rival.WaitForRequest(form);
        Run(form, count: 2);
        Assert.Equal("waiting", rival.Status.State);
        Assert.Empty(rival.Status.LastOrders);
        Assert.False(File.Exists(Path.Combine(rival.Folder, FileSeatExchange.ReplyName)));

        // The player loads the same position while a reply lies there, and while a reply waits for the player.
        string second = LoadStart(writesFirst: true);
        Assert.Equal("waiting", rival.Status.State);
        Assert.Empty(rival.Status.LastOrders);
        Assert.NotEqual(request, actual: second);
        Assert.Equal(request.Split('-')[^1], actual: second.Split('-')[^1]);
        rival.Send(form, reply: RecordedReply);
        Assert.Contains($"for request {request}, and the open request is {second}", rival.Status.RefusedReply);
        rival.Send(form, reply: RecordedReply.Replace(request, newValue: second, comparisonType: StringComparison.Ordinal));
        Assert.Equal("paused", rival.Status.State);
        SeatPlay left = form.SeatWatch!.Play!;
        string third = LoadStart(writesFirst: false);
        Assert.NotEqual(second, actual: third);
        Assert.Empty(rival.Status.LastOrders);
        Assert.Null(rival.Status.RefusedReply);
        Assert.All(left.LastReply!.Orders, static order => Assert.Equal(SeatOrderState.Cancelled, order.State));
        Assert.True(form.SeatWatch.Panel.Window.Visible);

        string LoadStart(bool writesFirst)
        {
            if (writesFirst)
            {
                rival.Write(RecordedReply);
            }

            Load(form, save: rival.SavePath(TestData.PlayedSaveName));
            return rival.WaitForRequest(form);
        }

        // Back to the title.
        form.UI.Engine.StrategicMap.ExecuteExitGame();
        RunUntil(form, () => form.UI.Engine.StrategicMapOrNull is null);
        Run(form, count: 1);
        Assert.Equal("closed", rival.Status.State);
        Assert.False(form.SeatWatch.Panel.Window.Visible);
    });

    [InstalledCreateFact]
    public Task OtherKindsOfGamesAreRefusedWithAText() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Assert.Null(SeatPlay.Refusal(map, seat: 1));
        Assert.Equal("No human player has seat 2 on this map.", SeatPlay.Refusal(map, seat: 2));
        map.TurnTime = 5;
        Assert.Equal(SeatText.NoTurnTimer, SeatPlay.Refusal(map, seat: 1));
        map.TurnTime = 0;
        map.ConnectionType = PlayerConnectionType.Email;
        Assert.Equal(SeatText.OnlyLocalGames, SeatPlay.Refusal(map, seat: 1));
        map.ConnectionType = PlayerConnectionType.Local;
        typeof(StrategicMap).GetProperty(nameof(StrategicMap.PlayMode))!.SetValue(map, value: PlayMode.Simultaneous);
        Assert.Equal(SeatText.OnlyClassicTurns, SeatPlay.Refusal(map, seat: 1));
        using SeatPlay play = new(map, seat: 1, exchange: new FileSeatExchange(Path.Combine(rival.Folder, "other")), store: FileSeatStore.InFolder(Path.Combine(rival.Folder, "other")), isPaused: true, waitLimit: null);
        Assert.True(play.Advance());
        Assert.Equal(SeatText.OnlyClassicTurns, play.StageText);
    });

    [InstalledCreateFact]
    public Task ThePanelFitsASmallWindow() => RunAlone(static (form, rival) => CheckPanel(form, rival));

    [InstalledCreateFact]
    public Task ThePanelFitsAWideWindow() => RunAlone(static (form, rival) => CheckPanel(form, rival), width: 1_280, height: 720);

    [InstalledCreateFact]
    public async Task AHeadlessRunWithoutTheSeatSaysSo()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-seat-");
        try
        {
            using Process process = StartHeadless(folder.FullName, seat: "2");
            string log = await process.StandardOutput.ReadToEndAsync() + await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            Assert.NotEqual(0, process.ExitCode);
            Assert.Contains("No human player has seat 2 on this map.", log);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>
    /// The computer plays the human seat of the small map. Independents attack a party of the seat on day 4. The window that
    /// asks for the kind of battle has nobody to answer it, and the attack then ended without a battle, each day again.
    /// </summary>
    [InstalledCreateFact]
    public async Task AnAttackOnASeatThatTheComputerPlaysIsABattle()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-seat-");
        try
        {
            using Process process = StartHeadless(folder.FullName, load: Path.Combine(TestData.Directory!, "own-maps", "three-banks.owm"), turns: 5, arguments: ["--cpu-humans"]);
            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            string log = await process.StandardError.ReadToEndAsync() + await stdout;
            await process.WaitForExitAsync();
            Assert.True(process.ExitCode == 0, userMessage: log);
            string[] attacks = [.. File.ReadLines(Path.Combine(folder.FullName, "run", "trace.jsonl")).Where(static line => line.Contains(nameof(ArmyCombatMoveTokenEvent)))];
            Assert.NotEmpty(attacks);
            string last = Directory.EnumerateFiles(Path.Combine(folder.FullName, "run", "Save")).Order(StringComparer.Ordinal).Last();
            Assert.Contains($"\"{nameof(CombatEventLog)}\"", File.ReadAllText(last));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void OnlyAQuestionWithoutAnAnswerGetsOne()
    {
        CombatTypeRequestEventLog open = new(null, holder: EngineFixture.Engine);
        OpenQuestions.Answer(open);
        Assert.Equal(CombatType.Fast, open.CombatType);
        CombatTypeRequestEventLog chosen = new(null, holder: EngineFixture.Engine);
        chosen.Select(CombatType.Tactical);
        OpenQuestions.Answer(chosen);
        Assert.Equal(CombatType.Tactical, chosen.CombatType);
    }

    [Fact]
    public void TheOptionNeedsASeatAndAFolder()
    {
        string[] run = ["--game-root", "game", "--load", "save.oasg", "--turns", "1", "--out", "out"];
        Assert.Null(HostRequest.Parse(run).ModelSeat);
        SeatRequest request = HostRequest.Parse([.. run, "--model-seat", "3", "--model-files", "files"]).ModelSeat!;
        Assert.Equal(3, request.Seat);
        Assert.Null(request.WaitLimit);
        Assert.Equal(TimeSpan.FromSeconds(4), HostRequest.Parse([.. run, "--model-seat", "3", "--model-files", "files", "--model-wait", "4"]).ModelSeat!.WaitLimit);
        Assert.Equal(SeatRequest.DefaultWaitLimit, SeatRequest.From("3", directory: "files", waitSeconds: null, defaultWaitLimit: SeatRequest.DefaultWaitLimit)!.WaitLimit);
        Assert.Null(SeatRequest.From("3", directory: "files", waitSeconds: "0", defaultWaitLimit: SeatRequest.DefaultWaitLimit)!.WaitLimit);
        Assert.Equal(SeatRequest.NeedsSeconds, Assert.Throws<ArgumentException>(() => HostRequest.Parse([.. run, "--model-wait", "4"])).Message);
        Assert.Equal(SeatRequest.NeedsSeconds, Assert.Throws<ArgumentException>(() => HostRequest.Parse([.. run, "--model-seat", "3", "--model-files", "files", "--model-wait", "soon"])).Message);
        _ = Assert.Throws<ArgumentException>(() => HostRequest.Parse([.. run, "--model-seat", "3", "--model-files", "files", "--model-replay", "journal.jsonl"]));
        _ = Assert.Throws<ArgumentException>(() => HostRequest.Parse([.. run, "--model-save-day", "2"]));
        Assert.Equal(SeatRequest.NeedsBoth, Assert.Throws<ArgumentException>(() => HostRequest.Parse([.. run, "--model-seat", "3"])).Message);
        Assert.Equal(SeatRequest.NeedsBoth, Assert.Throws<ArgumentException>(() => HostRequest.Parse([.. run, "--model-files", "files"])).Message);
        Assert.Equal(SeatRequest.NeedsBoth, Assert.Throws<ArgumentException>(() => HostRequest.Parse([.. run, "--model-seat", "13", "--model-files", "files"])).Message);
        _ = Assert.Throws<ArgumentException>(() => HostRequest.Parse([.. run, "--model-seat", "3", "--model-files", "files", "--cpu-humans"]));
    }

    // The data has the signs as escapes, because a runner prints it as the name of the test.
    [Theory]
    [InlineData(@"Go \u2192 north\u202fnow \u2212 \u201efast\u201f", "Go -> north now - \"fast\"")]
    [InlineData(@"a\u2013b \u201cc\u201d d\u2026 \u00e9", @"a\u2013b \u201cc\u201d d\u2026 \u00e9")]
    [InlineData(@"\u4e2d \ud83d\ude00\n!", "? ? !")]
    public void ThePanelShowsCommonSignsInTheirPlainForm(string line, string expected)
        => Assert.Equal(Regex.Unescape(expected), actual: SeatText.Readable(Regex.Unescape(line)));

    [Fact]
    public void OnlyTheseWindowsStopAHeadlessRun()
    {
        IEnumerable<EventView> views = typeof(EventView).GetProperties().Where(static property => property.PropertyType == typeof(EventView)).Select(static property => (EventView)property.GetValue(null)!);
        Assert.Equal(["Password", "SMTP", "SaveGame", "SendEmailGame"], views.Where(static view => !SeatQuestions.HasAnswer(view)).Select(static view => view.Name).Order(StringComparer.Ordinal));
    }
}

/// <summary>What the tests of a played seat share: the game, the other program and the headless host (deviations.md section 363).</summary>
public abstract partial class SeatPlayTestBase(ITestOutputHelper output)
{
    private protected const string CaseVariable = "AOW_SEAT_PLAY_CASE";
    private protected const string ViewMarker = "VIEW ";
    private protected const int Seed = 229;
    private protected const int FrameLimit = 4_000;

    /// <summary>One recorded reply: train a swordsman, send the scout up the road, end the turn.</summary>
    private protected static string RecordedReply => File.ReadAllText(Path.Combine(TestData.Directory!, "seats", "after-the-fall-day-1.json"));

    private protected static void PlayWorkedTurn(MainForm form, Rival rival)
    {
        string first = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;

        // The wait changes nothing in the game, and a message of the map stays.
        map.ShowWarning("A warning.");
        string warning = form.UI.TaskBar.WorldMessageEdit.Text;
        Assert.NotEqual("", warning);
        (int Seed, int Frame, int Gems) before = Snapshot(map);
        Run(form, count: 300);
        Assert.Equal(warning, actual: form.UI.TaskBar.WorldMessageEdit.Text);
        Assert.Equal(before, actual: Snapshot(map));
        rival.Send(form, reply: RecordedReply);
        Press(form, button: "Seat00Btn");
        for (int i = 0; i < FrameLimit && !(rival.Status.Day == 2 && rival.Status.Request is not null); i++)
        {
            // The notice of the new turn belongs to the player.
            form.UI.NewTurnDialog.Window.Visible = false;
            Run(form, count: 1);
        }

        Assert.NotEqual(first, actual: rival.Status.Request);
        Assert.All(rival.Status.LastOrders, static order => Assert.Equal(SeatOrderState.Done, order.State));
        Console.WriteLine($"{ViewMarker}{JsonSerializer.Serialize(string.Join('\n', values: rival.Status.View))}");
    }

    private protected static void CheckPanel(MainForm form, Rival rival)
    {
        _ = rival.WaitForRequest(form);
        rival.Send(form, reply: RecordedReply.Replace("Send the scout", newValue: "Send the scout \u2192", comparisonType: StringComparison.Ordinal));
        UI.Dialogs.SeatPanel panel = form.SeatWatch!.Panel;
        Assert.True(panel.Window.Visible);
        WindowManager manager = form.UI.General.Manager;
        Assert.InRange(panel.Window.WinLeft + panel.Window.WinWidth, low: 1, high: form.UI.ScannerWindow.MainWindow.WinLeft);
        Assert.InRange(panel.Window.WinTop + panel.Window.WinHeight, low: 1, high: manager.WinHeight - form.UI.TaskBar.TaskWindow.WinHeight);
        Assert.Equal(
            [
                SeatText.Paused,
                "\"Send the scout -> alone and train the cheapest guard so the main force can leave later.\"",
                "1. Build Elf Swordsman in Toadwood: planned",
                "2. Move Elven Scout to 97,99: planned",
                "3. End the turn: planned",
            ],
            panel.Lines);
        WindowLayoutCheck.Check(form, window: panel.Window, pictureName: "seat-panel");
        form.UI.MessageDialog.Window.Visible = true;
        form.UI.MessageDialog.Window.Visible = false;
        Run(form, count: 2);
        Assert.True(panel.Window.Visible);
    }

    private protected static (int Seed, int Frame, int Gems) Snapshot(StrategicMap map) => (map.Engine.Random.Seed, map.Frame, map.Players[PlayerId.Player1].Gems);

    private protected static string Reply(string request, string orders) => $$"""{"request":"{{request}}","orders":[{{orders}}],"why":"A test."}""";

    private protected static void Press(MainForm form, string button)
    {
        Click(form, button: button);
        Run(form, count: 1);
    }

    private protected static void Click(MainForm form, string button)
    {
        Button control = (Button)form.SeatWatch!.Panel.FindComponent(button)!;
        int x = control.Window.AbsoluteLeft + control.WinLeft + (control.WinWidth / 2), y = control.Window.AbsoluteTop + control.WinTop + (control.WinHeight / 2);
        form.MouseDown(MouseButton.Left, shift: ShiftStates.Left, x, y);
        form.MouseUp(MouseButton.Left, shift: default, x, y);
    }

    private protected static void Load(MainForm form, string save)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        form.UI.FileDialogWindow.LoadSelectedGame(save);
        RunUntil(form, () => form.UI.Engine.StrategicMapOrNull is { } next && next != map);
        for (int i = 0; i < 3; i++)
        {
            // The notice that the turn continues lies over the panel, and the status file gets its content one frame late.
            form.UI.NewTurnDialog.Window.Visible = false;
            Run(form, count: 1);
        }
    }

    private protected static ArmyHexSprite Raise(StrategicMap map, PlayerId player, bool isConcealed)
    {
        ArmyHexSprite army = new(null) { Holder = map };
        army.Army.SetPlayer(player);
        Assert.True(army.Army.AddUnit(NewUnit(map, player: player, isConcealed: isConcealed)));
        return army;
    }

    private protected static Unit NewUnit(StrategicMap map, PlayerId player, bool isConcealed)
        => NewUnit(map, player: player, isWanted: unit => unit.MoveTypes.Contains(MoveTypes.Walking) && (unit.GetAbilityEnabled(AbilityId.GrassConcealment) || unit.GetAbilityEnabled(AbilityId.Invisibility)) == isConcealed);

    private protected static Unit NewUnit(StrategicMap map, PlayerId player, Predicate<Unit> isWanted)
    {
        UnitResourceList resources = map.Engine.GamePack.UnitResources;
        for (int i = 0; i < resources.Count; i++)
        {
            if (resources.GetUnitResourceOrNull(i) is { } resource)
            {
                Unit unit = new(null) { Holder = map, Player = player };
                unit.SetUnitResource(resource);
                if (isWanted(unit))
                {
                    return unit;
                }
            }
        }

        throw new InvalidOperationException("The game has no such unit.");
    }

    private protected static void Run(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            form.Run((int)form.Display.PresentedFrames + 1);
        }
    }

    private protected static void RunUntil(MainForm form, Func<bool> isReached)
    {
        for (int i = 0; i < FrameLimit && !isReached(); i++)
        {
            Run(form, count: 1);
        }

        Assert.True(isReached(), userMessage: $"{form.SeatWatch?.Play?.Stage}: {string.Join(separator: " | ", values: form.SeatWatch?.Panel.Lines ?? [])}");
    }

    private protected static bool IsChild([CallerMemberName] string name = "") => Environment.GetEnvironmentVariable(CaseVariable) == name;

    private protected async Task RunAlone(Action<MainForm, Rival> play, int width = 640, int height = 480, TimeSpan? waitLimit = null, bool isSmallMap = false, int? lastDay = null, [CallerMemberName] string name = "")
    {
        if (IsChild(name))
        {
            Play(play, width, height, waitLimit: waitLimit, isSmallMap: isSmallMap, lastDay: lastDay);
            return;
        }

        _ = await RunChild(name);
    }

    private protected async Task<string> RunChild([CallerMemberName] string name = "")
    {
        ProcessStartInfo start = new("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("vstest");
        start.ArgumentList.Add(GetType().Assembly.Location);
        start.ArgumentList.Add($"/TestCaseFilter:FullyQualifiedName~{GetType().Name}.{name}");
        start.ArgumentList.Add("/logger:console;verbosity=detailed");
        start.Environment[CaseVariable] = name;
        using Process process = Process.Start(start)!;
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(240));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        string log = await stdout + await stderr;
        output.WriteLine(log);
        Assert.True(process.ExitCode == 0, userMessage: log);
        return log;
    }

    private protected static void Play(Action<MainForm, Rival> play, int width = 640, int height = 480, TimeSpan? waitLimit = null, bool isSmallMap = false, int? lastDay = null)
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-seat-");
        try
        {
            LayeredFileSystem files = new(InstalledSave.Root, userDirectory: user.FullName);
            RtlHost.InstallHost(new IsolatedGameTestBase.QuietHost(InstalledSave.Root, files));
            HeadlessDisplayHost display = new(user.FullName, width, height) { CaptureWhen = static () => false };
            using MainForm form = MainForm.Create(display, argument: isSmallMap ? StageSmallMap(user.FullName) : InstalledSave.Stage(user.FullName), mute: true, audioOutput: false, engineCreated: static engine =>
            {
                engine.Hooks.BeforeStartLoadedMap = static map => map.Engine.Random.Seed = Seed;
                engine.Random.IsRandomizeSuppressed = true;
            });
            string folder = Path.Combine(user.FullName, "seat");
            form.WatchSeat(new SeatRequest(Seat: 1, Directory: folder, WaitLimit: waitLimit, LastDay: lastDay));
            play(form, new Rival(folder));
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    // The own small map, for a test that needs a whole match or no large map. The form takes only a save as its argument,
    // and the document of a save has the same tree under another name.
    private static string StageSmallMap(string userDirectory)
    {
        string destination = Path.Combine(Directory.CreateDirectory(Path.Combine(userDirectory, "Save")).FullName, "three-banks.oasg");
        string map = File.ReadAllText(Path.Combine(TestData.Directory!, "own-maps", "three-banks.owm"));
        File.WriteAllText(destination, contents: map.Replace("\"$kind\": \"map\"", newValue: "\"$kind\": \"save\"", comparisonType: StringComparison.Ordinal));
        return destination;
    }

    // The headless host as a script sees it: a process and two files.
    private protected static async Task<string> RunHeadless()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("openaow-seat-");
        try
        {
            return await RunHeadless(folder.FullName);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private protected static async Task<string> RunHeadless(string folder)
    {
        Rival rival = new(Path.Combine(folder, "seat"));
        using Process process = StartHeadless(folder, seat: "1");
        try
        {
            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            Task<string> stderr = process.StandardError.ReadToEndAsync();
            _ = await rival.WaitForDay(1, process: process);
            rival.Write(RecordedReply);
            SeatStatus status = await rival.WaitForDay(2, process: process);
            rival.Write(Reply(status.Request!, orders: """{"offer":"END"}"""));
            await process.WaitForExitAsync();
            Assert.True(process.ExitCode == 0, userMessage: await stdout + await stderr);
            return string.Join('\n', values: status.View);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }
        }
    }

    private protected static Process StartHeadless(string folder, string seat) => StartHeadless(folder, seatArguments: [SeatRequest.SeatSwitch, seat, SeatRequest.FilesSwitch, Path.Combine(folder, "seat")]);

    private protected static Process StartHeadless(string folder, string[] seatArguments) => StartHeadless(folder, load: InstalledSave.Save, turns: 2, arguments: seatArguments);

    private protected static Process StartHeadless(string folder, string load, int turns, string[] arguments)
    {
        ProcessStartInfo start = new("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in new[]
        {
            typeof(Program).Assembly.Location, "--game-root", InstalledSave.Root, "--load", load, "--seed", $"{Seed}", "--turns", $"{turns}",
            "--out", Path.Combine(folder, "run"), "--record-tokens",
        }.Concat(arguments))
        {
            start.ArgumentList.Add(argument);
        }

        return Process.Start(start)!;
    }

    /// <summary>The other program: it reads the status file and writes replies with a rename.</summary>
    private protected sealed class Rival(string folder)
    {
        public string Folder => folder;

        public string SavePath(string name) => Path.Combine(Path.GetDirectoryName(folder)!, "Save", name);

        public SeatStatus Status => JsonSerializer.Deserialize<SeatStatus>(File.ReadAllText(Path.Combine(folder, FileSeatExchange.RequestName)), options: SeatJson.Options)!;

        public SeatOrderState[] States => [.. Status.LastOrders.Select(static order => order.State)];

        public void Write(string reply)
        {
            string written = Path.Combine(folder, "answer.tmp");
            File.WriteAllText(written, contents: reply);
            File.Move(written, destFileName: Path.Combine(folder, FileSeatExchange.ReplyName), overwrite: true);
        }

        /// <summary>Writes a reply and lets the game read it and publish its new status.</summary>
        public void Send(MainForm form, string reply)
        {
            Write(reply);
            Run(form, count: 2);
            Assert.False(File.Exists(Path.Combine(folder, FileSeatExchange.ReplyName)));
        }

        public string WaitForRequest(MainForm form)
        {
            for (int i = 0; i < FrameLimit; i++)
            {
                form.UI.NewTurnDialog.Window.Visible = false;
                form.UI.WorldMap.Book.Visible = false;
                Run(form, count: 1);
                if (File.Exists(Path.Combine(folder, FileSeatExchange.RequestName)) && Status.Request is { } request)
                {
                    return request;
                }
            }

            // The form catches what a frame of the map throws. One more frame outside the form shows it.
            form.SeatWatch!.RunFrame(form.UI.Engine.StrategicMapOrNull);
            string status = File.Exists(Path.Combine(folder, FileSeatExchange.RequestName)) ? File.ReadAllText(Path.Combine(folder, FileSeatExchange.RequestName)) : "no status";
            string windows = string.Join(", ", values: form.UI.General.Manager.Children.Where(static window => window.Visible).Select(static window => window.Name));
            throw new InvalidOperationException($"The game asks for no orders. Windows: {windows}. Message: {form.UI.MessageDialog.MessageMemo.Items.Text} Status: {status}");
        }

        public async Task<SeatStatus> WaitForDay(int day, Process process)
        {
            while (true)
            {
                try
                {
                    SeatStatus status = Status;
                    if (status.Day == day && status.Request is not null)
                    {
                        return status;
                    }
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    // The game writes the file now, or it did not start yet.
                    Assert.False(process.HasExited);
                }

                Assert.False(process.HasExited);
                await Task.Delay(20);
            }
        }
    }
}
