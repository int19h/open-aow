using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Seats;

/// <summary>
/// An order for a town of the seat, or for another place of the seat that builds. It has one button of the production
/// window. All but the stop need a place without work, so an order never throws away what runs.
/// </summary>
internal abstract class SeatWorkOffer(string handle, string subject, MapCoordinate place, string placeName) : SeatOffer(handle)
{
    public sealed override string Subject => subject;

    public MapCoordinate Place => place;

    public string PlaceName => placeName;

    /// <summary>The place that builds, or null when it is no such place or not one of the seat.</summary>
    internal static ProductionControl? FindProduction(StrategicMap map, MapCoordinate place, PlayerId seat)
        => map.MapContainer.GetField(place.X, place.Y, place.MapLevel).FindNoneTransparentHexSprite<PlayerStructure>() is { } structure && structure.Player == seat
            ? ProductionOf(structure)
            : null;

    /// <summary>What builds in the place, or null for a place that builds nothing now.</summary>
    internal static ProductionControl? ProductionOf(PlayerStructure structure)
        => structure.Building || structure.IsRazed ? null : structure switch
        {
            City city => city.Production,
            ProductionPlace { MagicSphere: MagicSphere.None } workshop => workshop.ProductionControl,
            _ => null,
        };

    internal sealed override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => FindProduction(scout.Map, place: place, seat: scout.Seat) is { } production ? RefusalOf(production) : SeatText.CityIsGone;

    internal sealed override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units) => Started(Give(FindProduction(scout.Map, place: place, seat: scout.Seat)!));

    internal sealed override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => Ended(FindProduction(scout.Map, place: place, seat: scout.Seat) is { } production && IsGiven(production));

    /// <summary>Why the place does not take the order now, or null when it does.</summary>
    private protected virtual string? RefusalOf(ProductionControl production)
        => production.Queue.Count != 0
            ? SeatText.CityIsBusy
            : Check(production) is { IsAllowed: false } verdict ? verdict.Text ?? SeatText.CityRefuses : null;

    /// <summary>What the rules say about the order at a place without work.</summary>
    private protected abstract Verdict Check(ProductionControl production);

    /// <summary>Presses the button.</summary>
    /// <returns>Whether the game took the order.</returns>
    private protected abstract bool Give(ProductionControl production);

    /// <summary>Whether the place works on the order.</summary>
    private protected abstract bool IsGiven(ProductionControl production);

    /// <summary>The order that the place works on, or null for a place that stands idle or waits for gold.</summary>
    private protected static ProductionOrder? RunningOrder(ProductionControl production)
        => production is { Queue.Count: not 0, Status: ProductionControlStatus.Producing } ? production.Queue[0].Order : null;
}

/// <summary>Starts to build one unit.</summary>
internal sealed class SeatBuildOffer(string handle, string subject, MapCoordinate place, string placeName, int slot, int unitIndex, string unitName) : SeatWorkOffer(handle, subject: subject, place: place, placeName: placeName)
{
    public int Slot => slot;

    public int UnitIndex => unitIndex;

    public string UnitName => unitName;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.BuildDescription, unitName, PlaceName);

    /// <summary>
    /// Whether the place starts this unit now. The place itself also takes a unit that it has not installed, and one that
    /// the player cannot pay and that waits there. The window has no button for the first.
    /// </summary>
    internal static Verdict CanBuild(ProductionControl production, int slot)
        => !production.UnitProductions[slot].Researched
            ? new Verdict.Refused(SeatText.UnitIsNotInstalled)
            : production.CanProduceUnit(slot, isQueued: false) is { IsAllowed: false } refusal
            ? refusal
            : new ProduceUnit(slot, GroupId: 0).CanExecute(production);

    private protected override Verdict Check(ProductionControl production)
        => HasUnit(production, slot: slot, unitIndex: unitIndex) ? CanBuild(production, slot: slot) : new Verdict.Refused(SeatText.UnitIsNotOffered);

    private protected override bool Give(ProductionControl production) => production.ProduceUnit(slot, isQueued: false);

    private protected override bool IsGiven(ProductionControl production)
        => RunningOrder(production) is ProduceUnit order && order.Index == slot && HasUnit(production, slot: slot, unitIndex: unitIndex);

    /// <summary>Whether the list of the place still has the unit at this slot. A new race or a captured town has another list.</summary>
    internal static bool HasUnit(ProductionControl production, int slot, int unitIndex)
        => slot < production.UnitProductions.Count && production.UnitProductions[slot].UnitIndex == unitIndex;
}

