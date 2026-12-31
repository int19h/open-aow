using System.Reflection;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Tests;

/// <summary>
/// What a computer player gets above a human, one test for each rule, through the method of the game that gives it.
/// The numbers come from the lines of the original that each test names.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class PlayerTypeRuleTests
{
    // Player.PAS:600. The result is rounded, and half goes to the even number: 101 * 2.5 is 252.5, and 252 + 50 is 302.
    [Theory]
    [InlineData(PlayerType.Human, 101)]
    [InlineData(PlayerType.Cpu1, 101)]
    [InlineData(PlayerType.Cpu2, 101)]
    [InlineData(PlayerType.Cpu3, 202)]
    [InlineData(PlayerType.Cpu4, 302)]
    [InlineData(PlayerType.Cpu5, 403)]
    public void TheIncomeGrowsWithTheComputerPlayer(PlayerType playerType, int expectedIncome)
    {
        using Player player = new(null) { Holder = EngineFixture.Engine, PlayerType = playerType };
        player.RegisterIncomeSource(new FixedIncomeSource(101) { Holder = EngineFixture.Engine });

        player.UpdateIncome();

        Assert.Equal(expectedIncome, player.Income);
    }

    // Spells.PAS:2205. Half of the power goes to the research, and the other half, 20, becomes mana.
    [Theory]
    [InlineData(PlayerType.Human, 20)]
    [InlineData(PlayerType.Cpu1, 20)]
    [InlineData(PlayerType.Cpu2, 25)]
    [InlineData(PlayerType.Cpu3, 30)]
    [InlineData(PlayerType.Cpu4, 35)]
    [InlineData(PlayerType.Cpu5, 40)]
    public void ThePowerGivesMoreManaToAStrongerComputerPlayer(PlayerType playerType, int expectedMana)
    {
        using UnitMapScope scope = new();
        Player player = scope.Map.Players[PlayerId.Player1];
        player.PlayerType = playerType;
        _ = player.MagicControl.PowerSources.AddChild(new FixedPowerSource(40) { Holder = EngineFixture.Engine });

        Assert.Equal(expectedMana, player.MagicControl.GetNetPowerToMana());
    }

    // AoWHSMap.PAS:2590
    [Theory]
    [InlineData(PlayerType.Human, 0)]
    [InlineData(PlayerType.Cpu1, 0)]
    [InlineData(PlayerType.Cpu2, 0)]
    [InlineData(PlayerType.Cpu3, 0)]
    [InlineData(PlayerType.Cpu4, 250)]
    [InlineData(PlayerType.Cpu5, 500)]
    public void ANewMapGivesTheStrongComputerPlayersGoldAndMana(PlayerType playerType, int expectedBonus)
    {
        using UnitMapScope scope = new();
        // The control of a real game also starts the first turn. This one only marks the players as playing.
        PropertyInfo control = typeof(StrategicMap).GetProperty(nameof(StrategicMap.PlayerControl))!;
        control.SetValue(scope.Map, value: new PlayerControl(null) { Holder = EngineFixture.Engine });
        Player player = scope.Map.Players[PlayerId.Player1];
        player.PlayerType = playerType;
        player.InitialGold = 40;
        player.MagicControl.ExternalMana = 7;

        scope.Map.StartNewMap();

        Assert.Equal(40 + expectedBonus, player.Gems);
        Assert.Equal(7 + expectedBonus, player.MagicControl.Mana);
    }

    // Hero.PAS:1269. Every hero gets 1 for the day at the first levels.
    [Theory]
    [InlineData(PlayerType.Human, 1)]
    [InlineData(PlayerType.Cpu1, 1)]
    [InlineData(PlayerType.Cpu2, 2)]
    [InlineData(PlayerType.Cpu3, 3)]
    [InlineData(PlayerType.Cpu4, 4)]
    [InlineData(PlayerType.Cpu5, 5)]
    public void AHeroLearnsFasterEachDayWithAStrongerComputerPlayer(PlayerType playerType, int expectedExperience)
    {
        using UnitMapScope scope = new();
        scope.Map.Players[PlayerId.Player1].PlayerType = playerType;
        using PlacedArmy army = new() { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
        Hero hero = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
        Assert.True(army.AddUnit(hero));

        Assert.Equal(new MapCoordinate(1, 1, 0), hero.Location);

        hero.ValidateHeroUpgrade();

        Assert.Equal(expectedExperience, hero.Experience);
        Assert.False(hero.UpgradePending);
    }

    private sealed class FixedIncomeSource(int income) : IncomeSource(null)
    {
        public override int Income() => income;
    }

    private sealed class FixedPowerSource(int power) : PowerSource(null)
    {
        public override int Power() => power;
    }

    // A hero gains experience only while he stands on the map.
    private sealed class PlacedArmy() : Army(null)
    {
        public override MapCoordinate GetLocation() => new(1, 1, 0);
    }
}
