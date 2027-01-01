using System.Globalization;
using System.Text.Json.Serialization;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;

namespace Aow.Game.Seats;

/// <summary>
/// One order that a view offers to its seat. It holds ids and places and no game object, so a reply that arrives
/// late finds the game as it is then. <see cref="Refusal"/> asks the rules again when the order runs. The journal
/// stores the offer, so each constructor parameter has a public property.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(SeatBuildOffer), typeDiscriminator: "build")]
[JsonDerivedType(typeof(SeatStepOffer), typeDiscriminator: "step")]
[JsonDerivedType(typeof(SeatEndOffer), typeDiscriminator: "end")]
public abstract class SeatOffer(string handle)
{
    public string Handle => handle;

    /// <summary>The units that an order on this offer chooses from, in the order of the view.</summary>
    public virtual IReadOnlyList<SeatUnit> Units => [];

    [JsonIgnore]
    public virtual bool EndsTurn => false;

    /// <summary>The city or the army that the order is about.</summary>
    public abstract string Subject { get; }

    /// <summary>Whether this order makes no sense after <paramref name="earlier"/> failed.</summary>
    public virtual bool DependsOn(SeatOffer earlier) => earlier.Subject == Subject;

    public abstract string Describe(IReadOnlyList<SeatUnit> units);

    /// <summary>Why the order is not legal now, or null when it is.</summary>
    internal abstract string? Refusal(StrategicMap map, PlayerId seat, IReadOnlyList<SeatUnit> units);

    /// <summary>Gives the order to the game. Only after <see cref="Refusal"/> returned null.</summary>
    internal abstract bool Start(StrategicMap map, PlayerId seat, IReadOnlyList<SeatUnit> units);

    /// <summary>Whether the order had its effect. Asked when the game is idle again.</summary>
    internal abstract bool HasTakenEffect(StrategicMap map, PlayerId seat, IReadOnlyList<SeatUnit> units);

    private protected static string Format(string text, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, format: text, args: arguments);
}

/// <summary>A unit of a view: its id in the game and the name that the view shows.</summary>
public readonly record struct SeatUnit(int Id, string Name);

/// <summary>Starts to build one unit in an idle city.</summary>
internal sealed class SeatBuildOffer(string handle, string subject, MapCoordinate city, string cityName, int slot, int unitIndex, string unitName) : SeatOffer(handle)
{
    public override string Subject => subject;

    public MapCoordinate City => city;

    public string CityName => cityName;

    public int Slot => slot;

    public int UnitIndex => unitIndex;

    public string UnitName => unitName;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.BuildDescription, unitName, cityName);

    internal override string? Refusal(StrategicMap map, PlayerId seat, IReadOnlyList<SeatUnit> units)
    {
        if (FindCity(map) is not { } target || target.Player != seat)
        {
            return SeatText.CityIsGone;
        }

        ProductionControl production = target.Production;
        return production.Queue.Count != 0
            ? SeatText.CityIsBusy
            : slot >= production.UnitProductions.Count || production.UnitProductions[slot].UnitIndex != unitIndex
            ? SeatText.UnitIsNotOffered
            : CanBuild(target, slot: slot) is { IsAllowed: false } verdict ? verdict.Text ?? SeatText.CityRefuses : null;
    }

    internal override bool Start(StrategicMap map, PlayerId seat, IReadOnlyList<SeatUnit> units) => FindCity(map)!.Produce(slot, queue: false);

    internal override bool HasTakenEffect(StrategicMap map, PlayerId seat, IReadOnlyList<SeatUnit> units)
        => FindCity(map) is { Production: { Queue.Count: not 0, Status: ProductionControlStatus.Producing } production } target
            && target.Player == seat
            && production.Queue[0].Order is ProduceUnit order
            && order.Index == slot
            && production.UnitProductions[slot].UnitIndex == unitIndex;

    /// <summary>Whether the city starts this unit now. The city itself also queues a unit that the player cannot pay, and it waits there.</summary>
    internal static Verdict CanBuild(City city, int slot) => city.CanProduce(slot, queue: false) is { IsAllowed: false } refusal ? refusal : new ProduceUnit(slot, GroupId: 0).CanExecute(city.Production);

    private City? FindCity(StrategicMap map) => map.MapContainer.GetField(city.X, city.Y, city.MapLevel).FindNoneTransparentHexSprite<City>();
}

