using Aow.Formats;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 677 points 5 and 6. A change of the owner ends a looting, as it ends a migration, and a finished
/// looting costs 10 relation points (deviations.md section 360).
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class Issue677LootingTests
{
    // The player who gave the order gets the points of a cancel, all of them before the first turn and
    // a part of them after it. The next owner, a player, the independent side or nobody, gets none.
    [Theory]
    [InlineData(false, 0, 2, 50)]
    [InlineData(false, 1, 2, 40)]
    [InlineData(false, 0, 0, 50)]
    [InlineData(false, 1, 0, 40)]
    [InlineData(false, 0, -1, 50)]
    [InlineData(false, 1, -1, 40)]
    [InlineData(true, 0, 2, 50)]
    [InlineData(true, 1, 2, 45)]
    [InlineData(true, 0, 0, 50)]
    [InlineData(true, 1, 0, 45)]
    [InlineData(true, 0, -1, 50)]
    [InlineData(true, 1, -1, 45)]
    public void AChangeOfTheOwnerEndsTheOrder(bool migrates, int turns, int nextNumber, int relation)
    {
        using EmulatedOriginalBugs emulation = new(isOn: false);
        using Issue677RefundTests.Board board = Issue677RefundTests.Board.Open();
        PlayerId? next = PlayerId.FromOriginal((sbyte)nextNumber);
        Start(board, migrates, turns);

        board.City.SetPlayer(next);

        Assert.Equal(next, board.City.Player);
        Assert.Equal((relation, 50), (board.Relation, RelationOfNext(board)));
        AssertEmpty(board.City);
        Assert.Equal((1_000, 0), (board.Gold, board.Map.Players[PlayerId.Player2].Gems));
        // Neither player razes the city later.
        board.City.Production.NewTurn(PlayerId.Player1);
        board.City.Production.NewTurn(PlayerId.Player2);
        Assert.False(board.City.IsRazed);
    }

    [Fact]
    public void EmulatingLetsTheLootingRunOnAndPaysTheNewOwnerForAMigration()
    {
        using EmulatedOriginalBugs emulation = new(isOn: true);
        using (Issue677RefundTests.Board board = Issue677RefundTests.Board.Open())
        {
            Start(board, migrates: false, turns: 1);
            board.City.SetPlayer(PlayerId.Player2);
            Assert.Equal((CityAction.Loot, ProductionControlStatus.Producing), (board.City.ActiveAction, board.City.Production.Status));
            Assert.True(board.City.Overlay.ShowsLooting);
            Assert.Equal((20, 50), (board.Relation, RelationOfNext(board)));
        }

        using (Issue677RefundTests.Board board = Issue677RefundTests.Board.Open())
        {
            Start(board, migrates: true, turns: 1);
            board.City.SetPlayer(PlayerId.Player2);
            Assert.Equal((35, 60), (board.Relation, RelationOfNext(board)));
        }
    }

    // A player who leaves the game gives the city to the independent side.
    [Fact]
    public void ALeavingPlayerEndsTheLooting()
    {
        using EmulatedOriginalBugs emulation = new(isOn: false);
        using Issue677RefundTests.Board board = Issue677RefundTests.Board.Open();
        Start(board, migrates: false, turns: 1);

        board.Player.SetGameOverStatus(GameOverStatus.Lost);

        Assert.Equal(PlayerId.Independent, board.City.Player);
        Assert.Equal(40, board.Relation);
        AssertEmpty(board.City);
    }

    // An order that waits in the queue cost nothing yet, so its end pays nothing.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AWaitingOrderGoesWithoutAPayment(bool emulate)
    {
        using EmulatedOriginalBugs emulation = new(isOn: emulate);
        using Issue677RefundTests.Board board = Issue677RefundTests.Board.Open();
        SetRelationOfNext(board);
        board.Add(new Upgrade());
        board.Add(new Loot());
        Assert.Equal((2, 50), (board.City.Production.Queue.Count, board.Relation));

        board.City.SetPlayer(PlayerId.Player2);

        Assert.DoesNotContain(board.City.Production.Queue, static item => item.Order is Loot);
        Assert.Equal((50, 50), (board.Relation, RelationOfNext(board)));
    }

    // 30 at the start, and the razing gives 20 back. The owner decided to keep it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFinishedLootingCostsTenRelationPoints(bool emulate)
    {
        using EmulatedOriginalBugs emulation = new(isOn: emulate);
        using Issue677RefundTests.Board board = Issue677RefundTests.Board.Open();
        Start(board, migrates: false, turns: 0);
        Assert.Equal(20, board.Relation);

        board.Finish();

        Assert.True(board.City.IsRazed);
        Assert.Equal(40, board.Relation);
        Assert.False(board.City.Overlay.ShowsLooting);
        Assert.Equal(0, board.City.Production.Queue.Count);
    }

    // A cancel by the owner takes the picture of the looting away.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACancelTakesTheOverlayAway(bool emulate)
    {
        using EmulatedOriginalBugs emulation = new(isOn: emulate);
        using Issue677RefundTests.Board board = Issue677RefundTests.Board.Open();
        Start(board, migrates: false, turns: 0);
        Assert.True(board.City.Overlay.ShowsLooting);

        board.DeleteHead();

        // The original keeps the picture.
        Assert.Equal(emulate, actual: board.City.Overlay.ShowsLooting);
    }

    // A looting on its first or its second day, a save and a load, and then the capture.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData(0)]
    [InlineData(1)]
    public void ACaptureAfterALoadEndsTheLooting(int turns)
    {
        using EmulatedOriginalBugs emulation = new(isOn: false);
        using InvariantFlowTests.InstalledSession session = new();
        City city = CityToLoot(session.Map);
        PlayerId looter = city.Player!.Value;
        PlayerId captor = looter == PlayerId.Player1 ? PlayerId.Player2 : PlayerId.Player1;
        int before = RelationOf(city, player: looter);
        (int x, int y, int level) = (city.HexX, city.HexY, city.HexLevel);
        session.Map.SynchronizeBegin();
        city.Production.ExecuteDeleteProductions();
        ProductionItem item = new(null) { Holder = session.Engine, Order = new Loot() };
        city.Production.ExecuteAddProduction(item);
        item.Dispose();
        Assert.Equal(before - 30, RelationOf(city, player: looter));
        city.Production.Settings.TurnsTotal = 2;
        city.Production.Settings.TurnsLeft = 2;
        for (int turn = 0; turn < turns; turn++)
        {
            city.Production.NewTurn(looter);
        }

        session.Map.SynchronizeEnd();
        string own = Path.Combine(InstalledSave.Root, "Save", $"looting{FileBoundary.WriteExtension(DocumentKind.Save)}");
        FileBoundary.Save(own, profile: GameProfile.WorldMap, root: session.Map, progress: null);
        _ = session.Engine.LoadHsm(own, edit: false, progress: null!, profile: GameProfile.WorldMap);
        StrategicMap map = (StrategicMap)session.Engine.HexSpriteMap!;
        map.Activate();
        city = Cities(map).Single(found => (found.HexX, found.HexY, found.HexLevel) == (x, y, level));
        Assert.Equal((CityAction.Loot, 2 - turns, true), (city.ActiveAction, city.Production.Settings.TurnsLeft, city.Overlay.ShowsLooting));
        int captorBefore = RelationOf(city, player: captor);

        // A computer player can start a migration of its own.
        map.Players[captor].PlayerType = PlayerType.Human;
        map.SynchronizeBegin();
        RemoveDefenders(city);
        city.SetPlayer(captor);
        map.SynchronizeEnd();

        Assert.Equal(captor, city.Player);
        Assert.Equal((turns == 0 ? before : before - 10, captorBefore), (RelationOf(city, player: looter), RelationOf(city, player: captor)));
        AssertEmpty(city);
    }

    private static City CityToLoot(StrategicMap map) => Cities(map).First(static city => (city.Player == PlayerId.Player1 || city.Player == PlayerId.Player2) && !city.IsRazed && !city.Building);

    // The defenders fall in the battle for the city. One that stays takes the city back at its next change.
    private static void RemoveDefenders(City city)
    {
        MapLevel level = city.Owner.Owner;
        HexNumberWalkData walk = new(city.HexX, city.HexY, radius: 0);
        for (; walk.HexNumber < city.TerrainCount; walk.Advance())
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < level.Width && walk.Y < level.Height)
            {
                level.GetField(walk.X, walk.Y).FindArmyHexSprite()?.Dispose();
            }
        }
    }

    private static IEnumerable<City> Cities(StrategicMap map) => Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<City>();

    private static int RelationOf(City city, PlayerId player) => city.Engine.StrategicMap.Races.GetRace(city.Race).GetPlayerRelationValue(player);

    private static int RelationOfNext(Issue677RefundTests.Board board) => RelationOf(board.City, player: PlayerId.Player2);

    private static void SetRelationOfNext(Issue677RefundTests.Board board) => board.City.Engine.StrategicMap.Races.GetRace(board.City.Race).SetPlayerRelationValue(PlayerId.Player2, relationValue: 50);

    private static void Start(Issue677RefundTests.Board board, bool migrates, int turns)
    {
        SetRelationOfNext(board);
        board.Add(migrates ? new Migrate(1) : new Loot());
        Assert.Equal(ProductionControlStatus.Producing, board.City.Production.Status);
        board.Settings.TurnsTotal = 2;
        board.Settings.TurnsLeft = 2;
        for (int turn = 0; turn < turns; turn++)
        {
            board.Turn();
        }

        Assert.Equal(2 - turns, board.Settings.TurnsLeft);
    }

    private static void AssertEmpty(City city)
    {
        Assert.Equal((CityAction.None, ProductionControlStatus.Idle, 0), (city.ActiveAction, city.Production.Status, city.Production.Queue.Count));
        Assert.False(city.Overlay.ShowsLooting);
    }
}
