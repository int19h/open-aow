// Translated from HSEngine.pas.

namespace Aow.Game.World.Map;

// A callback of GameMap.ChangeTerrain that answers a field's new terrain. Null is a field without a terrain.
public delegate TerrainType? ChangeTerrainProc(MapField mapField, TerrainType? terrainType, OverlayType? overlayType);
