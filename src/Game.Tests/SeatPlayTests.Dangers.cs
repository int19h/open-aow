using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>What a view says about a danger and about a loss that comes: who can arrive, which orders answer it, who can still move and where the people are restless.</summary>
public sealed class SeatPlayDangerTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;

    /// <summary>Most independents guard the place where they stand. One that the seat saw walk is a danger like any other.</summary>
    [InstalledCreateFact]
    public Task IndependentsThatStandStillAreNoDanger() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        string rule = Facts(Watch(map))[0];
        Assert.Contains("You lose the game when your leader dies.", rule);
        Assert.Contains("army around him", rule);
        Assert.DoesNotContain("Protect", rule);

        // On the first day nobody knows whether it stays.
        ArmyHexSprite army = PutEnemy(map, unitCount: 3, distance: 6, isConcealed: false, player: PlayerId.Independent);
        SeatScout scout = Watch(map);
        string number = $"E{Assert.Single(scout.Contacts, contact => contact.Place == army.Army.Location).Number}";
        Assert.Contains($" Independents: {number} together", LeaderLine());
        map.Day++;
        Assert.StartsWith("No known danger in 2 days for your leader", LeaderLine());
        Assert.Contains(Facts(scout), line => line.Contains($", reach {number}", comparisonType: StringComparison.Ordinal));
        MapCoordinate next = new SeatLand(scout).NeighborsOf(army.Army.Location).First(place => army.Army.CanPlace(place.X, place.Y, mapLevel: place.MapLevel) && scout.IsSeen(place));
        Put(map, sprite: army, place: next);
        map.Day++;
        Assert.Contains($" Independents: {number} together", LeaderLine());
        map.Day++;
        Assert.Contains($" Independents: {number} together", LeaderLine());

        string LeaderLine() => Assert.Single(Facts(scout), static line => line.Contains(" days for your leader", comparisonType: StringComparison.Ordinal));
    });

    [InstalledCreateFact]
    public Task ADangerNamesTheOrdersThatAnswerIt() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[s_seat];
        City town = CitiesOf(map).First(static city => city.Player == s_seat);
        ArmyHexSprite own = player.Leader!.ArmyOwner!.FindArmyHexSprite()!;
        Put(map, sprite: own, place: PlaceOf(town));
        player.SetGems(5_000);
        player.MagicControl.Spells.Clear();
        player.MagicControl.Spells.Add(SpellId.SummonBoar);
        player.MagicControl.SetMana(500);
        player.Leader.SetCastingPoints(player.Leader.GetCastingPointsMax());
        ArmyHexSprite helper = Raise(map, player: s_seat, isConcealed: false);
        MapCoordinate near = map.MapContainer[PlaceOf(town).MapLevel].Fields.ToArray().First(field => SeatScout.Distance(field.MapCoordinate, second: PlaceOf(town)) == 7
            && IsFree(map, field: field, terrain: TerrainType.Grass) && new SeatLand(Watch(map)).HasRoute(field.MapCoordinate, walker: new SeatLand(Watch(map)).WalkerOf(own.Army), isGoal: place => place == PlaceOf(town))).MapCoordinate;
        Put(map, sprite: helper, place: near);
        string danger = TownLine();
        Assert.DoesNotContain("Against it", danger);

        ArmyHexSprite enemy = PutEnemy(map, unitCount: 8, distance: 6, isConcealed: false);
        danger = TownLine();
        Assert.Contains($".wall {town.FortifyTime()}d", danger);
        Assert.Matches(@" S[0-9]+\.[0-9]+ [A-Z][a-z A-Z]+ [12]d", danger);
        Assert.Matches($@" {SeatGroup.Of(helper.Army).Name}\.go\.P[0-9]+ [012]d", danger);
        foreach (string handle in WordsLikeHandles(danger))
        {
            Assert.Null(View().FindOffer(handle)!.Refusal(Watch(map), units: View().FindOffer(handle)!.Units));
        }

        // A hero who can cast today brings a unit to himself.
        Assert.Equal(View().Offers.OfType<SeatCastOffer>().Any(static cast => cast.Spell == SpellId.SummonBoar.Value), actual: danger.Contains(" Summon Boar", comparisonType: StringComparison.Ordinal));

        // A weak enemy needs no answer, and an idle town without gold has none.
        player.SetGems(0);
        danger = TownLine();
        Assert.DoesNotContain(".wall", danger);
        Assert.DoesNotMatch(@" S[0-9]+\.[0-9]+ ", danger);
        enemy.Owner = null;
        Assert.DoesNotContain("Against it", TownLine());

        SeatView View() => SeatView.Read(Watch(map), play: 1, decision: 1);

        string TownLine() => Assert.Single(View().Lines, static line => line.Contains(" days for your leader in S", comparisonType: StringComparison.Ordinal));
    });

    [InstalledCreateFact]
    public Task TheEndNamesTheArmiesThatCanStillMove() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Army army = map.Players[s_seat].Armies[0];
        string name = SeatGroup.Of(army).Name;
        Assert.Contains(name, collection: Names());
        foreach (Troop troop in army.Units)
        {
            troop.MovePoints = 0;
        }

        Assert.DoesNotContain(name, collection: Names());
        Assert.Contains(SeatView.Read(Watch(map), play: 1, decision: 1).Lines, line => line.Contains($"Armies without an order, they stay: {name}", comparisonType: StringComparison.Ordinal));
        army.Units[^1].MovePoints = army.Units[^1].Moves;
        Assert.Contains(name, collection: Names());

        string[] Names() => SeatView.Read(Watch(map), play: 1, decision: 1).Lines[^1].Split(" they can still move today: ") is [_, var names] ? names.Split(['.', ',', ' ']) : [];
    });

    /// <summary>The window of the town has a word for it. The number is the one of the rule that decides at the start of a turn.</summary>
    [InstalledCreateFact]
    public Task ATownInUnrestSaysItsChance() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        City town = CitiesOf(map).First(static city => city.Player == s_seat);
        Race race = map.Races.GetRace(town.Race);
        Dictionary<City.CivilStatus, string> lines = [];
        for (int relation = 100; relation >= 0; relation -= 5)
        {
            race.SetPlayerRelationValue(s_seat, relationValue: relation);
            lines[town.GetCivilStatus()] = Assert.Single(Facts(Watch(map)), line => line.Contains($" City {town.GetName()} ", comparisonType: StringComparison.Ordinal));
        }

        Assert.Contains(lines.Keys, static status => status is City.CivilStatus.Unrest or City.CivilStatus.Unruly);
        foreach ((City.CivilStatus status, string line) in lines)
        {
            Assert.Equal(status is City.CivilStatus.Unrest or City.CivilStatus.Unruly, actual: line.Contains("unrest", comparisonType: StringComparison.Ordinal));
            Assert.Equal(status == City.CivilStatus.Unrest, actual: line.Contains(" a chance of 11%", comparisonType: StringComparison.Ordinal));
            Assert.Equal(status == City.CivilStatus.Unruly, actual: line.Contains(" a chance of 51%", comparisonType: StringComparison.Ordinal));
        }
    });
}

