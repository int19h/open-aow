using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Invariants;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Microsoft.Extensions.Logging;
using NetworkWorld = Aow.Game.Tests.NetworkTroopHoldTests.NetworkWorld;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 624, docs/specs/deviations.md section 213: a battle that fails with an exception leaves the map, and the next
/// battle starts. The failure here is the first question of a stage. <see cref="FailedBattleEnd685Tests"/> has the others.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class FailedBattle624Tests
{
    [Theory]
    [InlineData(BattleStage.Setup, true)]
    [InlineData(BattleStage.Setup, false)]
    [InlineData(BattleStage.Fight, true)]
    [InlineData(BattleStage.Fight, false)]
    [InlineData(BattleStage.End, true)]
    [InlineData(BattleStage.End, false)]
    public void ABattleThatFailsAtTheFirstQuestionOfAStageLeavesTheMap(BattleStage stage, bool isAttackerFailing)
    {
        using NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1, currentPlayer: PlayerId.Player1);
        StrategicMap map = world.Map;
        FailingUnit unit = SetupArmies(world, stage: stage, isAttackerFailing: isAttackerFailing);
        // The armies cannot harm each other, so the units of both are there after each battle. An army whose units
        // all go into a battle leaves the map, and the units come back in a new one.
        Troop[] attackers = [.. world.Field(2, 2).FindArmyHexSprite()!.Army.Units];
        Troop[] defenders = [.. world.Field(3, 2).FindArmyHexSprite()!.Army.Units];
        int logCount = map.Players[PlayerId.Player1].EventLogbook.Count;

        Attack(world);

        Assert.True(unit.HasFailed);
        AssertArmiesStand(world, attackers, defenders);

        Attack(world);

        Assert.Equal(logCount + 1, map.Players[PlayerId.Player1].EventLogbook.Count);
        AssertArmiesStand(world, attackers, defenders);
    }

    // The stop of the attacker fails too. The log names the failure of the battle, and the next battle starts.
    [Fact]
    public void TheFailureOfTheBattleReachesTheLogWhenTheStopFailsToo()
    {
        using NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1, currentPlayer: PlayerId.Player1);
        FailingUnit unit = SetupArmies(world, stage: BattleStage.Fight, isAttackerFailing: true);
        TokenEventFailureTests.ErrorList errors = new(minimum: LogLevel.Debug);
        using ILoggerFactory factory = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Debug).AddProvider(errors));
        using IDisposable loggerScope = RtlHost.IsolateLoggerFactory(factory);

        Attack(world, move: new FailingStop(null) { Holder = EngineFixture.Engine });

        Assert.True(unit.HasFailed);
        Assert.Equal("The unit failed in the stage Fight.", actual: ReportedFailure(errors));
        Assert.Contains(errors.Entries, static entry => entry.Error?.Message == FailingStop.Failure);
        Assert.Null(world.Map.Combat);
    }

    /// <summary>The message of the exception that the token executor logs for the event.</summary>
    internal static string? ReportedFailure(TokenEventFailureTests.ErrorList errors)
        => Assert.Single(errors.Entries, static entry => entry.Message.StartsWith("Exception occured during", comparisonType: StringComparison.Ordinal)).Error?.Message;

    private static FailingUnit SetupArmies(NetworkWorld world, BattleStage stage, bool isAttackerFailing)
    {
        StrategicMap map = world.Map;
        map.VictoryMode = TacticalCombatAvailability.Always;
        map.Players[PlayerId.Player1].DiplomaticRelations.SetDiplomaticRelation(PlayerId.Player2, relation: DiplomaticRelation.War);
        map.Players[PlayerId.Player2].DiplomaticRelations.SetDiplomaticRelation(PlayerId.Player1, relation: DiplomaticRelation.War);
        (Army attacker, Unit attackingUnit) = world.PlaceArmy(x: 2, y: 2, player: PlayerId.Player1);
        (Army defender, _) = world.PlaceArmy(x: 3, y: 2, player: PlayerId.Player2);
        Army failing = isAttackerFailing ? attacker : defender;
        FailingUnit unit = new(map, stage) { Holder = EngineFixture.Engine, UnitResource = attackingUnit.UnitResource, Player = failing.Player, UnitId = 9_000, MoraleValue = 50 };
        unit.SetHitPoints(16);
        unit.MovePoints = 40;
        world.Join(failing, troop: unit);
        return unit;
    }

    private static void AssertArmiesStand(NetworkWorld world, Troop[] attackers, Troop[] defenders)
    {
        Assert.Null(world.Map.Combat);
        Army attacker = Assert.Single(world.Field(2, 2).HexSpriteList.OfType<ArmyHexSprite>(), army => army.Owner == world.Field(2, 2)).Army;
        Army defender = Assert.Single(world.Field(3, 2).HexSpriteList.OfType<ArmyHexSprite>(), army => army.Owner == world.Field(3, 2)).Army;
        Assert.Equal((PlayerId.Player1, PlayerId.Player2), (attacker.Player, defender.Player));
        Assert.Equal(attackers.OrderBy(static troop => troop.UnitId), attacker.Units.OrderBy(static troop => troop.UnitId));
        Assert.Equal(defenders.OrderBy(static troop => troop.UnitId), defender.Units.OrderBy(static troop => troop.UnitId));
        Assert.False(attacker.Mode.Contains(ArmyModes.Moving));
        Assert.Null(world.Field(2, 2).FindArmyHexSprite()!.GetMoveStatus());
        Assert.Empty(InvariantChecks.Check(world.Invariants));
    }

    private static void Attack(NetworkWorld world) => Attack(world, move: new ArmyCombatMoveTokenEvent(null) { Holder = EngineFixture.Engine });

    private static void Attack(NetworkWorld world, ArmyCombatMoveTokenEvent move)
    {
        MovePath path = [];
        _ = path.AddMapCoordinate(3, 2, mapLevel: 0);
        _ = path.AddMapCoordinate(2, 2, mapLevel: 0);
        Assert.True(move.Setup(world.Field(2, 2).FindArmyHexSprite()!, units: TroopSelection.All(world.Field(2, 2).FindArmyHexSprite()!.Army), path: path, mode: ArmyMoveModes.None));
        MemberNames.Field(typeof(ArmyCombatMoveTokenEvent), name: "_combatType")!.SetValue(move, value: CombatType.Fast);
        ExecuteResult result = ExecuteResult.Retry;
        for (int step = 0; step < 200 && result == ExecuteResult.Retry; step++)
        {
            result = world.Map.TokenManager.TokenExecutor.ExecuteTokenEvent(move);
        }

        Assert.NotEqual(ExecuteResult.Retry, result);
    }

    /// <summary>
    /// <see cref="End"/> is the first question after the fight. <see cref="FailedBattleEnd685Tests"/> has the later ones
    /// (deviations.md section 260).
    /// </summary>
    public enum BattleStage
    {
        Setup, Fight, End
    }

    /// <summary>An attack whose army cannot stop.</summary>
    private sealed class FailingStop(CustomNode? owner) : ArmyCombatMoveTokenEvent(owner)
    {
        internal const string Failure = "The army does not stop.";

        public override void FinishMove() => throw new InvalidOperationException(Failure);
    }

    /// <summary>A unit that throws once, at the first question that a battle asks it in the chosen stage.</summary>
    private sealed class FailingUnit(StrategicMap map, BattleStage stage) : Unit(null)
    {
        private bool _isFighting;

        internal bool HasFailed { get; private set; }

        private void Fail()
        {
            if (map.Combat is not { } battle || HasFailed)
            {
                return;
            }

            BattleStage current = battle.Status.Contains(CombatStatuses.Activated) ? BattleStage.Fight : _isFighting ? BattleStage.End : BattleStage.Setup;
            _isFighting |= current == BattleStage.Fight;
            if (current == stage)
            {
                HasFailed = true;
                throw new InvalidOperationException($"The unit failed in the stage {stage}.");
            }
        }

        public override int Moves => 40;

        public override int MovePoints => 40;

        public override int GetHitPoints()
        {
            Fail();
            return 16;
        }

        public override int Hits => 16;

        public override MoveTypes MoveTypes
        {
            get
            {
                Fail();
                return MoveTypes.Walking;
            }
        }

        public override int GetAbilityLevel(AbilityId abilityId)
        {
            Fail();
            return 0;
        }

        public override int? GetRace() => null;

        public override int GetUnitMoraleValue(PlayerId? player, int independentRelation) => 50;
    }
}
