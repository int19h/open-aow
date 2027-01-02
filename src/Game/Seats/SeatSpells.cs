using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Rtl;

namespace Aow.Game.Seats;

/// <summary>What a cast is aimed at. A cast without a target has none.</summary>
/// <param name="Handle">The name of the target in the handle of the offer.</param>
/// <param name="Place">The field that the spell gets.</param>
/// <param name="Unit">The unit of a spell on units, or null.</param>
/// <param name="Contact">The foreign army that the spell is for, or null.</param>
public sealed record SeatSpellTarget(string Handle, string Name, MapCoordinate Place, int? Unit = null, int? Contact = null)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatSpellTarget does not support identity hashing on the game thread (issue 417).");
}

/// <summary>The cast of an order. The game reports its end, so a cast without a price counts like any other.</summary>
/// <param name="Caster">The id of the hero.</param>
/// <param name="Spell">The number of the spell.</param>
public readonly record struct SeatCastMark(int Caster, int Spell, bool IsDone);

/// <summary>
/// The part of a view about the magic of the seat: the mana, the split of the power, what runs and the most useful casts
/// on the map. The purpose of a spell finds the target and the place in the list, so a new spell needs no list of names.
/// A cast in a battle stays with the fast battle.
/// </summary>
internal sealed class SeatSpells(SeatScout scout, SeatLand land, SeatDangers dangers)
{
    private const int LongestCastList = 6;

    /// <summary>How many spells of one purpose come into the list, so that other purposes have room.</summary>
    private const int LongestPurposeList = 2;

    /// <summary>A spell that a hero prepares for more days is not worth an offer.</summary>
    private const int LongestPreparation = 8;

    /// <summary>The mana pays the upkeep of a new enchantment for at least this many days.</summary>
    private const int ShortestPay = 10;

    private const int LongestRunningList = 6, LongestDearList = 3;
    private const int LongestEffect = 120;

    /// <summary>A storm reaches this far around its field.</summary>
    private const int StormRadius = 4;

    /// <summary>The view of a scouting spell, and the share of it that the seat does not know yet.</summary>
    private const int ScoutRadius = 14, ScoutShare = 4;

    /// <summary>An army this far from the caster has a shore inside the range of the spell. Another way of this many days makes a bridge needless, and land with fewer fields is not worth one.</summary>
    private const int BridgeReach = 16, LongestDetour = 4, SmallestLand = 15;

    /// <summary>How far from the caster a summoned unit arrives.</summary>
    private const int ArrivalRadius = 2;

    /// <summary>An own unit or army is worth a healing when it lost one part of this many of its hit points.</summary>
    private const int HurtShare = 4;

    private readonly SeatScout _scout = scout;
    private readonly SeatLand _land = land;
    private readonly SeatDangers _dangers = dangers;
    private readonly List<string> _lines = [];
    private readonly List<SeatOffer> _offers = [];
    private readonly List<string> _readyCasts = [];
    private readonly SortedSet<int> _namedContacts = [];
    private readonly SortedSet<int> _namedSites = [];

    // The place to go behind the water that a spell can freeze.
    private readonly Dictionary<MapCoordinate, int> _bridgeGoals = [];

    public IReadOnlyList<string> Lines => _lines;

    public IReadOnlyList<SeatOffer> Offers => _offers;

    /// <summary>The orders that the heroes with a ready spell wait for.</summary>
    public IReadOnlyList<string> ReadyCasts => _readyCasts;

    /// <summary>The foreign armies that the casts name.</summary>
    public IReadOnlySet<int> NamedContacts => _namedContacts;

    /// <summary>The foreign sites that the casts name.</summary>
    public IReadOnlySet<int> NamedSites => _namedSites;

    /// <summary>The own hero who can cast on the map, or null.</summary>
    public static Hero? FindCaster(SeatScout scout, int hero) => CastersOf(scout).FirstOrDefault(caster => caster.UnitId == hero);

    /// <summary>The own unit, or null.</summary>
    public static Troop? FindUnit(SeatScout scout, int? unit)
        => unit is { } id ? scout.Player.Armies.Select(army => army.Units.FindId(id)).FirstOrDefault(static troop => troop is not null) : null;