public abstract partial class SeatPlayTestBase
{
    private protected static ArmyHexSprite PutEnemy(StrategicMap map, int unitCount, int distance, bool isConcealed, PlayerId? player = null)
    {
        PlayerId owner = player ?? PlayerId.Player10;
        if (owner != PlayerId.Independent)
        {
            map.Players.SetDiplomaticRelation(s_seat, otherPlayer: owner, relation: DiplomaticRelation.War);
        }

        ArmyHexSprite enemy = new(null) { Holder = map };
        enemy.Army.SetPlayer(owner);
        for (int i = 0; i < unitCount; i++)
        {
            Assert.True(enemy.Army.AddUnit(isConcealed
                ? NewUnit(map, player: owner, isConcealed: true)
                : NewUnit(map, player: owner, isWanted: static unit => unit.UnitLevel == 4 && unit.MoveTypes.Contains(MoveTypes.Walking) && !unit.GetAbilityEnabled(AbilityId.Invisibility))));
        }

        MapCoordinate home = map.Players[s_seat].Leader!.Location;
        Put(map, sprite: enemy, place: map.MapContainer[home.MapLevel].Fields.ToArray()
            .Where(field => field.TryGetTerrain() == TerrainType.Grass && field.FindArmyHexSprite() is null && field.FindNoneTransparentHexSprite<Structure>() is null && enemy.Army.CanPlace(field.HexX, field.HexY, mapLevel: field.HexLevel)
                && !map.FoggedForPlayer(field.HexX, field.HexY, mapLevel: field.HexLevel, player: s_seat)
                && map.Players[s_seat].Armies.All(army => SeatScout.Distance(army.Location, second: field.MapCoordinate) > Math.Min(4, distance - 1)))
            .OrderBy(field => Math.Abs(SeatScout.Distance(field.MapCoordinate, second: home) - distance)).First().MapCoordinate);
        return enemy;
    }
}