/// <summary>Installs a unit of the list that the place cannot build yet.</summary>
internal sealed class SeatInstallOffer(string handle, string subject, MapCoordinate place, string placeName, int slot, int unitIndex, string unitName) : SeatWorkOffer(handle, subject: subject, place: place, placeName: placeName)
{
    public int Slot => slot;

    public int UnitIndex => unitIndex;

    public string UnitName => unitName;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.InstallDescription, PlaceName, unitName);

    private protected override Verdict Check(ProductionControl production)
        => !SeatBuildOffer.HasUnit(production, slot: slot, unitIndex: unitIndex) || production.UnitProductions[slot].Researched
            ? new Verdict.Refused(SeatText.UnitIsNotOffered)
            : production.CanResearchUnit(slot, isQueued: false) is { IsAllowed: false } refusal ? refusal : new ResearchSpell(slot).CanExecute(production);

    // The game answers false for an order that it took (Structur.PAS:670), so the effect decides.
    private protected override bool Give(ProductionControl production)
    {
        _ = production.ResearchUnit(slot, isQueued: false);
        return true;
    }

    private protected override bool IsGiven(ProductionControl production)
        => RunningOrder(production) is ResearchSpell order && order.Index == slot && SeatBuildOffer.HasUnit(production, slot: slot, unitIndex: unitIndex);
}

/// <summary>Builds the next wall of a town.</summary>
internal sealed class SeatWallOffer(string handle, string subject, MapCoordinate place, string placeName) : SeatWorkOffer(handle, subject: subject, place: place, placeName: placeName)
{
    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.WallDescription, PlaceName);

    private protected override Verdict Check(ProductionControl production)
        => production.ProductionCity()?.CanFortify(queue: false) is { IsAllowed: false } refusal ? refusal : new Fortify().CanExecute(production);

    private protected override bool Give(ProductionControl production) => production.ProductionCity()!.Fortify(queue: false);

    private protected override bool IsGiven(ProductionControl production) => RunningOrder(production) is Fortify;
}

/// <summary>Raises the level of a town.</summary>
internal sealed class SeatUpgradeOffer(string handle, string subject, MapCoordinate place, string placeName) : SeatWorkOffer(handle, subject: subject, place: place, placeName: placeName)
{
    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.UpgradeDescription, PlaceName);

    private protected override Verdict Check(ProductionControl production)
        => production.ProductionCity()?.CanUpgrade(queue: false) is { IsAllowed: false } refusal ? refusal : new Upgrade().CanExecute(production);

    private protected override bool Give(ProductionControl production) => production.ProductionCity()!.Upgrade(queue: false);

    private protected override bool IsGiven(ProductionControl production) => RunningOrder(production) is Upgrade;
}

/// <summary>Brings another race into a town.</summary>
internal sealed class SeatMigrateOffer(string handle, string subject, MapCoordinate place, string placeName, int race, string raceName) : SeatWorkOffer(handle, subject: subject, place: place, placeName: placeName)
{
    public int Race => race;

    public string RaceName => raceName;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.MigrateDescription, PlaceName, raceName);

    private protected override Verdict Check(ProductionControl production) => new Migrate(race).CanExecute(production);

    private protected override bool Give(ProductionControl production) => production.ProductionCity()!.Migrate(race);

    private protected override bool IsGiven(ProductionControl production) => RunningOrder(production) is Migrate order && order.Race == race;
}

/// <summary>Plunders a town until it is a ruin.</summary>
internal sealed class SeatLootOffer(string handle, string subject, MapCoordinate place, string placeName) : SeatWorkOffer(handle, subject: subject, place: place, placeName: placeName)
{
    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.LootDescription, PlaceName);

    private protected override Verdict Check(ProductionControl production) => new Loot().CanExecute(production);

    private protected override bool Give(ProductionControl production) => production.ProductionCity()!.Loot();

    private protected override bool IsGiven(ProductionControl production) => RunningOrder(production) is Loot;
}

