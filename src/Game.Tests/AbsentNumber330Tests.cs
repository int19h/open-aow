using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.AI;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Game.World.Terrain;
using NetworkWorld = Aow.Game.Tests.NetworkTroopHoldTests.NetworkWorld;

namespace Aow.Game.Tests;

/// <summary>
/// The numbers of the original that mean "nothing", "keep" or "for ever" (issue 330). The game holds a
/// missing value, the save holds the number of the original, and a comparison with the missing value
/// answers as the original answers for its number.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class AbsentNumber330Tests
{
    private static EnginePersistableFactory Factory => field ??= new(EngineFixture.Engine);

    public static TheoryData<string> Durations => ["HolyGround", "UnholyGround", "RaisedMountain", "PoisonPlant", "Flood", "UnitEnchantment"];

    private static (IPersistable Object, string Field, Func<int?> Read) Timed(string kind, int? duration)
    {
        switch (kind)
        {
            case "HolyGround":
                HolyGround holyGround = new(null) { Holder = EngineFixture.Engine, Duration = duration };
                return (holyGround, "Duration", () => holyGround.Duration);
            case "UnholyGround":
                UnholyGround unholyGround = new(null) { Holder = EngineFixture.Engine, Duration = duration };
                return (unholyGround, "Duration", () => unholyGround.Duration);
            case "RaisedMountain":
                RaisedMountain mountain = new(null) { Holder = EngineFixture.Engine, Duration = duration };
                return (mountain, "Duration", () => mountain.Duration);
            case "PoisonPlant":
                PoisonPlant plant = new(null) { Holder = EngineFixture.Engine, DaysRemaining = duration };
                return (plant, "DaysRemaining", () => plant.DaysRemaining);
            case "Flood":
                FloodEnchantment flood = new(null, holder: EngineFixture.Engine) { RestoreDays = duration };
                return (flood, "RestoreDays", () => flood.RestoreDays);
            case "UnitEnchantment":
                UnitEnchantmentAbilityData data = new(null) { Holder = EngineFixture.Engine, EnchantmentDuration = duration };
                return (data, "EnchantmentDuration", () => data.EnchantmentDuration);
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    // The resource that a map object without a resource id asks for.
    private static void AddResource(GamePack pack)
        => _ = pack.MapObjectResourceList.AddChild(new ImageLibraryTerrainMapObjectResource(null) { Holder = EngineFixture.Engine, ResourceId = 0 });

    private static long? Stored(ObjectNode tree, string field) => (tree.Find(field) as IntegerNode)?.Value;

    // The save leaves the -1 of the original out, because -1 is the value of a missing member.
    [Theory]
    [MemberData(nameof(Durations))]
    public void ADurationThatNeverEndsIsStoredAsTheNumberOfTheOriginal(string kind)
    {
        using GamePack pack = GamePack.Create(owner: null, holder: EngineFixture.Engine);
        using IDisposable packScope = EngineFixture.UsePack(pack);
        AddResource(pack);
        foreach (int? duration in new int?[] { null, 0, 1, 127 })
        {
            (IPersistable written, string field, _) = Timed(kind, duration);
            ObjectNode tree = TreeWriter.Write(written, factory: Factory);
            Assert.Equal(duration, Stored(tree, field));

            (IPersistable loaded, _, Func<int?> read) = Timed(kind, duration: 5);
            TreeReader.Read(tree, persistable: loaded, factory: Factory);
            Assert.Equal(duration, read());
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(SmokeCloud.SpellTurnsRemaining)]
    [InlineData(-7)]
    public void ACloudThatNeverEndsIsStoredAsZero(int? turns)
    {
        using GamePack pack = GamePack.Create(owner: null, holder: EngineFixture.Engine);
        using IDisposable packScope = EngineFixture.UsePack(pack);
        AddResource(pack);
        SmokeCloud smoke = new(null) { Holder = EngineFixture.Engine, TurnsRemaining = turns };
        ObjectNode smokeTree = TreeWriter.Write(smoke, factory: Factory);
        Assert.Equal(turns, Stored(smokeTree, field: "TurnsRemaining"));
        SmokeCloud loadedSmoke = new(null) { Holder = EngineFixture.Engine, TurnsRemaining = 5 };
        TreeReader.Read(smokeTree, persistable: loadedSmoke, factory: Factory);
        Assert.Equal(turns, loadedSmoke.TurnsRemaining);

        PoisonCloud poison = new(null) { Holder = EngineFixture.Engine, TurnsRemaining = turns };
        ObjectNode poisonTree = TreeWriter.Write(poison, factory: Factory);
        Assert.Equal(turns, Stored(poisonTree, field: "TurnsRemaining"));
        PoisonCloud loadedPoison = new(null) { Holder = EngineFixture.Engine, TurnsRemaining = 5 };
        TreeReader.Read(poisonTree, persistable: loadedPoison, factory: Factory);
        Assert.Equal(turns, loadedPoison.TurnsRemaining);
    }

    // The test of the original is "not 1", then "not 0" for the step (SmokeCloud.pas:291). A cloud without a count
    // stays without one, and the count of a spell goes down below 0 and never ends the cloud.
    [Theory]
    [InlineData(null, null)]
    [InlineData(SmokeCloud.SpellTurnsRemaining, -2)]
    [InlineData(-2, -3)]
    [InlineData(2, 1)]
    public void ACloudCountsItsTurns(int? turns, int? expected)
    {
        using NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1);
        MapField field = world.Field(2, 2);
        SmokeCloud smoke = Place(new SmokeCloud(null) { Holder = EngineFixture.Engine, TurnsRemaining = turns }, field);
        smoke.UpdateCloud();
        Assert.Equal((expected, false), (smoke.TurnsRemaining, smoke.IsDisposed));

        PoisonCloud poison = Place(new PoisonCloud(null) { Holder = EngineFixture.Engine, TurnsRemaining = turns }, field);
        poison.UpdateCloud();
        Assert.Equal((expected, false), (poison.TurnsRemaining, poison.IsDisposed));
    }

    // The step of the original asks "above 0" (HolyG.pas:160), so -1 and 0 never end.
    [Theory]
    [InlineData(null, null)]
    [InlineData(0, 0)]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    public void AGroundSpellCountsItsDays(int? days, int? expected)
    {
        using NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1);
        MapField field = world.Field(2, 2);
        HolyGround holyGround = Place(new HolyGround(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1, Duration = days, OriginalOverlay = null }, field);
        UnholyGround unholyGround = Place(new UnholyGround(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1, Duration = days, OriginalOverlay = null }, field);
        RaisedMountain mountain = Place(new RaisedMountain(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1, Duration = days, OriginalOverlay = null }, field);
        PoisonPlant plant = Place(new PoisonPlant(null) { Holder = EngineFixture.Engine, CasterPlayer = PlayerId.Player1, DaysRemaining = days, OriginalOverlay = null }, field);

        holyGround.NewTurn(PlayerId.Player1);
        unholyGround.NewTurn(PlayerId.Player1);
        mountain.NewTurn(PlayerId.Player1);
        plant.NewTurn(PlayerId.Player1);

        bool isEnded = days == 1;
        Assert.Equal((expected, isEnded), (holyGround.Duration, holyGround.IsDisposed));
        Assert.Equal((expected, isEnded), (unholyGround.Duration, unholyGround.IsDisposed));
        Assert.Equal((expected, isEnded), (mountain.Duration, mountain.IsDisposed));
        Assert.Equal((expected, isEnded), (plant.DaysRemaining, plant.IsDisposed));
    }

    // The original steps the count first and then asks "below 1" (GlobalEnchantmentSpells.pas:1302), so its -1 becomes
    // -2 and the flood ends.
    [Theory]
    [InlineData(null, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void ARemovedFloodWithoutACountEndsAtTheNextTurn(int? days, bool isEnded)
    {
        using NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1);
        FloodEnchantment flood = new(null, holder: EngineFixture.Engine) { Removed = true, DispelPlayer = PlayerId.Player1, RestoreDays = days };
        flood.FloodControl.Setup();

        flood.CompleteTurnStartAfterChildren(PlayerId.Player1);

        Assert.Equal(isEnded, actual: flood.IsDisposed);
        flood.Dispose();
    }

    private static T Place<T>(T terrain, MapField field) where T : MapObject
    {
        ImageLibraryTerrainMapObjectResource resource = new(null) { Holder = EngineFixture.Engine };
        resource.TerrainList.SetTerrain(0, terrain: TerrainType.Grass);
        IEngineAttachment.WalkAttachToEngine(resource, engine: EngineFixture.Engine);
        terrain.SetResource(resource);
        terrain.SetOwner(field);
        _ = field.AddHexSprite(terrain, hexNumber: 0);
        return terrain;
    }

    private sealed class ForcedTerrain(FootprintCell<TerrainType> forced) : ImageLibraryTerrainMapObject(null)
    {
        public List<TerrainType?> Asked { get; } = [];

        public required TerrainType? Image { get; init; }

        public override FootprintCell<TerrainType> ForceTerrainType(MapLevel mapLevel, int hexX, int hexY) => forced;

        public override bool ValidTerrainType(TerrainType? terrainType)
        {
            Asked.Add(terrainType);
            return terrainType is not null && terrainType == Image;
        }
    }

    // The two answers without a terrain are not the same: in play "none" (-2) ends the search and "any" (-1)
    // starts it (ILTer.pas:107). The editor searches for both.
    [Theory]
    [InlineData(false, false, TerrainType.Lava, null, false)]
    [InlineData(true, false, TerrainType.Lava, TerrainType.Lava, true)]
    [InlineData(false, true, TerrainType.Lava, TerrainType.Lava, true)]
    [InlineData(true, true, TerrainType.Lava, TerrainType.Lava, true)]
    [InlineData(false, false, null, null, false)]
    [InlineData(true, false, null, null, true)]
    [InlineData(false, true, null, null, true)]
    public void AnObjectWithoutAnImageForTheGroundTakesNoTerrainOrTheFirstWithAnImage(bool forcesAny, bool isEditMode, TerrainType? image, TerrainType? expected, bool isCovered)
    {
        using NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1);
        ForcedTerrain terrain = new(forcesAny ? FootprintCell<TerrainType>.Keep : FootprintCell<TerrainType>.Outside)
        {
            Holder = EngineFixture.Engine,
            Image = image,
        };
        // The setter only turns the mode on.
        if (isEditMode)
        {
            terrain.EditMode = true;
        }

        ImageLibraryTerrainMapObjectResource resource = new(null) { Holder = EngineFixture.Engine };
        resource.TerrainList.SetTerrain(0, terrain: TerrainType.Grass);
        IEngineAttachment.WalkAttachToEngine(resource, engine: EngineFixture.Engine);
        terrain.SetResource(resource);

        FootprintCell<TerrainType> answer = terrain.GetValidTerrainType(world.Field(2, 2).Owner, hexX: 2, hexY: 2);

        Assert.Equal((expected, isCovered), (answer.Value, answer.IsCovered));
        // The ground, then the forced answer in the two cases that use it, then each terrain in its order.
        Assert.Equal(TerrainType.Grass, terrain.Asked[0]);
        Assert.Equal(isCovered, actual: terrain.Asked.Count > 1);
    }

    // An object that stands nowhere yet covers its hexagon and keeps the terrain of the field.
    [Fact]
    public void AnObjectStartsWithTheKeepAnswer()
    {
        ImageLibraryTerrainMapObject terrain = new(null) { Holder = EngineFixture.Engine };
        Assert.Equal(FootprintCell<TerrainType>.Keep, terrain.TerrainType);
        Assert.True(terrain.TerrainType.IsCovered);
        Assert.NotEqual(FootprintCell<TerrainType>.Outside, terrain.TerrainType);
    }

    // The original tests a terrain number for "0 or above", and the wall and the structure of a battle answer
    // true before that test.
    [Fact]
    public void NoTerrainIsValidOnlyForThePiecesThatFitEverywhere()
    {
        ImageLibraryTerrainMapObject terrain = new(null) { Holder = EngineFixture.Engine };
        Assert.False(terrain.ValidTerrainType(null));
        Assert.Equal(-1, terrain.GetTerrainTypeImage(null));
        Assert.True(new CombatStructure(null) { Holder = EngineFixture.Engine }.ValidTerrainType(null));
        Assert.True(new CityWall(null) { Holder = EngineFixture.Engine }.ValidTerrainType(null));
    }

    // The save keeps the -1 of the original, and a load reads it as "none". 0 is a race, and 0 is the library id that
    // the library replaces.
    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(11)]
    public void NoRaceIsStoredAsTheNumberOfTheOriginal(int? race)
    {
        UnitResource unit = new(null) { Holder = EngineFixture.Engine, Level = 1, Race = race };
        ObjectNode unitTree = TreeWriter.Write(unit, factory: Factory);
        Assert.Equal(race ?? -1, Stored(unitTree, field: "Race") ?? 0);
        UnitResource loadedUnit = new(null) { Holder = EngineFixture.Engine, Level = 1, Race = 5 };
        TreeReader.Read(unitTree, persistable: loadedUnit, factory: Factory);
        Assert.Equal(race, loadedUnit.Race);

        using NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1);
        Player player = new(null) { Holder = EngineFixture.Engine, PlayerRace = race };
        ObjectNode playerTree = TreeWriter.Write(player, factory: Factory);
        Assert.Equal(race ?? -1, Stored(playerTree, field: "PlayerRace") ?? 0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(7)]
    public void NoLibraryIsStoredAsTheNumberOfTheOriginal(int? id)
    {
        LibraryId? libraryId = id is { } number ? new LibraryId(number) : null;
        Item item = new(null) { Holder = EngineFixture.Engine, ItemId = 1, LibraryId = libraryId };
        ObjectNode tree = TreeWriter.Write(item, factory: Factory);
        Assert.Equal(id ?? -1, Stored(tree, field: "LibraryId") ?? -1);
        Item loaded = new(null) { Holder = EngineFixture.Engine, ItemId = 1, LibraryId = new(3) };
        TreeReader.Read(tree, persistable: loaded, factory: Factory);
        Assert.Equal(libraryId, loaded.LibraryId);
    }

    // The original gives a new object zeros, so race 0 is the start of a hero and a unit. The constructors store
    // "none" in the others.
    [Fact]
    public void ANewObjectStartsAsInTheOriginal()
    {
        Assert.Equal(0, new UnitResource(null) { Holder = EngineFixture.Engine }.Race);
        Assert.Equal(0, new HeroResource(null) { Holder = EngineFixture.Engine }.Race);
        Hero hero = new(null) { Holder = EngineFixture.Engine };
        Assert.Equal(0, hero.Race);
        Assert.Null(hero.LibraryId);
        Assert.Null(new Player(null) { Holder = EngineFixture.Engine }.PlayerRace);
        Assert.Null(new Item(null) { Holder = EngineFixture.Engine }.LibraryId);
    }

    // A hero that prepares no spell has no turns left. It is not 0, which means that the spell is ready.
    [Fact]
    public void AHeroWithoutASpellHasNoCastingTurnsLeft()
        => Assert.Null(new Hero(null) { Holder = EngineFixture.Engine }.CastingTurnsLeft());

    // A computer player gives no priority to a unit that is no transporter.
    [Fact]
    public void AUnitThatIsNoTransporterHasNoPriority()
        => Assert.Null(new AutoProduceAIPlayerAction(null) { Holder = EngineFixture.Engine }.TransporterPriority(100_000));

    // The schema has a name for the -1 of a city: its race is random. The city answers "no race" for it.
    [Theory]
    [InlineData(City.RandomRace, null)]
    [InlineData(0, 0)]
    [InlineData(11, 11)]
    public void ACityOfARandomRaceHasNoRace(int race, int? expected)
    {
        City city = new(null, holder: EngineFixture.Engine);
        typeof(City).GetProperty(nameof(City.Race))!.SetValue(city, value: race);
        Assert.Equal(expected, city.GetRace());
    }

    // A lookup by the -1 of the original finds nothing, and the default relation to no race is neutral
    // (Ability.PAS:298).
    [Fact]
    public void ALookupWithoutARaceFindsNothing()
    {
        using NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1);
        Assert.Null(world.Map.Races.FindRace(null));
        Assert.Null(EngineFixture.GamePack.RaceResources.FindRaceResource(null));
        Assert.Equal(Status.Neutral, new Race(null) { Holder = EngineFixture.Engine, RaceIndex = 0 }.GetDefaultRaceRelation(null));
        _ = Assert.Throws<InvalidOperationException>(() => new Player(null) { Holder = EngineFixture.Engine }.RequiredRace);
    }

    // The drawing code of a structure adds 1 to the race of the owner, so no race gives 0 and draws no color.
    [Fact]
    public void TheNumberFormOfNoRaceIsMinusOne()
    {
        Assert.Equal(-1, RaceNumber.ToOriginal(null));
        Assert.Null(RaceNumber.FromOriginal(-1));
        Assert.Equal(0, RaceNumber.FromOriginal(0));
        Assert.Equal(-2, RaceNumber.FromOriginal(-2));
    }

    // The relation of an independent army is a race number or a code, and the codes read as an alignment.
    [Theory]
    [InlineData(RelationCode.Good, Alignment.Good)]
    [InlineData(RelationCode.Neutral, Alignment.Neutral)]
    [InlineData(RelationCode.Evil, Alignment.Evil)]
    [InlineData(RelationCode.None, Alignment.Neutral)]
    public void ARelationCodeStandsForAnAlignment(int relation, Alignment expected)
        => Assert.Equal(expected, AbilityRules.IndependentRelationToAlignment(relation, engine: EngineFixture.Engine));

    // The original clears the column alone and tests the column alone.
    [Fact]
    public void AClearedLocationKeepsItsRowAndLevel()
    {
        MapCoordinate location = new(X: 4, Y: 5, MapLevel: 1);
        Assert.True(location.IsPlaced);
        Assert.False(location.Cleared().IsPlaced);
        Assert.Equal(new MapCoordinate(X: -1, Y: 5, MapLevel: 1), location.Cleared());
        Assert.False(MapCoordinate.None.IsPlaced);
        Assert.True(new MapCoordinate(X: 0, Y: -1, MapLevel: 0).IsPlaced);
    }

    // Each direction of the mouse is on or off the map for itself, and the hexagon needs both.
    [Fact]
    public void AMouseOffTheMapInOneDirectionIsOverNoHexagon()
    {
        using NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1);
        HexSpriteMapMouse mouse = world.Map.Mouse;
        bool sawRowOff = false;
        for (int y = 0; y < 40; y++)
        {
            for (int x = 0; x < 200; x++)
            {
                mouse.Move(ShiftStates.None, x, y);
                bool isOn = mouse.HexX != HexSpriteMapMouse.OffMap && mouse.HexY != HexSpriteMapMouse.OffMap;
                Assert.Equal(isOn ? (mouse.HexX, mouse.HexY) : null, mouse.Hex);
                sawRowOff |= mouse.HexX != HexSpriteMapMouse.OffMap && mouse.HexY == HexSpriteMapMouse.OffMap;
            }
        }

        Assert.True(sawRowOff);
    }

    private static (IPersistable Object, Func<OverlayType?> Read) Ground(string kind, OverlayType? overlay)
    {
        switch (kind)
        {
            case "HolyGround":
                HolyGround holyGround = new(null) { Holder = EngineFixture.Engine, OriginalOverlay = overlay };
                return (holyGround, () => holyGround.OriginalOverlay);
            case "UnholyGround":
                UnholyGround unholyGround = new(null) { Holder = EngineFixture.Engine, OriginalOverlay = overlay };
                return (unholyGround, () => unholyGround.OriginalOverlay);
            case "RaisedMountain":
                RaisedMountain mountain = new(null) { Holder = EngineFixture.Engine, OriginalOverlay = overlay };
                return (mountain, () => mountain.OriginalOverlay);
            case "PoisonPlant":
                PoisonPlant plant = new(null) { Holder = EngineFixture.Engine, OriginalOverlay = overlay };
                return (plant, () => plant.OriginalOverlay);
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    // The save holds -1 or 0 to 11. Any other number is refused at the load, and the message names the field, the
    // number and what is right.
    [Theory]
    [InlineData("HolyGround")]
    [InlineData("UnholyGround")]
    [InlineData("RaisedMountain")]
    [InlineData("PoisonPlant")]
    public void AGroundSpellRefusesANumberThatIsNoOverlay(string kind)
    {
        using GamePack pack = GamePack.Create(owner: null, holder: EngineFixture.Engine);
        using IDisposable packScope = EngineFixture.UsePack(pack);
        AddResource(pack);
        foreach (OverlayType? overlay in new OverlayType?[] { null, OverlayType.Mountain, OverlayType.Road, OverlayType.Ooze })
        {
            ObjectNode tree = TreeWriter.Write(Ground(kind, overlay).Object, factory: Factory);
            Assert.Equal(overlay is { } value ? (int)value : null, Stored(tree, field: "OriginalOverlay"));
            (IPersistable loaded, Func<OverlayType?> read) = Ground(kind, overlay: OverlayType.Hill);
            TreeReader.Read(tree, persistable: loaded, factory: Factory);
            Assert.Equal(overlay, read());
        }

        foreach (int number in new[] { -2, 12, 127 })
        {
            ObjectNode written = TreeWriter.Write(Ground(kind, overlay: null).Object, factory: Factory);
            ObjectNode tree = new(written.ClassName, written.Slot);
            foreach ((string name, TreeValue value) in written.Members)
            {
                tree.Add(name, value);
            }

            tree.Add("OriginalOverlay", new IntegerNode(1, signed: true, value: number));
            ConversionException refused = Assert.Throws<ConversionException>(() => TreeReader.Read(tree, persistable: Ground(kind, overlay: null).Object, factory: Factory));
            Assert.Contains($"OriginalOverlay {number} of {kind} is outside -1 to 11.", refused.Message, comparisonType: StringComparison.Ordinal);
        }
    }
}
