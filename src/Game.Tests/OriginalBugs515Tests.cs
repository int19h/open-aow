using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Combat.Actions;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Game.World.Terrain;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>
/// Issues 515 and 762: bugs of the original in battles, in the libraries of heroes and items and in the fields of a
/// farm (deviations.md sections 335 to 340).
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class OriginalBugs515Tests(ITestOutputHelper output)
{
    private const int FrameLimit = 2_000;
    private const int WallCrushingSeeds = 20;

    // An army at war that ends its turn on a field loses the good will of the race of the owner.
    [Theory]
    [InlineData(false, false, -5)]
    [InlineData(false, true, 5)]
    [InlineData(true, false, -5)]
    [InlineData(true, true, -5)]
    public void TrampledCropsLowerTheRelation(bool isCity, bool emulatesOriginalBugs, int expectedChange)
    {
        using EmulatedOriginalBugs emulation = new(emulatesOriginalBugs);
        using UnitMapScope scope = new();
        StrategicMap map = scope.Map;
        MapContainer container = new(null) { Holder = EngineFixture.Engine, Map = map, Width = 3, Height = 3, LevelCount = 1 };
        MapLevel level = new(container);
        level.CreateMapFieldList(3, height: 3);
        map.MapContainer = container;
        map.Races = new RaceList(null) { Holder = EngineFixture.Engine };
        for (int i = 0; i <= RaceNumber.Halfling; i++)
        {
            _ = map.Races.AddChild(new Race(null) { Holder = EngineFixture.Engine, RaceIndex = i });
        }

        IEngineAttachment.WalkAttachToEngine(level, engine: EngineFixture.Engine);
        map.Players[PlayerId.Player2].PlayerRace = RaceNumber.Halfling;
        map.Players.SetDiplomaticRelation(PlayerId.Player1, otherPlayer: PlayerId.Player2, relation: DiplomaticRelation.War);
        MapField field = level.GetField(1, 1);
        field.SetTerrain(TerrainType.Grass);
        ArmyHexSprite sprite = new(null) { Holder = EngineFixture.Engine };
        sprite.Army.SetPlayer(PlayerId.Player1);
        sprite.SetOwnerWithoutNotify(field);
        _ = field.AddHexSprite(sprite, hexNumber: 0);
        PlayerCropStructure structure = isCity ? new City(null!, holder: EngineFixture.Engine) : new Farm(null) { Holder = EngineFixture.Engine };
        structure.Player = PlayerId.Player2;
        Crop crop = new(null) { Holder = EngineFixture.Engine };
        crop.SetOwnerWithoutNotify(field);
        typeof(Crop).GetProperty(nameof(Crop.CropOwner))!.SetValue(crop, value: structure);
        Race race = map.Races.GetRace(RaceNumber.Halfling);
        int before = race.GetPlayerRelationValue(PlayerId.Player1);

        crop.EndTurnAfterChildren(PlayerId.Player1);

        Assert.True(crop.IsDisposed);
        Assert.Equal(expectedChange, actual: race.GetPlayerRelationValue(PlayerId.Player1) - before);
    }

    // Wall Crushing strikes the wall, with or without a unit on it. The unit keeps its hit points and its place, and it
    // does not strike back.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void WallCrushingStrikesTheWallUnderAUnit(bool emulatesOriginalBugs, bool isWallHeld)
    {
        BattleRules683Tests.InBattle(attackers: ["Titan"], defenders: ["Elephant"], body: map =>
        {
            using EmulatedOriginalBugs emulation = new(emulatesOriginalBugs);
            TacticalBattleUnit crusher = BattleRules683Tests.Find(map, name: "Titan");
            TacticalBattleUnit defender = BattleRules683Tests.Find(map, name: "Elephant");
            crusher.SetAbilityEnabled(AbilityId.WallCrushing, enabled: true);
            (CityWall wall, MapField outside) = OpenWall(map);
            int maximum = wall.HitPoints;
            MapField home = defender.UnitHexSprite.Owner;
            BattleRules683Tests.PlaceAt(crusher, field: outside);
            BattleRules683Tests.PlaceAt(defender, field: isWallHeld ? wall.Owner : home);
            // The original finds no path to a wall that a unit stands on (section 336, HeldWall515Tests).
            Assert.Equal(emulatesOriginalBugs && isWallHeld ? 0 : 2, actual: CrushingPathLength(map, crusher: crusher, wall: wall));
            int wallDamage = 0;
            int strikesBack = 0;
            for (int seed = 1; seed <= WallCrushingSeeds; seed++)
            {
                wall.SetHitPoints(maximum);
                crusher.SetHitPoints(crusher.Hits);
                crusher.MovePoints = 40;
                map.Engine.StrategicMap.DefendersSeed = seed;
                CombatAbilityTouchMoveTokenEvent token = new(null) { Holder = map.Engine };
                Assert.True(token.Setup(crusher, path: PathTo(crusher, to: wall.Owner)));
                token.AbilityId = AbilityId.WallCrushing;
                int actions = map.Combat.Logbook.Actions.OfType<StrikeCombatAction>().Count();
                Run(map, token);
                wallDamage += maximum - wall.HitPoints;
                strikesBack += crusher.Hits - crusher.HitPoints + map.Combat.Logbook.Actions.OfType<StrikeCombatAction>().Count() - actions;
                Assert.Equal(0, actual: crusher.MovePoints);
                Assert.Equal(defender.Hits, actual: defender.HitPoints);
                Assert.Same(isWallHeld ? wall.Owner : home, actual: defender.UnitHexSprite.Owner);
            }

            output.WriteLine($"held {isWallHeld}: {wallDamage} wall damage, {strikesBack} strikes back, wall {maximum}");
            bool isWallSafe = emulatesOriginalBugs && isWallHeld;
            Assert.Equal(isWallSafe, actual: wallDamage == 0);
            Assert.Equal(isWallSafe, actual: strikesBack != 0);

            // The unit stands in the rubble when its wall falls.
            wall.SetHitPoints(0);
            wall.Owner.UpdateMapField();
            Assert.True(defender.IsEnabled);
        });
    }

    // The auto combat box of a player starts the plan of the battle AI again, whatever the place of the player is.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData(false, 0, true)]
    [InlineData(false, 1, true)]
    [InlineData(true, 0, true)]
    [InlineData(true, 1, false)]
    public void AutoCombatStartsThePlanAgain(bool emulatesOriginalBugs, int place, bool isReset)
    {
        BattleRules683Tests.InBattle(attackers: ["Titan"], defenders: ["Elephant"], body: map =>
        {
            using EmulatedOriginalBugs emulation = new(emulatesOriginalBugs);
            CombatPlayerId player = CombatPlayerId.FromInt32(place);
            BattleRules683Tests.EndTurnUntil(map, player: player);
            map.SetSeatedCombatPlayer(player);
            map.AI.Status = BattleAI.AIStatus.Busy;
            map.Players.GetPlayers(CombatPlayerId.FromInt32(1 - place)).SetAuto(true);
            Assert.Equal(emulatesOriginalBugs && place == 0 ? BattleAI.AIStatus.Idle : BattleAI.AIStatus.Busy, actual: map.AI.Status);
            map.AI.Status = BattleAI.AIStatus.Busy;
            map.Players.GetPlayers(player).SetAuto(true);
            Assert.Equal(isReset, actual: map.AI.Status == BattleAI.AIStatus.Idle);
        });
    }

    // A dominated unit flees, and then its commander dies. The unit is with its own side again.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AUnitThatFledFollowsAChangeOfItsSide(bool emulatesOriginalBugs)
    {
        BattleRules683Tests.InBattle(attackers: ["Titan", "Red Dragon"], defenders: ["Elephant", "Undead Bone Horror"], body: map =>
        {
            using EmulatedOriginalBugs emulation = new(emulatesOriginalBugs);
            TacticalBattleUnit commander = BattleRules683Tests.Find(map, name: "Titan");
            TacticalBattleUnit taken = BattleRules683Tests.Find(map, name: "Elephant");
            CombatPlayerId? ownPlayer = taken.CombatPlayer;
            commander.SetAbilityEnabled(AbilityId.Dominate, enabled: true);
            BattleRules683Tests.Command(map, ability: AbilityId.Dominate, source: commander, target: taken);
            taken.SetExperience(7);
            taken.SetHitPoints(3);
            Flee(map, unit: taken);
            output.WriteLine($"fled {taken.Status}, experience {taken.Experience}, hit points {taken.HitPoints}, {Sides()}");
            Assert.True(taken.Status.Contains(CombatObjectStatuses.Fled));
            Assert.Equal(!emulatesOriginalBugs, actual: taken.Status.Contains(CombatObjectStatuses.Activated));
            Assert.Equal(7, actual: taken.Experience);
            Assert.Equal(3, actual: taken.HitPoints);
            BattleRules683Tests.Kill(commander);
            output.WriteLine($"commander dead: {taken.Status}, player {taken.CombatPlayer}, {Sides()}, terminated {map.Combat.Terminated}");
            Assert.Equal(ownPlayer, actual: taken.CombatPlayer);
            Assert.Equal(!emulatesOriginalBugs, actual: map.Combat.Sides[(int)taken.Side].Contains(taken));
            Assert.Equal(emulatesOriginalBugs, actual: map.Combat.Sides[1 - (int)taken.Side].Contains(taken));

            string Sides() => string.Join(", ", values: map.Combat.Sides.Select(side => $"side {side.SideIndex}: {string.Join("+", values: side.OfType<CombatUnit>().Select(static unit => unit.Troop.GetName()))}"));
        });
    }

    // Nobody can take the turn. The end of the turn comes to its end.
    [InstalledManifestFact(playedSave: true)]
    public void TheTurnEndsWhenNoUnitIsEnabled()
    {
        BattleRules683Tests.InBattle(attackers: ["Titan"], defenders: ["Elephant"], body: static map =>
        {
            CombatPlayerId before = map.CurrentCombatPlayer;
            BattleRules683Tests.Units(map).ForEach(static unit => unit.Disabled = true);
            BattleRules683Tests.EndTurn(map);
            Assert.Equal(before, actual: map.CurrentCombatPlayer);
        });
    }

    // The outer six rows of a map are border terrain (section 148). No unit moves there, so column 0 is free to mean no
    // location of an army.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoUnitMovesOnBorderTerrain(bool emulatesOriginalBugs)
    {
        using EmulatedOriginalBugs emulation = new(emulatesOriginalBugs);
        foreach (MovePointTable table in MovementTables.MovePointTables)
        {
            for (int overlay = MovementTables.FirstOverlay; overlay <= OverlayType.StoredMaximum; overlay++)
            {
                Assert.Equal(MovePoints.Impassable, actual: table.CostOf((int)TerrainType.Border, overlayIndex: overlay - MovementTables.FirstOverlay));
            }
        }
    }

    [Fact]
    public void AHeroLibraryNumbersALaterHeroWithTheSameLibraryId()
    {
        HeroLibrary library = new(null) { Holder = EngineFixture.Engine };
        Hero firstHero = AddHero(library, libraryId: 7);
        Hero secondHero = AddHero(library, libraryId: 7);
        Hero unnumberedHero = AddHero(library, libraryId: null);

        Assert.Equal(new LibraryId(7), actual: firstHero.LibraryId);
        Assert.Equal(3, actual: new[] { firstHero.LibraryId, secondHero.LibraryId, unnumberedHero.LibraryId }.Distinct().Count());
        foreach (Hero hero in library.Heroes)
        {
            Assert.True(hero.LibraryId is { Value: > 0 });
            Assert.Same(hero, actual: library.FindLibraryId(hero.LibraryId));
        }
    }

    [Fact]
    public void AHeroLibraryKeepsALibraryIdThatOnlyMatchesAUnitId()
    {
        HeroLibrary library = new(null) { Holder = EngineFixture.Engine };
        AddHero(library, libraryId: 3).UnitId = 5;
        Assert.Equal(new LibraryId(5), actual: AddHero(library, libraryId: 5).LibraryId);
    }

    // 0 is no id.
    [Fact]
    public void TheIdsOfALibraryStartAgainAtOne()
    {
        HeroLibrary heroes = new(null) { Holder = EngineFixture.Engine };
        ItemLibrary items = new(null) { Holder = EngineFixture.Engine };
        MemberNames.Field(typeof(HeroLibrary), name: "_nextLibraryId")!.SetValue(heroes, value: LibraryId.MaxValue);
        MemberNames.Field(typeof(ItemLibrary), name: "_lastId")!.SetValue(items, value: LibraryId.MaxValue);
        Assert.Equal(new LibraryId(1), actual: heroes.CreateUniqueLibraryId());
        Assert.Equal(new LibraryId(1), actual: items.CreateUniqueLibraryId());
    }

    [Fact]
    public void TheIdsOfItemsAndStructuresOfAMapStartAgainAtOne()
    {
        ItemControl items = new(null) { Holder = EngineFixture.Engine };
        StructureControl structures = new(null) { Holder = EngineFixture.Engine };
        MemberNames.Field(typeof(ItemControl), name: "_lastId")!.SetValue(items, value: ItemId.MaxValue);
        MemberNames.Field(typeof(StructureControl), name: "_nextId")!.SetValue(structures, value: StructureId.MaxValue);
        Assert.Equal(1, actual: items.CreateUniqueId());
        Assert.Equal(1, actual: structures.CreateUniqueId());
    }

    // The game of the original writes such files. The first entry keeps the id, and the second gets a new one.
    [Fact]
    public void ALibraryFileWithTwoEqualIdsLoadsWithDifferentOnes()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("openaow-library-ids-");
        IFileSystem previousFiles = RtlHost.Files;
        try
        {
            string root = directory.CreateSubdirectory("root").FullName;
            RtlHost.Files = new LayeredFileSystem(root, userDirectory: directory.CreateSubdirectory("user").FullName);
            string heroFile = Path.Combine(root, "heroes.oahl");
            string itemFile = Path.Combine(root, "items.oail");
            using HeroLibrary savedHeroes = new(null) { Holder = EngineFixture.Engine, LibraryName = "Heroes" };
            _ = AddHero(savedHeroes, libraryId: 7);
            AddHero(savedHeroes, libraryId: 8).LibraryId = new LibraryId(7);
            using ItemLibrary savedItems = new(null) { Holder = EngineFixture.Engine, Name = "Items" };
            new Item(null) { Holder = EngineFixture.Engine, Name = "Sword", LibraryId = new(7) }.SetOwner(savedItems);
            Item shield = new(null) { Holder = EngineFixture.Engine, Name = "Shield", LibraryId = new(8) };
            shield.SetOwner(savedItems);
            shield.LibraryId = new LibraryId(7);
            savedHeroes.SaveToFile(heroFile);
            savedItems.SaveToFile(itemFile);

            using HeroLibrary heroes = new(null) { Holder = EngineFixture.Engine };
            using ItemLibrary items = new(null) { Holder = EngineFixture.Engine };
            heroes.LoadFromFile(heroFile);
            items.LoadFromFile(itemFile);

            List<LibraryId?> heroIds = [.. heroes.Heroes.Select(static hero => hero.LibraryId)];
            List<LibraryId?> itemIds = [.. items.Items.Select(static item => item.LibraryId)];
            output.WriteLine($"heroes {string.Join(" ", values: heroIds)}, items {string.Join(" ", values: itemIds)}");
            Assert.Equal((2, 2), actual: (heroIds.Count, itemIds.Count));
            Assert.Equal((new LibraryId(7), new LibraryId(7)), actual: (heroIds[0]!.Value, itemIds[0]!.Value));
            Assert.True(heroIds[1] is { Value: > 0 and not 7 } && itemIds[1] is { Value: > 0 and not 7 });
        }
        finally
        {
            RtlHost.Files = previousFiles;
            directory.Delete(recursive: true);
        }
    }

    // A new library is written where the next start reads it, under its name without the extension.
    [Fact]
    public void ANewLibraryIsReadAtTheNextStart()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("openaow-library-");
        IFileSystem previousFiles = RtlHost.Files;
        GameEngine engine = EngineFixture.Engine;
        string previousDirectory = engine.StartupDirectory;
        try
        {
            string root = directory.CreateSubdirectory("root").FullName;
            string user = directory.CreateSubdirectory("user").FullName;
            RtlHost.Files = new LayeredFileSystem(root, userDirectory: user);
            engine.StartupDirectory = root + "\\";
            using HeroLibraryManager heroes = new(null) { Holder = engine };
            using ItemLibraryManager items = new(null) { Holder = engine };
            Assert.Equal("Mine", actual: heroes.CreateLibrary("Mine.ahl")?.LibraryName);
            Assert.Equal("Mine", actual: items.CreateLibrary("Mine.ail")?.Name);

            using HeroLibraryManager laterHeroes = new(null) { Holder = engine };
            using ItemLibraryManager laterItems = new(null) { Holder = engine };
            laterHeroes.ReadUserLibraries();
            laterItems.ReadUserLibraries();
            Assert.NotEqual(-1, actual: laterHeroes.IndexOfLibraryName("Mine"));
            Assert.NotEqual(-1, actual: laterItems.IndexOfLibraryName("Mine"));
        }
        finally
        {
            engine.StartupDirectory = previousDirectory;
            RtlHost.Files = previousFiles;
            directory.Delete(recursive: true);
        }
    }

    private static Hero AddHero(HeroLibrary library, int? libraryId)
    {
        Hero hero = new(null) { Holder = EngineFixture.Engine, LibraryId = libraryId is { } id ? new LibraryId(id) : null };
        _ = library.AddChild(hero);
        return hero;
    }

    // A standing wall with a free hex beside it.
    private static (CityWall Wall, MapField Outside) OpenWall(CombatMap map)
    {
        foreach (CityWall wall in map.Walls.Where(static wall => wall is { HitPoints: > 0 } and not CityWallDoor))
        {
            for (int direction = 1; direction <= HexGeometry.NeighborCount; direction++)
            {
                MapField field = BattleRules683Tests.Neighbour(map, field: wall.Owner, direction: direction);
                if (field.FindChild(TacticalBattleUnitHexSprite.ClassId) is null && field.FindChild(CityWall.ClassId) is null)
                {
                    return (wall, field);
                }
            }
        }

        throw new InvalidOperationException("No wall has a free hex beside it.");
    }

    // The path that the player and the battle AI look for before they start Wall Crushing.
    private static int CrushingPathLength(CombatMap map, TacticalBattleUnit crusher, CityWall wall)
    {
        using CombatMoveControlSettings settings = new(null) { Holder = map.Engine };
        settings.SetSourcePosition(crusher.UnitHexSprite.HexX, crusher.UnitHexSprite.HexY, 0);
        settings.SetDestinationPosition(wall.HexX, wall.HexY, 0);
        settings.ArmyHexSprite = crusher.UnitHexSprite;
        settings.MoveFlags = CombatMoveModes.Melee | CombatMoveModes.WallCrushing;
        settings.MovePointTable = crusher.Troop.CreateMovePointTable();
        settings.Player = crusher.Player;
        crusher.UnitHexSprite.SelectedAbility = AbilityId.WallCrushing.Value;
        map.MoveControl.ProcessMove(settings);
        return settings.Path.Count;
    }

    private static MovePath PathTo(TacticalBattleUnit unit, MapField to)
    {
        MovePath path = [];
        _ = path.AddMapCoordinate(to.HexX, to.HexY, mapLevel: 0);
        _ = path.AddMapCoordinate(unit.UnitHexSprite.HexX, unit.UnitHexSprite.HexY, mapLevel: 0);
        return path;
    }

    private static void Run(CombatMap map, TokenEvent token)
    {
        int frames = 0;
        while (token.Execute(map.Engine.StrategicMap.TokenManager.TokenExecutor) == ExecuteResult.Retry)
        {
            map.NewFrame();
            frames++;
            Assert.True(frames < FrameLimit);
        }
    }

    // Ends a move of the unit on a flee hex.
    private static void Flee(CombatMap map, TacticalBattleUnit unit)
    {
        foreach (FleeLocation location in map.FleeLocations)
        {
            for (int direction = 1; direction <= HexGeometry.NeighborCount; direction++)
            {
                (int x, int y) = HexGeometry.CenterHexNumberToHex(location.HexX, location.HexY, hexNumber: direction);
                if (x < 1 || y < 1 || x >= map.MapContainer.Width - 1 || y >= map.MapContainer.Height - 1)
                {
                    continue;
                }

                MapField field = map.MapContainer.GetField(x, y, 0);
                if (field.FindChild(FleeLocation.ClassId) is null && field.FindChild(TacticalBattleUnitHexSprite.ClassId) is null)
                {
                    BattleRules683Tests.PlaceAt(unit, field: field);
                    unit.MovePoints = 40;
                    CombatMoveTokenEvent move = TacticalBattleUnit.CreateCombatMoveTokenEvent(unit, path: PathTo(unit, to: map.MapContainer.GetField(location.HexX, location.HexY, 0)))!;
                    Run(map, token: move);
                    Assert.Null(unit.UnitHexSpriteOrNull);
                    return;
                }
            }
        }

        throw new InvalidOperationException("No flee hex has a free hex beside it.");
    }
}