    /// <summary>The spells of the book of the map, the highest level first.</summary>
    public static IEnumerable<Spell> SpellsOf(SeatScout scout)
    {
        SpellList spells = new();
        scout.Player.MagicControl.ListSpells(spells, spellTypes: SpellTypes.Unit | SpellTypes.Global);
        return Enumerable.Range(0, count: spells.Count).Select(index => spells[index]!)
            .Where(static spell => spell.IsEnabled && spell.SpellControlTypes.Contains(SpellControlTypes.Global))
            .OrderByDescending(static spell => spell.SpellLevel).ThenBy(static spell => spell.SpellId.Value);
    }

    /// <summary>Whether the hero casts the spell at this moment. A hero who prepares one casts only that one, once it is ready.</summary>
    public static Verdict CanCast(Hero caster, Spell spell)
        => caster.CanCastSpellInstantly(spell.SpellId, mana: caster.CastingMana(spell)) is { IsAllowed: false } refusal ? refusal : spell.CanActivate(caster);

    /// <summary>Why the game refuses a cast, or null when it allows it.</summary>
    public static string? ReasonOf(Verdict verdict) => verdict.IsAllowed ? null : verdict.Text is { Length: > 0 } text ? text : SeatText.SpellIsRefused;

    /// <summary>Whether own units stand so near that a storm on the field harms them.</summary>
    public static bool IsNearOwnUnits(SeatScout scout, MapCoordinate place) => scout.Player.Armies.Any(army => SeatScout.Distance(army.Location, second: place) <= StormRadius);

    public void Read()
    {
        PlayerMagicControl magic = _scout.Player.MagicControl;
        Hero[] casters = [.. CastersOf(_scout)];
        Spell[] spells = [.. SpellsOf(_scout)];
        Cast[] usefulCasts = [.. casters.SelectMany(caster => spells.Select(spell => FindCast(caster, spell: spell))).OfType<Cast>()];
        string shares = string.Join(' ', values: SeatPowerOffer.Steps.Where(step => step != magic.ResearchPercentage).Select(SeatPowerOffer.HandleOf));
        _lines.Add(SeatView.Line($"Magic: mana {magic.Mana}, income {magic.GetManaIncome()} and upkeep {magic.GetManaUpkeep()} a day. {shares} set how many percent of the power go to research, now {magic.ResearchPercentage}. {RunningText(magic)}{(casters.Length == 0 ? $" {SeatText.NoCaster}" : "")}{DearText(usefulCasts)}"));
        _offers.AddRange(SeatPowerOffer.Steps.Where(step => step != magic.ResearchPercentage).Select(static step => new SeatPowerOffer(SeatPowerOffer.HandleOf(step), percent: step)));
        List<Cast> casts = [.. usefulCasts.Where(static cast => !cast.IsDear && !cast.Caster.Casting())
            .OrderBy(static cast => cast.Spell.Purpose).ThenBy(static cast => cast.DayCount).ThenByDescending(static cast => cast.Spell.SpellLevel)
            .DistinctBy(static cast => cast.Spell.SpellId)
            .GroupBy(static cast => cast.Spell.Purpose).SelectMany(static group => group.Take(LongestPurposeList)).Take(LongestCastList)];
        foreach (Hero caster in casters)
        {
            // A spell that is ready waits for its second order, so the list for the other heroes never takes its place.
            AddCaster(caster, casts: [.. (caster.Casting() ? usefulCasts : [.. casts]).Where(cast => cast.Caster == caster)]);
        }
    }

    private static IEnumerable<Hero> CastersOf(SeatScout scout)
        => scout.Player.Armies.Where(static army => army.FindArmyHexSprite() is not null).SelectMany(static army => army.Units).OfType<Hero>().Where(static hero => hero.GetCastingPointsMax() > 0).OrderBy(static hero => hero.UnitId);

