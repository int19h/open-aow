// Translated from HSEngine.pas.
using Aow.Engine.Nodes;

using Aow.Rtl;

namespace Aow.Game.World.Map;

// FHSEngine, FTries, FResources, FMOClass. The map object resources of one kind
// (THexagonControl: hexagons, TRoadControl: roads) sorted by terrain type: FResources holds one
// TList of resources per terrain type name of the set (THSSet.TerrainTypes), filled by
// RegisterResource when a resource is activated. Place and PlaceClass put a random resource of
// a terrain type on a map field
public class MapObjectResourceTerrainControl(CustomNode? owner) : EngineObject(owner), IEngineAttachment
{

    // HSEngine.pas:4522
    internal void Initialize()
    {
        Clear();
        // The attachment to the engine sets the engine and then calls this step.
        for (int i = 0, last = HexSpriteEngine!.GamePack.TerrainTypes.Count - 1; i <= last; i++)
        {
            DelphiList<MapObjectResource> list = [];
            Resources.Add(list);
        }
    }

    // HSEngine.pas:4505
    public override ControlStyles GetControlStyle() => EngineServices.Shared;

    // HSEngine.pas:4510
    public override void Clear() => Resources.Clear();

    // HSEngine.pas:4531
    public virtual void AttachToEngineAfterChildren(GameEngine engine)
    {
        HexSpriteEngine = engine;
        Initialize();
    }

    // HSEngine.pas:4585
    public virtual MapObject? CreateMapObject(TerrainType? terrainType)
    {
        if (terrainType is not { } terrain)
        {
            return null;
        }

        DelphiList<MapObjectResource> list = Resources[(int)terrain];
        int count = list.Count;
        if (count != 0)
        {
            int random = GetEngine().Random.Next(count);
            // RegisterResource adds no empty entry.
            MapObjectResource resource = list.List[random]!;
            return resource.CreateResourceUser();
        }
        else
        {
            return null;
        }
    }

    // HSEngine.pas:4604
    public virtual MapObject? Place(MapContainer container, int x, int y, int mapLevel, TerrainType? terrainType)
    {
        if (terrainType is not { } terrain)
        {
            return null;
        }

        MapObject? result = null;
        DelphiList<MapObjectResource> list = Resources[(int)terrain];
        if (list.Count != 0)
        {
            MapObjectResource? resource = null;
            MapField mapField = container.GetField(x, y, mapLevel);
            MapObject? mapObject = mapField.FindOwnedHexSprite<MapObject>(MapObjectClass);
            if (mapObject is not null)
            {
                resource = GetRandomResource(terrainType, mapObject.Resource.EngineClass.ClassId);
                if (resource is not null)
                {
                    mapObject.SetResource(resource);
                    mapField.UpdateTerrain();
                    result = mapObject;
                }
            }

            if (resource is null)
            {
                int random = GetEngine().Random.Next(list.Count);
                resource = list.List[random];
                if (resource is not null)
                {
                    return resource.PlaceResourceUser(container.Map, x, y, mapLevel);
                }
            }
        }

        return result;
    }

    // HSEngine.pas:4637
    public virtual MapObject? PlaceClass(MapContainer container, int x, int y, int mapLevel, TerrainType? terrainType, int classId)
    {
        if (terrainType is not { } terrain)
        {
            return null;
        }

        MapObject? result = null;
        if (Resources[(int)terrain].Count != 0)
        {
            MapObjectResource? resource = null;
            MapField mapField = container.GetField(x, y, mapLevel);
            MapObject? mapObject = mapField.FindOwnedHexSprite<MapObject>(MapObjectClass);
            if (mapObject is not null && mapObject.Resource.EngineClass.ClassId == classId)
            {
                resource = GetRandomResource(terrainType, mapObject.Resource.EngineClass.ClassId);
                if (resource is not null)
                {
                    mapObject.SetResource(resource);
                    mapField.UpdateTerrain();
                    result = mapObject;
                }
            }

            if (resource is null)
            {
                resource = GetRandomResource(terrainType, classId);
                if (resource is not null)
                {
                    return resource.PlaceResourceUser(container.Map, x, y, mapLevel);
                }
            }
        }

        return result;
    }

    // HSEngine.pas:4541
    public MapObjectResource? GetRandomResource(TerrainType? terrainType, int classId)
    {
        if (terrainType is not { } terrain)
        {
            return null;
        }

        DelphiList<MapObjectResource> list = Resources[(int)terrain];
        MapObjectResource? result;
        if (list.Count != 0)
        {
            DelphiRandomGenerator generator = GetEngine().Random;
            int attempt = 0;
            result = null;
            while (attempt != Tries && result is null)
            {
                int random = generator.Next(list.Count);
                // RegisterResource adds no empty entry.
                result = list.List[random]!;
                if (result.EngineClass.ClassId != classId)
                {
                    result = null;
                }

                attempt += 1;
            }

            result ??= list.Find(classId, match: static (sought, resource) => resource!.EngineClass.ClassId == sought);
        }
        else
        {
            return null;
        }

        return result;
    }

    // HSEngine.pas:4572
    public void RegisterResource(MapObjectResource resource)
    {
        if (resource.TerrainList.GetTerrain(0).Value is { } terrain && (int)terrain < Resources.Count)
        {
            if (Resources[(int)terrain].IndexOf(resource) != -1)
            {
                throw new InvalidOperationException("Resource double defined (TMORTerrainControl)");
            }

            _ = Resources[(int)terrain].Add(resource);
        }
    }

    public GameEngine? HexSpriteEngine { get; private set; }
    public int Tries { get; } = 5;

    // One list for each terrain type.
    public List<DelphiList<MapObjectResource>> Resources { get; } = [];
    public Type MapObjectClass { get; init; } = typeof(MapObject);

}
