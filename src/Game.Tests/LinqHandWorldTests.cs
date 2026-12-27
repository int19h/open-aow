using Aow.Game.Audio;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

// Issue 317 package 7. Each fact pins a converted query on duplicates, an empty slot, and an empty list.
public sealed class LinqHandWorldTests
{
    [Fact]
    public void MapCoordinateSearchKeepsTheFirstMatchAndSkipsSpareDefaults()
    {
        using MapCoordinateList empty = new();
        Assert.Equal(-1, empty.IndexOfXY(1, 2));
        Assert.Equal(-1, empty.IndexOf(MapCoordinate.None));

        using MapCoordinateList locations = new();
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

        using MapCoordinateList withNone = new();
        _ = withNone.Add(MapCoordinate.None);
        _ = withNone.Add(new MapCoordinate(X: 4, Y: 5, MapLevel: 0));
        Assert.Equal(0, withNone.IndexOf(MapCoordinate.None));
        Assert.Equal(1, withNone.IndexOfXY(4, 5));
    }

    [Fact]
    public void IndexOfMapCoordinateKeepsTheFirstMatch()
    {
        using MapCoordinateList empty = new();
        Assert.Equal(-1, empty.IndexOfMapCoordinate(1, 2, mapLevel: 0));

        using MapCoordinateList locations = new();
        _ = locations.Add(new MapCoordinate(X: 1, Y: 2, MapLevel: 0));
        _ = locations.Add(new MapCoordinate(X: 1, Y: 2, MapLevel: 0));
        _ = locations.Add(new MapCoordinate(X: 0, Y: 0, MapLevel: 0));
        _ = locations.Add(new MapCoordinate(X: 1, Y: 2, MapLevel: 1));
        Assert.Equal(-1, locations.IndexOfMapCoordinate(0, 0, mapLevel: 1));
        Assert.Equal(0, locations.IndexOfMapCoordinate(1, 2, mapLevel: 0));
        Assert.Equal(2, locations.IndexOfMapCoordinate(0, 0, mapLevel: 0));
        Assert.Equal(3, locations.IndexOfMapCoordinate(1, 2, mapLevel: 1));

        using MapCoordinateList spareOnly = new();
        _ = spareOnly.Add(new MapCoordinate(X: 1, Y: 2, MapLevel: 0));
        Assert.True(spareOnly.List.Length > spareOnly.Count);
        Assert.Equal(default, spareOnly.List[spareOnly.Count]);
        Assert.Equal(-1, spareOnly.IndexOfMapCoordinate(0, 0, mapLevel: 0));
    }

    [Fact]
    public void UsedTerrainCountsStoredTerrainAndSkipsUnusedSlots()
    {
        using TerrainList empty = new();
        Assert.Equal(0, empty.UsedTerrain());

        using TerrainList terrain = new();
        terrain.SetTerrain(0, terrainNumber: 1);
        terrain.SetTerrain(1, terrainNumber: -1);
        terrain.SetTerrain(2, terrainNumber: 1);
        terrain.SetTerrain(3, terrainNumber: -2);
        Assert.Equal(2, terrain.UsedTerrain());
    }

    [Fact]
    public void SoundSystemFindKeepsTheFirstNameAndThrowsOnAnEmptySlot()
    {
        using SoundSystemList empty = new();
        Assert.Null(empty.Find("Wave"));

        using SoundSystemList systems = new();
        SoundSystemClass first = new(name: "Wave", create: static () => throw new InvalidOperationException("unused"));
        SoundSystemClass duplicate = new(name: "Wave", create: static () => throw new InvalidOperationException("unused"));
        SoundSystemClass midi = new(name: "Midi", create: static () => throw new InvalidOperationException("unused"));
        _ = systems.Add(first);
        _ = systems.Add(null);
        _ = systems.Add(duplicate);
        _ = systems.Add(midi);
        Assert.Same(first, systems.Find("wave"));
        _ = Assert.Throws<NullReferenceException>(() => systems.Find("Midi"));
    }
}