    private void AddCaster(Hero caster, IReadOnlyList<Cast> casts)
    {
        string subject = SeatView.Line($"C{caster.UnitId}");
        string name = $"{subject} {caster.GetName()}";
        if (caster.CastingSpellId is { } prepared)
        {
            string handle = $"{subject}.{SeatStopCastOffer.Word}", spellName = _scout.Map.Engine.GamePack.SpellControl[prepared].SpellName;
            string castHandle = casts.Count == 0 ? SeatView.Line($"{subject}.{prepared.Value}") : HandleOf(casts[0]);
            string state = !caster.CastingReady()
                ? SeatView.Line($"prepares {spellName}, ready in {caster.CastingTurnsLeft()} days. Then it waits for a second order, {castHandle}")
                : casts.Count == 0
                ? SeatView.Line($"is ready with {spellName} and waits. No good target now, {castHandle} comes back with one")
                : SeatView.Line($"is ready with {spellName} and waits for your order {castHandle}");
            _lines.Add($"{name} {state}. {handle} gives the spell up and brings the mana back");
            if (caster.CastingReady())
            {
                _readyCasts.Add(casts.Count == 0 ? $"{handle} or wait for a target for {spellName}" : $"{castHandle} or {handle}");
            }

            _offers.Add(new SeatStopCastOffer(handle, subject: subject, caster: caster.UnitId, spell: prepared.Value, spellName: spellName));
        }
        else
        {
            _lines.Add(SeatView.Line($"{name} has {caster.CastingPoints} of {caster.GetCastingPointsMax()} casting points today{(casts.Count == 0 ? ", nothing useful to cast now" : "")}"));
        }

        foreach (Cast cast in casts)
        {
            Spell spell = cast.Spell;
            bool isNow = cast.DayCount == 0;
            string handle = HandleOf(cast);
            string target = cast.Target is { } known ? $" {(isNow ? "on" : "for example on")} {known.Name}" : "";
            string price = caster.Casting() ? "already paid" : SeatView.Line($"{caster.CastingMana(spell)} mana");
            string upkeep = spell.ManaUpkeep > 0 ? SeatView.Line($" and {spell.ManaUpkeep} a day") : "";
            _lines.Add($"{handle} {spell.SpellName}{target}, {price}{upkeep}{(isNow ? "" : SeatView.Line($", ready in {cast.DayCount} days"))}{NoteOf(cast)}: {EffectOf(spell)}");
            _offers.Add(isNow
                ? new SeatCastOffer(handle, subject: subject, caster: caster.UnitId, spell: spell.SpellId.Value, spellName: spell.SpellName, target: cast.Target)
                : new SeatPrepareOffer(handle, subject: subject, caster: caster.UnitId, spell: spell.SpellId.Value, spellName: spell.SpellName));
            NameTarget(cast.Target);
        }
    }

    // What the cast does to the ice and the water at its target.
    private string NoteOf(Cast cast)
    {
        if (cast is { Spell.Purpose: SpellPurpose.Bridge, DayCount: var days })
        {
            return days == 0 ? SeatView.Line($", a sure way to the end of day {_scout.Map.Day + 1}") : ", a sure way on the day of the cast and the next one";
        }

        if (cast.Spell is not FireStormSpell || cast.Target is not { Contact: { } number, Place: { MapLevel: 0 } place } || !_scout.GroundAt(place).IsIce || _scout.FindContact(number) is not { } contact)
        {
            return "";
        }

        int lostCount = contact.Units.Count(static unit => MovementTables.MovePointTables[(int)unit.MoveTypes].CostOf(TerrainType.Water.ToOriginal(), overlayIndex: 0) == MovePoints.Impassable);
        return SeatView.Line($", the ice there melts and {lostCount} of {contact.Units.Count} units drown unless another one carries them");
    }

    private static string HandleOf(Cast cast)
        => SeatView.Line($"C{cast.Caster.UnitId}.{cast.Spell.SpellId.Value}{(cast is { DayCount: 0, Target: { } aim } ? $".{aim.Handle}" : "")}");

    private void NameTarget(SeatSpellTarget? target)
    {
        if (target?.Contact is { } contact)
        {
            _ = _namedContacts.Add(contact);
        }
        else if (target is { Place: var water } && _bridgeGoals.TryGetValue(water, out int goal))
        {
            _ = _namedSites.Add(goal);
        }
        else if (target is { Unit: null, Place: var place } && _scout.FindSite(place) is { } site && site.Owner != _scout.Seat.Index)
        {
            _ = _namedSites.Add(site.Number);
        }
    }

