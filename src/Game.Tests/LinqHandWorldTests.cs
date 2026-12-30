using Aow.Game.Audio;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

// Issue 317 package 7. Each fact pins a converted query on duplicates, an empty slot, and an empty list.
public sealed class LinqHandWorldTests
{
    [Fact]
    public void MapCoordinateSearchKeepsTheFirstMatchAndSkipsSpareDefaults()
    {
        MapCoordinateList empty = [];
        Assert.Equal(-1, empty.IndexOfXY(1, 2));
        Assert.Equal(-1, empty.IndexOf(MapCoordinate.None));

        MapCoordinateList locations = [];
        _ = locations.Add(new MapCoordinate(X: 1, Y: 2, MapLevel: 0));
        _ = locations.Add(new MapCoordinate(X: 1, Y: 2, MapLevel: 0));
        _ = locations.Add(new MapCoordinate(X: 1, Y: 2, MapLevel: 1));
        // Array.Resize leaves (0, 0, 0) in a spare slot. None is (-1, -1, -1).
        Assert.True(locations.List.Length > locations.Count);
        Assert.Equal(default, locations.List[locations.Count]);
        Assert.Equal(-1, locations.IndexOfXY(0, 0));
        Assert.Equal(-1, locations.IndexOf(default));
        Assert.Equal(-1, locations.IndexOf(MapCoordinate.None));
        Assert.Equal(0, locations.IndexOfXY(1, 2));
        Assert.Equal(0, locations.IndexOf(new MapCoordinate(X: 1, Y: 2, MapLevel: 0)));

        MapCoordinateList withNone = [];
        _ = withNone.Add(MapCoordinate.None);
        _ = withNone.Add(new MapCoordinate(X: 4, Y: 5, MapLevel: 0));
        Assert.Equal(0, withNone.IndexOf(MapCoordinate.None));
        Assert.Equal(1, withNone.IndexOfXY(4, 5));
    }

    [Fact]
    public void IndexOfMapCoordinateKeepsTheFirstMatch()
    {
        MapCoordinateList empty = [];
        Assert.Equal(-1, empty.IndexOfMapCoordinate(1, 2, mapLevel: 0));

        MapCoordinateList locations = [];
        _ = locations.Add(new MapCoordinate(X: 1, Y: 2, MapLevel: 0));
        _ = locations.Add(new MapCoordinate(X: 1, Y: 2, MapLevel: 0));
        _ = locations.Add(new MapCoordinate(X: 0, Y: 0, MapLevel: 0));
        _ = locations.Add(new MapCoordinate(X: 1, Y: 2, MapLevel: 1));
        Assert.Equal(-1, locations.IndexOfMapCoordinate(0, 0, mapLevel: 1));
        Assert.Equal(0, locations.IndexOfMapCoordinate(1, 2, mapLevel: 0));
        Assert.Equal(2, locations.IndexOfMapCoordinate(0, 0, mapLevel: 0));
        Assert.Equal(3, locations.IndexOfMapCoordinate(1, 2, mapLevel: 1));

        MapCoordinateList spareOnly = [];
        _ = spareOnly.Add(new MapCoordinate(X: 1, Y: 2, MapLevel: 0));
        Assert.True(spareOnly.List.Length > spareOnly.Count);
        Assert.Equal(default, spareOnly.List[spareOnly.Count]);
        Assert.Equal(-1, spareOnly.IndexOfMapCoordinate(0, 0, mapLevel: 0));
    }

    [Fact]
    public void UsedTerrainCountsStoredTerrainAndSkipsUnusedSlots()
    {
        TerrainList empty = new();
        Assert.Equal(0, empty.UsedTerrain());

        TerrainList terrain = new();
        terrain.SetTerrain(0, terrain: TerrainType.Grass);
        terrain.SetTerrain(1, terrain: FootprintCell<TerrainType>.Keep);
        terrain.SetTerrain(2, terrain: TerrainType.Grass);
        terrain.SetTerrain(3, terrain: FootprintCell<TerrainType>.Outside);
        Assert.Equal(2, terrain.UsedTerrain());
    }

    [Fact]
    public void SoundSystemFindKeepsTheFirstNameAndThrowsOnAnEmptySlot()
    {
        SoundSystemList empty = [];
        Assert.Null(empty.Find("Wave"));

        List<SoundSystemClass?> systems = [];
        SoundSystemClass first = new(name: "Wave", create: static () => throw new InvalidOperationException("unused"));
        SoundSystemClass duplicate = new(name: "Wave", create: static () => throw new InvalidOperationException("unused"));
        SoundSystemClass midi = new(name: "Midi", create: static () => throw new InvalidOperationException("unused"));
        systems.Add(first);
        systems.Add(null);
        systems.Add(duplicate);
        systems.Add(midi);
        Assert.Same(first, systems.FirstOrDefault(soundSystem => soundSystem!.Name == "Wave"));
        _ = Assert.Throws<NullReferenceException>(() => systems.FirstOrDefault(soundSystem => soundSystem!.Name == "Midi"));
    }
}
