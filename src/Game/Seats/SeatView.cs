using System.Security.Cryptography;
using System.Text;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;

namespace Aow.Game.Seats;

/// <summary>
/// What one seat knows at one decision, as text, and the orders that it can give. The text holds what the screen of
/// the seat shows: explored and visible fields, and each foreign unit that the seat detects. The view keeps no game
/// object.
/// </summary>
public sealed class SeatView
{
    private const int RequestHashLength = 8;

    private SeatView(string id, int day, IReadOnlyList<string> lines, IReadOnlyList<SeatOffer> offers)
    {
        Id = id;
        Day = day;
        Lines = lines;
        Offers = offers;
    }

    /// <summary>The number of the play, the number of the decision and a hash of the text. A reply for another position or another game of this run never matches it.</summary>
    public string Id { get; }

    public int Day { get; }

    public IReadOnlyList<string> Lines { get; }

    public IReadOnlyList<SeatOffer> Offers { get; }

    public SeatOffer? FindOffer(string handle) => Offers.FirstOrDefault(offer => offer.Handle == handle);

    /// <summary>Reads the view of the seated player.</summary>
    internal static SeatView Read(StrategicMap map, PlayerId seat, int play, int decision)
    {
        List<string> lines = [SeatText.Goal, SeatText.ReplyForm, SeatText.OrderRules];
        List<SeatOffer> offers = [];
        Player player = map.Players[seat];
        lines.Add(Line($"Day {map.Day} objective {map.VictoryCondition} gold {player.Gems} income {player.Income} upkeep {player.Upkeep} mana {player.MagicControl.Mana}"));
        lines.Add(SeatText.Legend);
        lines.Add(MapLine(map, seat: seat));
        AddStructures(player, lines: lines, offers: offers);
        for (int i = 0; i < player.Armies.Count; i++)
        {
            if (player.Armies[i].FindArmyHexSprite() is { } sprite)
            {
                AddArmy(map, seat: seat, sprite: sprite, name: Line($"A{i}"), leader: player.Leader, lines: lines, offers: offers);
            }
        }

        offers.Add(new SeatEndOffer(map.Day));
        lines.Add($"{SeatEndOffer.EndHandle} {SeatText.EndDescription}");
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', values: lines))));
        return new SeatView(Line($"{play}-{decision}-{hash[..RequestHashLength]}"), day: map.Day, lines: lines, offers: offers);
    }

    private static string Line(FormattableString text) => FormattableString.Invariant(text);

    private static string MapLine(StrategicMap map, PlayerId seat)
    {
        int seenCount = 0, exploredCount = 0, fieldCount = 0;
        MapContainer container = map.MapContainer;
        for (int level = 0; level < container.LevelCount; level++)
        {
            foreach (MapField field in container[level].Fields)
            {
                fieldCount++;
                exploredCount += field.GetExplored(seat) ? 1 : 0;
                seenCount += map.FoggedForPlayer(field.HexX, field.HexY, mapLevel: level, player: seat) ? 0 : 1;
            }
        }

        return Line($"Map {container.Width}x{container.Height}x{container.LevelCount} seen now {seenCount} explored {exploredCount} of {fieldCount} cells including borders.");
    }

    private static void AddStructures(Player player, List<string> lines, List<SeatOffer> offers)
    {
        for (int i = 0; i < player.Structures.Count; i++)
        {
            PlayerStructure structure = player.Structures[i];
            string subject = Line($"S{i}");
            string line = Line($"{structure.GetName()} {structure.HexX},{structure.HexY},{structure.HexLevel}");
            if (structure is not City city)
            {
                lines.Add($"{subject} {line}");
                continue;
            }

            ProductionControl production = city.Production;
            lines.Add(Line($"{subject} City {line} {production.Status} {city.ActiveAction} queued {production.Queue.Count}"));
            if (production.Queue.Count != 0)
            {
                continue;
            }

            for (int slot = 0; slot < production.UnitProductions.Count; slot++)
            {
                if (!SeatBuildOffer.CanBuild(city, slot: slot).IsAllowed)
                {
                    continue;
                }

                int unitIndex = production.UnitProductions[slot].UnitIndex;
                string unitName = player.Engine.GamePack.UnitResources[unitIndex].GetUnitName();
                string handle = Line($"{subject}.{slot}");
                lines.Add(Line($"{handle} {unitName} {production.UnitProductionGold(slot)}/{production.UnitProductionGoldUpkeep(slot)}/{production.UnitProductionTime(slot)}"));
                offers.Add(new SeatBuildOffer(
                    handle,
                    subject: subject,
                    city: new MapCoordinate(city.HexX, Y: city.HexY, MapLevel: city.HexLevel),
                    cityName: city.GetName(),
                    slot: slot,
                    unitIndex: unitIndex,
                    unitName: unitName));
            }
        }
    }