    // The cast of the hero with the best target, or null when it is not allowed or not useful now. Without enough mana the
    // other tests stay the same, so a spell that the seat can save for is one that mana alone brings.
    private Cast? FindCast(Hero caster, Spell spell)
    {
        int need = caster.Casting() ? 0 : ManaNeedOf(spell, price: caster.CastingMana(spell));
        bool isDear = need > _scout.Player.MagicControl.Mana;
        int? dayCount = !isDear && CanCast(caster, spell: spell).IsAllowed
            ? 0
            : !caster.Casting() && caster.CastingTurns(spell) is >= 0 and <= LongestPreparation and var turns && (isDear ? spell.CanActivate(caster) : caster.CanCastSpell(spell.SpellId)).IsAllowed
            ? turns
            : null;
        return dayCount is { } days && FindTarget(caster, spell: spell) is (true, var target) ? new Cast(caster, spell: spell, target: target, dayCount: days, manaNeed: need, isDear: isDear) : null;
    }

    // The price, and for an enchantment the mana that pays it for the shortest time.
    private int ManaNeedOf(Spell spell, int price)
    {
        PlayerMagicControl magic = _scout.Player.MagicControl;
        int loss = magic.GetManaUpkeep() + spell.ManaUpkeep - magic.GetManaIncome();
        return spell.ManaUpkeep == 0 || loss <= 0 ? price : price + (loss * ShortestPay);
    }

    private (bool IsUseful, SeatSpellTarget? Target) FindTarget(Hero caster, Spell spell)
    {
        MapCoordinate home = caster.Location;
        return spell.Purpose switch
        {
            SpellPurpose.Escape => (_dangers.IsOutnumbered(home), null),
            SpellPurpose.Retreat => _dangers.IsOutnumbered(home) ? First(OwnTowns().Where(town => !_dangers.IsOutnumbered(town.Place))) : default,
            SpellPurpose.Strike => First(Enemies().Where(enemy => !IsNearOwnUnits(_scout, place: enemy.Place))),
            SpellPurpose.Mend => First(OwnUnits().Where(static troop => IsHurt(troop.Hits - troop.GetHitPoints(), full: troop.Hits)).OrderByDescending(static troop => troop.Hits - troop.GetHitPoints()).Select(AimAt)),
            SpellPurpose.MendArea => First(_scout.Player.Armies.Where(static army => army.FindArmyHexSprite() is not null)
                .Select(static army => (Army: army, Loss: army.Units.Sum(static troop => troop.Hits - troop.GetHitPoints()))).Where(static entry => IsHurt(entry.Loss, full: entry.Army.Units.Sum(static troop => troop.Hits)))
                .OrderByDescending(static entry => entry.Loss).ThenBy(static entry => SeatGroup.Of(entry.Army).Number).Select(static entry => new SeatSpellTarget(SeatGroup.Of(entry.Army).Name, Name: SeatGroup.Of(entry.Army).Name, Place: entry.Army.Location))),
            SpellPurpose.Prosper => First(OwnTowns()),
            SpellPurpose.Scout => (HasUnknownLand(home), null),
            SpellPurpose.Bridge => First(Bridges(home)),
            SpellPurpose.Summon => (spell is not SummonSpell summon || summon.UnitIndices.Items.All(unit => HasRoom(home, unit: unit.Resolve(_scout.Map.Engine.GamePack.UnitResources).Resource!)), null),
            SpellPurpose.Rule => (true, null),
            SpellPurpose.Strengthen => First(OwnUnits().OrderByDescending(troop => troop == _scout.Player.Leader).ThenByDescending(static troop => troop.UnitLevel).ThenByDescending(static troop => troop.GetHitPoints()).Select(AimAt)),
            SpellPurpose.Raid => First(_scout.Sites.Where(site => site.Kind == SeatSiteKind.Town && site.IsSeen && site.Owner != _scout.Seat.Index && (site.IsRazed ? _scout.SeesEmpty(site) : _scout.IsHostile(site.Owner)))
                .Select(static site => new SeatSpellTarget(SeatView.Line($"P{site.Number}"), Name: SeatView.Line($"P{site.Number} {site.Name}"), Place: site.Place))),
            SpellPurpose.Block => First(Enemies().Select(FindWay).OfType<SeatSpellTarget>()),
            SpellPurpose.Other or _ => default,
        };

        // The nearest of two equal targets comes first, because the order before it stays.
        (bool IsUseful, SeatSpellTarget? Target) First(IEnumerable<SeatSpellTarget> targets)
            => targets.FirstOrDefault(target => spell.AllowsTarget(caster, target: FindUnit(_scout, unit: target.Unit), place: target.Place)) is { } found ? (true, found) : default;
    }