/// <summary>Moves chosen units of one army to a neighbor field.</summary>
internal sealed class SeatStepOffer(string handle, string subject, MapCoordinate source, MapCoordinate target, IReadOnlyList<SeatUnit> units) : SeatOffer(handle)
{
    // A path holds the field where it starts and each field that it enters.
    private const int DirectPathCount = 2;

    public override IReadOnlyList<SeatUnit> Units => units;

    public override string Subject => subject;

    public MapCoordinate Source => source;

    public MapCoordinate Target => target;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.StepDescription, string.Join(", ", values: units.Select(static unit => unit.Name)), target.X, target.Y);

    internal override string? Refusal(StrategicMap map, PlayerId seat, IReadOnlyList<SeatUnit> units)
    {
        if (FindUnits(map, seat: seat, units: units) is not (var sprite, var selection))
        {
            return SeatText.UnitsAreGone;
        }

        if (map.FoggedForPlayer(target.X, target.Y, mapLevel: target.MapLevel, player: seat))
        {
            return SeatText.TargetIsHidden;
        }

        MapField field = map.MapContainer.GetField(target.X, target.Y, target.MapLevel);
        MoveAction action = field.GetMoveAction(seat);
        if (action is MoveAction.Attack or MoveAction.Negotiate)
        {
            return SeatText.TargetIsTaken;
        }

        if (action == MoveAction.Combine && !field.FindArmyHexSprite()!.Army.CanCombine(sprite.Army, units: selection))
        {
            return SeatText.TargetIsFull;
        }

        using MoveControlSettings path = ArmyHexSprite.FindPath(sprite, units: selection, target.X, target.Y, mapLevel: target.MapLevel);
        return path.Path.Count != DirectPathCount
            ? SeatText.NoDirectStep
            : path.Path.MovePointsToPosition(sprite.Army.MovePoints(selection)) != 0 ? SeatText.NotEnoughMovement : null;
    }

    internal override bool Start(StrategicMap map, PlayerId seat, IReadOnlyList<SeatUnit> units)
        => FindUnits(map, seat: seat, units: units) is (var sprite, var selection)
            && ArmyHexSprite.MoveArmyMapCoordinate(sprite, units: selection, target.X, target.Y, mapLevel: target.MapLevel, force: false);

    internal override bool HasTakenEffect(StrategicMap map, PlayerId seat, IReadOnlyList<SeatUnit> units)
        => FindUnits(map, seat: seat, units: units) is (var sprite, _) && new MapCoordinate(sprite.HexX, Y: sprite.HexY, MapLevel: sprite.HexLevel) == target;

    // Null when the units are not together in one army of the seat. A save in the middle of a step can put them on
    // another field beside their army (deviations.md section 220), so the units say where the step starts.
    private static (ArmyHexSprite Sprite, TroopSelection Units)? FindUnits(StrategicMap map, PlayerId seat, IReadOnlyList<SeatUnit> units)
    {
        foreach (Army army in map.Players[seat].Armies)
        {
            TroopSelection selection = TroopSelection.Of(army.Units, selected: army.Units.Where(troop => units.Any(unit => unit.Id == troop.UnitId)));
            if (selection.Count == units.Count && army.FindArmyHexSprite() is { } sprite)
            {
                return (sprite, selection);
            }
        }

        return null;
    }
}

/// <summary>Ends the turn of the seat. It waits for every order before it.</summary>
internal sealed class SeatEndOffer(int day) : SeatOffer(EndHandle)
{
    public const string EndHandle = "END";

    [JsonIgnore]
    public override bool EndsTurn => true;

    public override string Subject => EndHandle;

    public int Day => day;

    public override bool DependsOn(SeatOffer earlier) => true;

    public override string Describe(IReadOnlyList<SeatUnit> units) => SeatText.EndDescription;

    internal override string? Refusal(StrategicMap map, PlayerId seat, IReadOnlyList<SeatUnit> units) => null;

    internal override bool Start(StrategicMap map, PlayerId seat, IReadOnlyList<SeatUnit> units) => AbilityRules.EndPlayerTurn(seat, map.Engine);

    internal override bool HasTakenEffect(StrategicMap map, PlayerId seat, IReadOnlyList<SeatUnit> units) => map.CurrentPlayer != seat || map.Day != day;
}