    private static void AddArmy(StrategicMap map, PlayerId seat, ArmyHexSprite sprite, string name, Leader? leader, List<string> lines, List<SeatOffer> offers)
    {
        Army army = sprite.Army;
        SeatUnit[] units = [.. army.Units.Select(static troop => new SeatUnit(troop.UnitId, Name: troop.GetName()))];
        lines.Add(Line($"{name} {sprite.HexX},{sprite.HexY},{sprite.HexLevel} {string.Join(", ", values: army.Units.Select((troop, index) => Line($"{index} {(troop == leader ? SeatText.LeaderMark : "")}{troop.GetName()}/{troop.GetHitPoints()}/{troop.MovePoints}")))}"));
        MapLevel level = map.MapContainer[sprite.HexLevel];
        for (int number = 1; number <= HexGeometry.NeighborCount; number++)
        {
            (int x, int y) = HexGeometry.CenterHexNumberToHex(sprite.HexX, sprite.HexY, hexNumber: number);
            if (x < 0 || y < 0 || x >= level.Width || y >= level.Height)
            {
                continue;
            }

            if (map.FoggedForPlayer(x, y, mapLevel: sprite.HexLevel, player: seat))
            {
                lines.Add(Line($"{number} {x},{y} ?"));
                continue;
            }

            MapField field = level.GetField(x, y);
            string place = Line($"{x},{y} {field.TryGetTerrain()}/{field.OverlayType}{SiteText(field)}{ContactText(map, seat: seat, field: field)}");
            if (StepText(army, seat: seat, field: field) is not { } step)
            {
                lines.Add(Line($"{number} {place}"));
                continue;
            }

            string handle = Line($"{name}.{number}");
            lines.Add(Line($"{handle} {place} {step}"));
            offers.Add(new SeatStepOffer(
                handle,
                subject: name,
                source: new MapCoordinate(sprite.HexX, Y: sprite.HexY, MapLevel: sprite.HexLevel),
                target: new MapCoordinate(x, Y: y, MapLevel: sprite.HexLevel),
                units: units));
        }
    }

    private static string SiteText(MapField field) => field.FindNoneTransparentHexSprite<Structure>() is { } structure ? $" site {structure.GetName()}" : "";

    // Names only what the seat detects. An army whose units are all concealed from the seat leaves no trace in the view.
    private static string ContactText(StrategicMap map, PlayerId seat, MapField field)
    {
        if (field.FindArmyHexSprite()?.Army is not { } army)
        {
            return "";
        }

        if (army.Player == seat)
        {
            return Line($" own army {army.Units.Count} units");
        }

        int detectedCount = Enumerable.Range(0, count: army.Units.Count).Count(index => !army.GetUnitConcealedForPlayer(index, player: seat));
        return detectedCount == 0 ? "" : Line($" {field.GetMoveAction(seat)} {map.Players[army.Player].GetName()} {detectedCount} units");
    }

    /// <summary>
    /// The cost of the step for the whole army and the units that can make it, or null when no unit can. It reads the
    /// terrain and what the cursor shows over the field, so a hidden army does not change it.
    /// </summary>
    private static string? StepText(Army army, PlayerId seat, MapField field)
    {
        MoveAction action = field.GetMoveAction(seat);
        if (action is MoveAction.Attack or MoveAction.Negotiate)
        {
            return null;
        }

        Army? joined = action == MoveAction.Combine ? field.FindArmyHexSprite()?.Army : null;
        int[] ableUnits = [.. Enumerable.Range(0, count: army.Units.Count).Where(index => CanStep(TroopSelection.Of(army.Units, selected: [army.Units[index]])))];
        TroopSelection all = TroopSelection.All(army);
        return CanStep(all)
            ? Line($"cost {Cost(all)}")
            : ableUnits.Length == 0
            ? null
            : Line($"only units {string.Join(",", values: ableUnits)} cost {Cost(TroopSelection.Of(army.Units, selected: ableUnits.Select(index => army.Units[index])))}");

        int Cost(TroopSelection units) => army.CreateMovePointTable(units).CostOf(field.TerrainNumber, overlayIndex: field.OverlayType.ToOriginal() - MovementTables.FirstOverlay);

        bool CanStep(TroopSelection units)
            => Cost(units) is var cost && cost != MovePoints.Impassable && cost <= army.MovePoints(units) && joined?.CanCombine(army, units: units) != false;
    }
}