    // The casts that only lack mana, the cheapest first, so that the seat can save for one.
    private static string DearText(IReadOnlyList<Cast> casts)
    {
        string[] names = [.. casts.Where(cast => cast.IsDear && !casts.Any(other => !other.IsDear && other.Spell == cast.Spell))
            .OrderBy(static cast => cast.ManaNeed).DistinctBy(static cast => cast.Spell.SpellId).Take(LongestDearList).Select(static cast => SeatView.Line($"{cast.Spell.SpellName} {cast.ManaNeed}"))];
        return names.Length == 0 ? "" : $" Too little mana yet for {string.Join(", ", values: names)}.";
    }

    private static bool IsHurt(int loss, int full) => loss * HurtShare >= full && loss > 0;

    private IEnumerable<Troop> OwnUnits() => _scout.Player.Armies.Where(static army => army.FindArmyHexSprite() is not null).SelectMany(static army => army.Units).OrderBy(static troop => troop.UnitId);

    private static SeatSpellTarget AimAt(Troop troop)
        => new(SeatView.Line($"U{troop.UnitId}"), Name: $"{troop.GetName()} of {SeatGroup.Of(troop.ArmyOwner!).Name}", Place: troop.Location, Unit: troop.UnitId);

    // The own towns, the one with the highest income first.
    private IEnumerable<SeatSpellTarget> OwnTowns()
        => Enumerable.Range(0, count: _scout.Player.Structures.Count).Select(index => _scout.Player.Structures[index]).OfType<City>().Where(static city => !city.IsRazed)
            .Select(city => (City: city, Site: _scout.FindSite(new MapCoordinate(city.HexX, Y: city.HexY, MapLevel: city.HexLevel))!))
            .OrderByDescending(static town => town.City.GetIncome()).ThenBy(static town => town.Site.Number)
            .Select(static town => new SeatSpellTarget(SeatView.Line($"S{town.Site.Number}"), Name: SeatView.Line($"S{town.Site.Number} {town.City.GetName()}"), Place: town.Site.Place));

    // The hostile armies that the seat sees now, the strongest first. Most independents stay where they are, so they come last.
    private IEnumerable<SeatSpellTarget> Enemies()
        => _scout.Contacts.Where(contact => contact.IsSeen && _scout.IsHostile(contact.Player))
            .OrderBy(static contact => SeatDangers.IsIndependent(contact)).ThenByDescending(static contact => contact.Units.Sum(static unit => unit.HitPoints)).ThenBy(static contact => contact.Number)
            .Select(static contact => new SeatSpellTarget(SeatView.Line($"E{contact.Number}"), Name: SeatView.Line($"E{contact.Number}"), Place: contact.Place, Contact: contact.Number));

    // The field beside the enemy that is nearest to something of the seat.
    private SeatSpellTarget? FindWay(SeatSpellTarget enemy)
    {
        MapCoordinate[] own = [.. _scout.Player.Armies.Select(static army => army.Location), .. OwnTowns().Select(static town => town.Place)];
        MapCoordinate[] fields = [.. _land.NeighborsOf(enemy.Place).Where(_land.IsFree).OrderBy(field => own.Min(place => SeatScout.Distance(place, second: field)))];
        return fields.Length == 0 ? null : enemy with { Name = $"the way of {enemy.Name}", Place = fields[0] };
    }

    // A summoned unit arrives on a field of this small area, by what the seat knows.
    private bool HasRoom(MapCoordinate place, UnitResource unit)
    {
        MovePointTable table = MovementTables.MovePointTables[(int)unit.MoveTypes];
        HexNumberWalkData walk = new(place.X, place.Y, radius: 0);
        while (walk.Radius <= ArrivalRadius)
        {
            MapCoordinate field = new(walk.X, Y: walk.Y, MapLevel: place.MapLevel);
            if (_land.IsOnMap(field) && _scout.GroundAt(field) is { IsKnown: true } ground && table.CostOf(ground.Terrain, overlayIndex: ground.OverlayIndex) != MovePoints.Impassable
                && (_land.IsFree(field) || _scout.Player.Armies.Any(army => army.Location == field && army.Units.Count < army.MaxSize())))
            {
                return true;
            }

            walk.Advance();
        }

        return false;
    }

