// Translated from CombatILTer.pas.
using Aow.Engine.Nodes;

using Aow.Game.World.Map;

namespace Aow.Game.World.Terrain;

public class CombatFixedImageLibraryTerrain(CustomNode? owner) : CombatImageLibraryTerrain(owner)
{

    // CombatILTer.pas:191
    public new const int ClassId = 2_228_536;

    // CombatILTer.pas:197
    public override bool CanChangeTerrain(in HexSpriteSenderInfo info)
    {
        if (base.Resource.TerrainList.GetTerrain(info.HexNumber).Value is not null)
        {
            bool isValidTerrainType = ValidTerrainType(info.MapField.TryGetTerrain());
            if (isValidTerrainType)
            {
                isValidTerrainType = GetMostFrequentMapFieldTerrainType(defaultValue: base.Resource.TerrainList.GetTerrain(info.HexNumber).Value, mapLevel: Owner.Owner, hexX: StoredHexX, hexY: StoredHexY) == info.MapField.TryGetTerrain();
            }

            return isValidTerrainType;
        }
        else
        {
            return true;
        }
    }

    // CombatILTer.pas:206
    public override void ChangeTerrain(in HexSpriteTerrainInfo info)
    {
        if (base.Resource.TerrainList.GetTerrain(info.HexNumber).Value is not null)
        {
            if (ValidTerrainType(info.TryGetTerrain()))
            {
                TerrainType = FootprintCell<TerrainType>.OfOptional(info.TryGetTerrain());
                ImageIndex = GetTerrainTypeImage(info.TryGetTerrain());
            }
        }
    }

    // CombatILTer.pas:216
    public override void TerrainChanged(in HexSpriteTerrainInfo info)
    {
        if (base.Resource.TerrainList.GetTerrain(info.HexNumber).Value is not null)
        {
            if (ValidTerrainType(info.TryGetTerrain()))
            {
                TerrainType = FootprintCell<TerrainType>.OfOptional(info.TryGetTerrain());
                ImageIndex = GetTerrainTypeImage(info.TryGetTerrain());
            }
            else
            {
                throw new InvalidOperationException("TILFixedTerrain Failure");
            }
        }
    }

    // CombatILTer.pas:194
    public override FootprintCell<TerrainType> ForceTerrainType(MapLevel mapLevel, int hexX, int hexY) => FootprintCell<TerrainType>.Keep;

    public new class Resource(CustomNode? owner) : CombatImageLibraryTerrainResource(owner)
    {

        // CombatILTer.pas:227
        public new const int ClassId = 2_228_537;

        // CombatILTer.pas:233
        public override int ResourceUserClassId() => CombatFixedImageLibraryTerrain.ClassId;

        // CombatILTer.pas:230
        public override string ResourceEditName() => "Combat FixedILTerrain";

    }
}