/// <summary>Ends the work of a place. The game pays back the gold for the days that are left.</summary>
internal sealed class SeatStopWorkOffer(string handle, string subject, MapCoordinate place, string placeName) : SeatWorkOffer(handle, subject: subject, place: place, placeName: placeName)
{
    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.StopWorkDescription, PlaceName);

    private protected override string? RefusalOf(ProductionControl production) => production.Queue.Count == 0 ? SeatText.NothingToStop : null;

    private protected override Verdict Check(ProductionControl production) => Verdict.Allow;

    private protected override bool Give(ProductionControl production) => production.DeleteProductions();

    private protected override bool IsGiven(ProductionControl production) => production.Queue.Count == 0;
}

/// <summary>Burns down a place of the seat at once. The units inside do it, and the rules say whether they are strong enough.</summary>
internal sealed class SeatRazeOffer(string handle, string subject, MapCoordinate place, string placeName) : SeatOffer(handle)
{
    public override string Subject => subject;

    public MapCoordinate Place => place;

    public string PlaceName => placeName;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.RazeDescription, placeName);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => FindStructure(scout.Map) is not { } structure || structure.Player != scout.Seat
            ? SeatText.CityIsGone
            : structure.CanRaze(scout.Seat) is { IsAllowed: false } verdict ? verdict.Text ?? SeatText.PlaceDoesNotBurn : null;

    // The order of the seat is the answer to the question that the window asks a player.
    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units) => Started(FindStructure(scout.Map)!.RazeWithoutConfirmation(scout.Seat));

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units) => Ended(FindStructure(scout.Map) is { IsRazed: true });

    private PlayerStructure? FindStructure(StrategicMap map) => map.MapContainer.GetField(place.X, place.Y, place.MapLevel).FindNoneTransparentHexSprite<PlayerStructure>();
}

/// <summary>Builds a razed place again. The unit that does it is used up, and the place is of the seat.</summary>
internal sealed class SeatRebuildOffer(string handle, string subject, MapCoordinate place, string placeName, SeatUnit builder) : SeatOffer(handle)
{
    public override string Subject => subject;

    public MapCoordinate Place => place;

    public string PlaceName => placeName;

    public SeatUnit Builder => builder;

    public override int? LeavingUnit => builder.Id;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.RebuildDescription, builder.Name, placeName);

    /// <summary>The razed place that a unit of the seat can build again where it stands, or null.</summary>
    internal static Structure? FindRuin(StrategicMap map, MapCoordinate place)
        => map.MapContainer.GetField(place.X, place.Y, place.MapLevel).FindNoneTransparentHexSprite<Structure>() is { IsRazed: true, Building: false } structure ? structure : null;

    /// <summary>The first unit of the army that can build. The leader never does it, because the work uses the unit up.</summary>
    internal static Troop? FindBuilder(Army army, Troop? leader) => army.Units.FirstOrDefault(troop => troop != leader && troop.GetAbilityEnabled(AbilityId.Construct));

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => FindTroop(scout) is not { } troop || troop.Player != scout.Seat || troop.Location != place
            ? SeatText.UnitsAreGone
            : FindRuin(scout.Map, place: place) is not { } ruin
            ? SeatText.NothingToRebuild
            : ruin.CanRebuild(troop) is { IsAllowed: false } verdict ? verdict.Text ?? SeatText.NothingToRebuild : null;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units) => Started(FindRuin(scout.Map, place: place)!.Rebuild(FindTroop(scout)!));

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => Ended(FindTroop(scout) is null && scout.Map.MapContainer.GetField(place.X, place.Y, place.MapLevel).FindNoneTransparentHexSprite<Structure>() is { } structure && structure.BuildingPlayer == scout.Seat);

    private Troop? FindTroop(SeatScout scout) => scout.Map.UnitControl.FindUnitInPlay(builder.Id);
}