    private bool HasUnknownLand(MapCoordinate place)
    {
        int fieldCount = 0, unknownCount = 0;
        HexNumberWalkData walk = new(place.X, place.Y, radius: 0);
        while (walk.Radius <= ScoutRadius)
        {
            MapCoordinate field = new(walk.X, Y: walk.Y, MapLevel: place.MapLevel);
            if (_land.IsOnMap(field))
            {
                fieldCount++;
                unknownCount += _scout.GroundAt(field).IsKnown ? 0 : 1;
            }

            walk.Advance();
        }

        return unknownCount * ScoutShare >= fieldCount;
    }

    // The water beside an own army that parts it from land without another way. The army stands at the shore today and has to
    // be over on the next day, because that is as long as the ice is sure. The land with the nearest place to go comes first.
    private IEnumerable<SeatSpellTarget> Bridges(MapCoordinate home)
    {
        List<(SeatSpellTarget Target, int Cost)> bridges = [];
        foreach (Army army in _scout.Player.Armies.Where(army => army.FindArmyHexSprite() is not null && army.Location.MapLevel == home.MapLevel && SeatScout.Distance(army.Location, second: home) <= BridgeReach).OrderBy(static army => SeatGroup.Of(army).Number))
        {
            SeatWalker walker = SeatWalker.Of(army, units: TroopSelection.All(army));
            if (walker.PointsEachDay <= 0 || walker.IsSafeOnIce)
            {
                continue;
            }

            HashSet<MapCoordinate> reached = [];
            List<MapCoordinate> shore = [];
            _land.Search(army.Location, walker: walker, maximumCost: walker.PointsEachDay * LongestDetour, ignoresArmies: false, visit: (field, cost) =>
            {
                _ = reached.Add(field);
                if (cost <= walker.PointsToday && (cost == 0 || _land.IsFree(field)))
                {
                    shore.Add(field);
                }

                return true;
            });

            // The spell freezes the field and the six around it.
            HashSet<MapCoordinate> judged = [];
            foreach ((MapCoordinate center, MapCoordinate far) in from field in shore
                                                                  from center in _land.NeighborsOf(field).Where(Freezes)
                                                                  from ice in _land.NeighborsOf(center).Where(Freezes).Append(center)
                                                                  from far in _land.NeighborsOf(ice)
                                                                  where !reached.Contains(far) && _land.IsFree(far) && !_scout.GroundAt(far).IsIce && _land.EntryCost(walker, field: far) != MovePoints.Impassable && Cost(center) + (ice == center ? 0 : Cost(ice)) + _land.EntryCost(walker, field: far) <= walker.PointsEachDay
                                                                  select (center, far))
            {
                if (judged.Contains(far) || FindPlaceBehind(far, walker: walker, judged: judged) is not { } goal)
                {
                    continue;
                }

                string name = SeatGroup.Of(army).Name, place = goal.Site is { } site ? SeatView.Line($" and P{site.Number} {site.Name} behind it") : "";
                if (goal.Site is not null)
                {
                    _bridgeGoals[center] = goal.Site.Number;
                }

                bridges.Add((new SeatSpellTarget(name, Name: $"the water at {SeatView.PlaceText(center)}, so that {name} gets to the land at {SeatView.PlaceText(far)}{place}", Place: center), goal.Cost));
            }

            int Cost(MapCoordinate field) => walker.CostOf(_scout.GroundAt(field).Frozen!.Value);
        }

        return bridges.OrderBy(static bridge => bridge.Cost).Select(static bridge => bridge.Target);

        bool Freezes(MapCoordinate field) => _scout.GroundAt(field).Frozen is not null && _land.IsFree(field);
    }

    // The nearest place to go in the land behind a bridge, or the land alone when it is large. Null for land that is not worth it.
    private (SeatSite? Site, int Cost)? FindPlaceBehind(MapCoordinate far, SeatWalker walker, HashSet<MapCoordinate> judged)
    {
        (SeatSite? Site, int Cost)? found = null;
        int fieldCount = 0, longest = walker.PointsEachDay * LongestDetour;
        _land.Search(far, walker: walker, maximumCost: longest, ignoresArmies: false, visit: (field, cost) =>
        {
            _ = judged.Add(field);
            fieldCount++;
            found ??= _scout.Sites.FirstOrDefault(site => SeatArmies.IsInteresting(_scout, site: site) && site.Fields.Any(part => SeatScout.Distance(part, second: field) <= 1)) is { } site ? (site, cost) : null;
            return true;
        });
        return found ?? (fieldCount >= SmallestLand ? (null, longest) : null);
    }

