using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>A player without a leader plays on with the spells of no sphere. A human player and a computer player are without one here.</summary>
public sealed class PlayerWithoutLeaderTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_computer = PlayerId.Player10;

    [Fact]
    public void NobodyHasThePicksOfALeaderWithoutASphere()
        => Assert.All(Enum.GetValues<MagicSphere>(), static sphere => Assert.Equal(sphere == MagicSphere.Cosmos ? 4 : 0, actual: Leader.PicksOf(null, sphere)));

    [InstalledCreateFact]
    public Task TheGameAndTheSeatGoOnWithoutALeader() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        foreach (PlayerId player in new[] { s_seat, s_computer })
        {
            _ = RemoveLeader(form.UI.Engine.StrategicMap.Players[player]);
        }

        Load(form, save: SaveAs(form, rival: rival, name: "leaderless.oasg"));
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player seat = map.Players[s_seat], computer = map.Players[s_computer];
        Assert.Equal((null, null), (seat.Leader, computer.Leader));

        // The list of research has the spells of no sphere, for the seat and for the computer.
        foreach (Player player in new[] { seat, computer })
        {
            Spell[] spells = [.. SeatStudies.SpellsFor(player.MagicControl)];
            Assert.NotEmpty(spells);
            Assert.All(spells, static spell => Assert.Equal(MagicSphere.Cosmos, actual: spell.MagicSphere));
        }

        ShowWindows(form);
        string study = rival.Status.Offers.First(static offer => offer.StartsWith("R.", comparisonType: StringComparison.Ordinal));
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{study}}"},{"offer":"END"}"""));
        RunUntilQuiet(form, () => rival.Status.Request is { } next && next != request);
        Assert.Equal((2, GameOverStatus.None, GameOverStatus.None), (map.Day, seat.GameOverStatus, computer.GameOverStatus));
        Assert.Contains(rival.Status.View, static line => line.StartsWith("Research: ", comparisonType: StringComparison.Ordinal) && line.Contains(" points left, ", comparisonType: StringComparison.Ordinal));
        _ = Assert.NotNull(computer.MagicControl.ResearchSpellId);
    });

    [InstalledCreateFact]
    public Task TheWindowsShowAPlayerWhoLostAlsoAfterALoad() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Player loser = form.UI.Engine.StrategicMap.Players[s_computer];
        form.UI.Engine.StrategicMap.SynchronizeBegin();
        loser.Leader!.Killed();
        form.UI.Engine.StrategicMap.SynchronizeEnd();
        Run(form, count: 5);
        Console.WriteLine($"LOSER {loser.GameOverStatus} leader {loser.Leader}");
        Load(form, save: SaveAs(form, rival: rival, name: "loser.oasg"));
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Console.WriteLine($"LOSER after the load {map.Players[s_computer].GameOverStatus} leader {map.Players[s_computer].Leader}");
        Assert.Equal(GameOverStatus.Lost, actual: map.Players[s_computer].GameOverStatus);
        ShowWindows(form, hero: map.Players[s_seat].Leader!);
    });

    [InstalledCreateFact]
    public Task APlaceOfMagicWorksForAPlayerWithoutALeader() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player seat = map.Players[s_seat];
        ProductionPlace[] places = [.. Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<ProductionPlace>()];
        Assert.NotEmpty(places);
        foreach (ProductionPlace place in places)
        {
            GiveSite(map, site: place, player: s_seat);
        }

        int power = seat.MagicControl.GetNetPower();
        Leader former = RemoveLeader(seat);
        seat.MagicControl.Update();
        Assert.InRange(seat.MagicControl.GetNetPower(), low: 0, high: power);
        ShowWindows(form, hero: former);
    });

    // Every window that shows the leader of a player.
    private static void ShowWindows(MainForm form, Hero? hero = null)
    {
        _ = form.UI.Engine.StrategicMap;
        SpellBook book = form.UI.SpellBook;
        book.ShowResearch();
        Run(form, count: 2);
        Assert.True(book.Book.Visible);
        book.Book.Visible = false;
        book.ShowBook();
        Run(form, count: 2);
        book.Book.Visible = false;
        MagicWindow.RefreshMagicWindow(form.UI.MagicWindow);
        foreach (PlayerId player in new[] { s_seat, s_computer })
        {
            form.UI.RelationWindow.ShowRelations(player);
            Run(form, count: 2);
            form.UI.RelationWindow.ShowPlayerInformation(player);
            Run(form, count: 2);
            form.UI.RelationWindow.MainWindow.Visible = false;
        }

        // The window of a hero shows the spheres of the leader of his player.
        form.UI.General.SelectedUnit = hero;
        form.UI.UnitWindow.ShowUnit();
        Run(form, count: 2);
        form.UI.General.SelectedUnit = null;
    }

    // The player lost the leader without losing the game, as on a map that names none.
    private static Leader RemoveLeader(Player player)
    {
        Leader leader = player.Leader!;
        leader.SetOwner(null);
        _ = player.Heroes.RemoveChild(leader);
        player.Engine.StrategicMap.HeroControl.UnregisterHero(leader);
        player.Leader = null;
        return leader;
    }
}