    // The own enchantments with their price, and what everybody knows about the ones of the realm.
    private string RunningText(PlayerMagicControl magic)
    {
        string[] own = [.. Enumerable.Range(0, count: magic.Enchantments.Count).Select(index => magic.Enchantments[index]).OrderByDescending(static enchantment => enchantment.Upkeep)
            .Select(static enchantment => SeatView.Line($"{enchantment.GetName()} on {enchantment.GetBinding()} {enchantment.Upkeep}"))];
        GlobalEnchantmentList realm = _scout.Map.GlobalMagicControl.Enchantments;
        string[] all =
        [
            .. Enumerable.Range(0, count: realm.Count).Select(index => realm[index]).Where(enchantment => enchantment.PlayerIndex == _scout.Seat || enchantment.VisibleForPlayer(_scout.Seat))
                .Select(enchantment => SeatView.Line($"{enchantment.GetName()} {(enchantment.PlayerIndex == _scout.Seat ? enchantment.Upkeep : $"of {_scout.NameOf(PlayerIdExtensions.ToOriginal(enchantment.PlayerIndex))}")}")),
            .. own,
        ];
        return all.Length == 0
            ? "Nothing runs."
            : $"Running, with the upkeep: {string.Join(", ", values: all.Take(LongestRunningList))}{(all.Length > LongestRunningList ? SeatView.Line($" and {all.Length - LongestRunningList} more") : "")}.";
    }

    // The words of the book, as many whole sentences as fit.
    private static string EffectOf(Spell spell)
    {
        string text = string.Join(' ', values: Enumerable.Range(0, count: spell.SpellText.Count).Select(index => DelphiStrings.Trim(spell.SpellText[index])));
        if (text.Length <= LongestEffect)
        {
            return text;
        }

        string sentences = StartOf(text, separator: ". ", longest: LongestEffect - 1);
        return sentences.Length > 0 ? $"{sentences}." : $"{StartOf(text, separator: " ", longest: LongestEffect)}...";
    }

    // As many whole parts from the start as fit into the length.
    private static string StartOf(string text, string separator, int longest)
    {
        string start = "";
        foreach (string part in text.Split(separator))
        {
            string longer = start.Length == 0 ? part : $"{start}{separator}{part}";
            if (longer.Length > longest)
            {
                break;
            }

            start = longer;
        }

        return start;
    }

    /// <param name="dayCount">The days until the spell is ready, 0 for now.</param>
    /// <param name="manaNeed">The mana that the seat has to have for it.</param>
    /// <param name="isDear">Whether the seat has less than that, so that the cast is no offer yet.</param>
    private sealed class Cast(Hero caster, Spell spell, SeatSpellTarget? target, int dayCount, int manaNeed, bool isDear)
    {
        public int ManaNeed => manaNeed;

        public bool IsDear => isDear;

        public Hero Caster => caster;

        public Spell Spell => spell;

        public SeatSpellTarget? Target => target;

        public int DayCount => dayCount;
    }
}

/// <summary>Casts a spell of a hero on the map now.</summary>
internal sealed class SeatCastOffer(string handle, string subject, int caster, int spell, string spellName, SeatSpellTarget? target) : SeatOffer(handle)
{
    public override string Subject => subject;

    public int Caster => caster;

    public int Spell => spell;

    public string SpellName => spellName;

    public SeatSpellTarget? Target => target;

    public override string Describe(IReadOnlyList<SeatUnit> units) => target is null ? Format(SeatText.CastDescription, spellName) : Format(SeatText.CastOnDescription, spellName, target.Name);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => SeatSpells.FindCaster(scout, hero: caster) is not { } hero
            ? SeatText.CasterIsGone
            : SeatSpells.SpellsOf(scout).FirstOrDefault(known => known.SpellId.Value == spell) is not { } known
            ? SeatText.SpellIsUnknown
            : SeatSpells.ReasonOf(SeatSpells.CanCast(hero, spell: known)) is { } reason
            ? reason
            : target is null
            ? null
            : IsGone(scout, purpose: known.Purpose) || !known.AllowsTarget(hero, target: SeatSpells.FindUnit(scout, unit: target.Unit), place: target.Place)
            ? SeatText.SpellTargetIsGone
            : known.Purpose == SpellPurpose.Strike && SeatSpells.IsNearOwnUnits(scout, place: target.Place) ? SeatText.OwnUnitsAreNear : null;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        Hero hero = SeatSpells.FindCaster(scout, hero: caster)!;
        scout.Cast = new SeatCastMark(caster, Spell: spell, IsDone: false);

        // The gate takes the chosen units of the selected army. Without a choice it takes the whole army.
        scout.Map.SelectedArmy.Unselect();
        return Started(scout.Map.Engine.GamePack.SpellControl[SpellId.FromInt32(spell)].CastAt(hero, target: SeatSpells.FindUnit(scout, unit: target?.Unit), place: target?.Place ?? hero.Location));
    }

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => scout.Cast is { IsDone: true }
            ? SeatProgress.Done(Format(SeatText.ManaLeft, scout.Player.MagicControl.Mana))
            : null;

    // What the seat does not see anymore is no target, whatever the map has there. The land beside an enemy only needs the enemy.
    private bool IsGone(SeatScout scout, SpellPurpose purpose)
        => target!.Contact is { } number
            ? scout.FindContact(number) is not { IsSeen: true } contact || (purpose == SpellPurpose.Block ? SeatScout.Distance(contact.Place, second: target.Place) != 1 : contact.Place != target.Place)
            : purpose == SpellPurpose.Raid && scout.FindSite(target.Place) is not { IsSeen: true };
}

/// <summary>Starts to prepare a spell that needs more casting points than the hero has today. The mana is paid at once.</summary>
internal sealed class SeatPrepareOffer(string handle, string subject, int caster, int spell, string spellName) : SeatOffer(handle)
{
    public override string Subject => subject;

    public int Caster => caster;

    public int Spell => spell;

    public string SpellName => spellName;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.PrepareDescription, spellName);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => SeatSpells.FindCaster(scout, hero: caster) is not { } hero
            ? SeatText.CasterIsGone
            : SeatSpells.SpellsOf(scout).FirstOrDefault(known => known.SpellId.Value == spell) is not { } known
            ? SeatText.SpellIsUnknown
            : SeatSpells.ReasonOf(hero.CanCastSpell(known.SpellId));

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units) => Started(SeatSpells.FindCaster(scout, hero: caster)!.CastSpell(SpellId.FromInt32(spell)).IsAllowed);

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => SeatSpells.FindCaster(scout, hero: caster) is { } hero && hero.CastingSpellId?.Value == spell ? SeatProgress.Done(Format(SeatText.SpellIsPrepared, hero.CastingTurnsLeft() ?? 0, Handle)) : null;
}

/// <summary>Gives up the spell that a hero prepares. Its mana comes back.</summary>
internal sealed class SeatStopCastOffer(string handle, string subject, int caster, int spell, string spellName) : SeatOffer(handle)
{
    public const string Word = "stop";

    public override string Subject => subject;

    public int Caster => caster;

    public int Spell => spell;

    public string SpellName => spellName;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.StopCastDescription, spellName);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => SeatSpells.FindCaster(scout, hero: caster) is not { } hero ? SeatText.CasterIsGone : hero.CastingSpellId?.Value == spell ? null : SeatText.NoSuchPreparation;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units) => Started(SeatSpells.FindCaster(scout, hero: caster)!.CancelCasting());

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units) => Ended(SeatSpells.FindCaster(scout, hero: caster)?.Casting() == false);
}

/// <summary>Sets how much of the power goes to research. The rest becomes mana.</summary>
internal sealed class SeatPowerOffer(string handle, int percent) : SeatOffer(handle)
{
    public const string SubjectName = "M";

    /// <summary>The steps of the order. The slider of the game has one for each percent.</summary>
    public static IReadOnlyList<int> Steps { get; } = [0, 25, 50, 75, 100];

    public override string Subject => SubjectName;

    public int Percent => percent;

    public static string HandleOf(int percent) => SeatView.Line($"{SubjectName}.{percent}");

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.PowerDescription, percent);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units) => null;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => FindEffect(scout, units: units) ?? Started(scout.Player.MagicControl.ChangePowerSettings(percent));

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units) => Ended(scout.Player.MagicControl.ResearchPercentage == percent);
}
